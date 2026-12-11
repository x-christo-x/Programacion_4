using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TiendaVestidos.Models;
using TiendaVestidos.Helpers;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

// Add services to the container.
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();
builder.Services.Configure<SupabaseConfig>(builder.Configuration.GetSection("Supabase"));
builder.Services.AddSingleton<IVestidoStorageService, VestidoStorageService>();

// Add DbContext with PostgreSQL configuration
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

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Alquiler}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
