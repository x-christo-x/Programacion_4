using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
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
                return RedirectToLocal(returnUrl);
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

            if (!SecureEquals(model.Password, expectedPassword))
            {
                ModelState.AddModelError(string.Empty, "Nombre de usuario o contraseña incorrectos.");
                return View(model);
            }

            var username = model.Username.Trim();
            string? userRole = null;
            string? userId = null;
            string? userName = null;

            if (string.Equals(username, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                userRole = "Admin";
                userId = "0";
                userName = "Administrador";
            }
            else
            {
                var parsedId = int.TryParse(username, out var idNumerico);

                var empleado = await _context.Empleado
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.Activo && ((parsedId && e.IdEmpleado == idNumerico) || e.Ci == username));

                if (empleado != null)
                {
                    userRole = "Empleado";
                    userId = empleado.IdEmpleado.ToString();
                    userName = $"{empleado.Nombres} {empleado.Apellidos}".Trim();
                }
                else
                {
                    var cliente = await _context.Cliente
                        .AsNoTracking()
                        .FirstOrDefaultAsync(c => c.Activo && ((parsedId && c.IdCliente == idNumerico) || c.Ci == username));

                    if (cliente != null)
                    {
                        userRole = "Cliente";
                        userId = cliente.IdCliente.ToString();
                        userName = $"{cliente.Nombres} {cliente.Apellidos}".Trim();
                    }
                }
            }

            if (userRole == null || userId == null || userName == null)
            {
                ModelState.AddModelError(string.Empty, "Nombre de usuario o contraseña incorrectos.");
                return View(model);
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, userName),
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, userRole)
            };

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = model.RememberMe,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30)
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                authProperties);

            return RedirectToLocal(returnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private IActionResult RedirectToLocal(string? returnUrl)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction("Index", "Alquiler");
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
        [Display(Name = "Usuario")]
        public string Username { get; set; } = string.Empty;

        [Required(ErrorMessage = "La contraseña es obligatoria.")]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Recordarme")]
        public bool RememberMe { get; set; }
    }
}
