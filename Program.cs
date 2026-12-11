using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// Render injects PORT dynamically; bind Kestrel to 0.0.0.0:$PORT when present.
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();
// Leer configuración de Supabase desde variables de entorno (Render)
var supabaseUrl = builder.Configuration["SupabaseUrl"] 
                  ?? builder.Configuration["Supabase:Url"] 
                  ?? "https://djtczunhyaxxbyucrfdm.supabase.co";

var supabaseAnonKey = builder.Configuration["SupabaseAnonKey"] 
                      ?? builder.Configuration["Supabase:AnonKey"] 
                      ?? "sb_publishable_LH0UKzo8z2_2s-9DS9Mrxg_Pgtojg-P";

builder.Services.Configure<SupabaseConfig>(options =>
{
    options.Url = supabaseUrl;
    options.AnonKey = supabaseAnonKey;
    options.Bucket = "vestidos";
});
builder.Services.AddSingleton<IVestidoStorageService, VestidoStorageService>();

builder.Services.AddDataProtection()
    .SetApplicationName("TiendaVestidos");

builder.Services.Configure<RouteOptions>(options =>
{
    options.LowercaseUrls = true;
    options.LowercaseQueryStrings = false;
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/account/login";
        options.LogoutPath = "/account/logout";
        options.AccessDeniedPath = "/account/accessdenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.Cookie.Name = ".TiendaVestidos.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddDbContext<TiendaVestidosContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("TiendaVestidosConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException("No se encontró la cadena de conexión 'TiendaVestidosConnection'.");
    }

    options.UseNpgsql(connectionString, npgsqlOptions =>
    {
        npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3);
    });
});

var app = builder.Build();

// Sincronizar secuencias SERIAL de PostgreSQL al iniciar (evita 23505 tras cargas iniciales con IDs explícitos).
using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<TiendaVestidosContext>();
        await db.Database.ExecuteSqlRawAsync(@"
            SELECT setval(pg_get_serial_sequence('cliente', 'id_cliente'), COALESCE((SELECT MAX(id_cliente) FROM cliente), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('empleado', 'id_empleado'), COALESCE((SELECT MAX(id_empleado) FROM empleado), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('categoria', 'id_categoria'), COALESCE((SELECT MAX(id_categoria) FROM categoria), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('talla', 'id_talla'), COALESCE((SELECT MAX(id_talla) FROM talla), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('color', 'id_color'), COALESCE((SELECT MAX(id_color) FROM color), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('vestido', 'id_vestido'), COALESCE((SELECT MAX(id_vestido) FROM vestido), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('alquiler', 'id_alquiler'), COALESCE((SELECT MAX(id_alquiler) FROM alquiler), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('detalle_alquiler', 'id_detalle'), COALESCE((SELECT MAX(id_detalle) FROM detalle_alquiler), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('pago', 'id_pago'), COALESCE((SELECT MAX(id_pago) FROM pago), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('devolucion', 'id_devolucion'), COALESCE((SELECT MAX(id_devolucion) FROM devolucion), 0) + 1, false);
            SELECT setval(pg_get_serial_sequence('mantenimiento', 'id_mantenimiento'), COALESCE((SELECT MAX(id_mantenimiento) FROM mantenimiento), 0) + 1, false);
        ");
    }
    catch (Exception ex)
    {
        logger.LogWarning(ex, "No se pudieron sincronizar las secuencias SERIAL de PostgreSQL al iniciar.");
    }
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Behind Render's reverse proxy (PORT set), TLS is terminated at the edge.
if (string.IsNullOrWhiteSpace(port))
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }))
    .AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
