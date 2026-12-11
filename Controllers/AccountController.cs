using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using TiendaVestidos.Helpers;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers
{
    public class AccountController : Controller
    {
        private const string FallbackStaticPassword = "Glamour1234";
        private readonly TiendaVestidosContext _context;
        private readonly IConfiguration _configuration;

        public AccountController(TiendaVestidosContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectByRole(returnUrl);
            }

            ViewData["ReturnUrl"] = returnUrl;
            return View(new LoginViewModel());
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var expectedPassword = _configuration["StaticPassword"]
                ?? _configuration["Auth:StaticPassword"];
            if (string.IsNullOrWhiteSpace(expectedPassword))
            {
                expectedPassword = FallbackStaticPassword;
            }

            var username = model.Username.Trim();
            var password = model.Password.Trim();
            var isStaticPassword = SecureEquals(password, expectedPassword);

            string? userRole = null;
            string? userId = null;
            string? userName = null;

            // 1. Admin (contraseña estática)
            if (isStaticPassword && string.Equals(username, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                userRole = "Admin";
                userId = "0";
                userName = "Administrador";
            }
            // 2. Empleado (ID, CI o Nombre + contraseña estática)
            else if (isStaticPassword)
            {
                var parsedId = int.TryParse(username, out var idNumerico);
                var usernameLower = username.ToLower();

                var empleado = await _context.Empleado
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.Activo && (
                        (parsedId && e.IdEmpleado == idNumerico) ||
                        e.Ci == username ||
                        e.Nombres.ToLower() == usernameLower ||
                        (e.Nombres + " " + e.Apellidos).ToLower() == usernameLower));

                if (empleado != null)
                {
                    userRole = "Empleado";
                    userId = empleado.IdEmpleado.ToString();
                    userName = $"{empleado.Nombres} {empleado.Apellidos}".Trim();
                }
            }

            // 3. Cliente (Nombre o Nombre Completo + CI como contraseña, sin tocar la BD)
            if (userRole == null)
            {
                var usernameLower = username.ToLower();
                var cliente = await _context.Cliente
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Activo &&
                        c.Ci == password &&
                        (c.Nombres.ToLower() == usernameLower ||
                         (c.Nombres + " " + c.Apellidos).ToLower() == usernameLower));

                if (cliente != null)
                {
                    userRole = "Cliente";
                    userId = cliente.IdCliente.ToString();
                    userName = $"{cliente.Nombres} {cliente.Apellidos}".Trim();
                }
            }

            if (userRole == null || userId == null || userName == null)
            {
                ModelState.AddModelError(string.Empty, "Usuario o contraseña/CI incorrectos.");
                return View(model);
            }

            await SignInUserAsync(userId, userName, userRole, model.RememberMe);
            return RedirectByRole(returnUrl, userRole);
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectByRole(null);
            }

            return View(new RegisterViewModel());
        }

        [AllowAnonymous]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var ci = model.Ci.Trim();
            var existeCi = await _context.Cliente.AnyAsync(c => c.Ci == ci);
            if (existeCi)
            {
                ModelState.AddModelError(nameof(model.Ci), "Ya existe un cliente registrado con ese CI. Inicia sesión con tu nombre y tu CI.");
                return View(model);
            }

            var cliente = new Cliente
            {
                Ci = ci,
                Nombres = model.Nombres.Trim(),
                Apellidos = model.Apellidos.Trim(),
                Telefono = string.IsNullOrWhiteSpace(model.Telefono) ? null : model.Telefono.Trim(),
                Correo = string.IsNullOrWhiteSpace(model.Correo) ? null : model.Correo.Trim(),
                Direccion = string.IsNullOrWhiteSpace(model.Direccion) ? null : model.Direccion.Trim(),
                FechaRegistro = DateOnly.FromDateTime(DateTime.Now),
                Activo = true
            };

            try
            {
                try
                {
                    _context.Cliente.Add(cliente);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateException ex) when (EsErrorClavePrimaria(ex))
                {
                    // Si la secuencia SERIAL de PostgreSQL quedó desfasada tras carga inicial, la sincronizamos y reintentamos.
                    _context.Entry(cliente).State = EntityState.Detached;
                    await _context.Database.ExecuteSqlRawAsync(
                        "SELECT setval(pg_get_serial_sequence('cliente', 'id_cliente'), COALESCE((SELECT MAX(id_cliente) FROM cliente), 0) + 1, false);");

                    cliente.IdCliente = 0;
                    _context.Cliente.Add(cliente);
                    await _context.SaveChangesAsync();
                }

                var nombreCompleto = $"{cliente.Nombres} {cliente.Apellidos}".Trim();
                await SignInUserAsync(cliente.IdCliente.ToString(), nombreCompleto, "Cliente", rememberMe: true);

                TempData["Success"] = $"¡Bienvenido/a {cliente.Nombres}! Tu cuenta fue creada. Ya puedes reservar tus vestidos.";
                return RedirectToAction("Index", "Vestido");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, DbErrorHelper.ObtenerMensajeAmigable(ex));
                return View(model);
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Vestido");
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private async Task SignInUserAsync(string userId, string userName, string userRole, bool rememberMe)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, userName),
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, userRole)
            };

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = rememberMe,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30)
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                authProperties);
        }

        private IActionResult RedirectByRole(string? returnUrl, string? roleOverride = null)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            var isCliente = roleOverride == "Cliente" ||
                (roleOverride == null && User.IsInRole("Cliente"));

            return isCliente
                ? RedirectToAction("Index", "Vestido")
                : RedirectToAction("Index", "Alquiler");
        }

        private static bool EsErrorClavePrimaria(Exception ex)
        {
            Exception? cur = ex;
            while (cur != null)
            {
                if (cur is PostgresException pg && pg.SqlState == "23505" &&
                    (pg.ConstraintName?.Contains("pkey", StringComparison.OrdinalIgnoreCase) == true))
                {
                    return true;
                }
                cur = cur.InnerException;
            }
            return false;
        }

        private static bool SecureEquals(string? actual, string expected)
        {
            if (actual == null) return false;
            var actualBytes = Encoding.UTF8.GetBytes(actual);
            var expectedBytes = Encoding.UTF8.GetBytes(expected);
            return CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
        }
    }

    public class LoginViewModel
    {
        [Required(ErrorMessage = "El usuario es obligatorio.")]
        [Display(Name = "Usuario / Nombre")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "La contraseña o CI es obligatoria.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña / CI")]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Recordarme")]
        public bool RememberMe { get; set; }
    }

    public class RegisterViewModel
    {
        [Required(ErrorMessage = "El CI es obligatorio (será tu contraseña de acceso).")]
        [StringLength(15)]
        [Display(Name = "CI (Cédula de Identidad)")]
        public string Ci { get; set; } = string.Empty;

        [Required(ErrorMessage = "El nombre es obligatorio (será tu usuario).")]
        [StringLength(80)]
        [Display(Name = "Nombres")]
        public string Nombres { get; set; } = string.Empty;

        [Required(ErrorMessage = "El apellido es obligatorio.")]
        [StringLength(80)]
        [Display(Name = "Apellidos")]
        public string Apellidos { get; set; } = string.Empty;

        [StringLength(20)]
        [Display(Name = "Teléfono / WhatsApp")]
        public string? Telefono { get; set; }

        [StringLength(100)]
        [EmailAddress(ErrorMessage = "Correo electrónico no válido.")]
        [Display(Name = "Correo electrónico (opcional)")]
        public string? Correo { get; set; }

        [StringLength(150)]
        [Display(Name = "Dirección (opcional)")]
        public string? Direccion { get; set; }
    }
}
