using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using TiendaVestidos.Models;

namespace TiendaVestidos.Controllers
{
    public class AccountController : Controller
    {
        // Credenciales hardcodeadas
        private const string DefaultPassword = "Glamour1234";
        
        // Users configuration (simulated - using existing IDs)
        // Empleado: any empleado with password Glamour1234
        // Cliente: any cliente with password Glamour1234
        // Admin: special admin user with password Glamour1234

        [HttpGet]
        public IActionResult Login(string returnUrl = "/")
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string returnUrl = "/")
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Validate credentials
            bool isValid = false;
            string userRole = "";
            string userId = "";
            string userName = "";

            // Check if admin login
            if (model.Username == "Admin" && model.Password == DefaultPassword)
            {
                isValid = true;
                userRole = "Admin";
                userId = "1";
                userName = "Administrador";
            }
            // Check empleado login (using IdEmpleado as identifier)
            else if (model.Password == DefaultPassword && !string.IsNullOrEmpty(model.Username))
            {
                // Try to validate as empleado ID
                int empId;
                if (int.TryParse(model.Username, out empId))
                {
                    isValid = true;
                    userRole = "Empleado";
                    userId = model.Username;
                    userName = $"Empleado {empId}";
                }
            }
            // Check cliente login (using IdCliente as identifier)
            else if (model.Password == DefaultPassword && !string.IsNullOrEmpty(model.Username))
            {
                int cliId;
                if (int.TryParse(model.Username, out cliId))
                {
                    isValid = true;
                    userRole = "Cliente";
                    userId = model.Username;
                    userName = $"Cliente {cliId}";
                }
            }

            if (isValid)
            {
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.Name, userName),
                    new Claim(ClaimTypes.NameIdentifier, userId),
                    new Claim(ClaimTypes.Role, userRole),
                    new Claim("Password", DefaultPassword) // Store for validation in filter
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = model.RememberMe,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30)
                };

                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(claimsIdentity), authProperties);

                return LocalRedirect(string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl);
            }

            ModelState.AddModelError("", "Nombre de usuario o contraseña incorrectos.");
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }
    }

    public class LoginViewModel
    {
        [Required]
        [Display(Name = "Usuario")]
        public string Username { get; set; }

        [Required]
        [DataType(DataType.Password)]
        [Display(Name = "Contraseña")]
        public string Password { get; set; }

        [Display(Name = "Recordarme")]
        public bool RememberMe { get; set; }
    }
}