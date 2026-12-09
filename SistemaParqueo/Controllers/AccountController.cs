using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaParqueo.Models;
using SistemaParqueo.Repositories.Interfaces;

namespace SistemaParqueo.Controllers;

public class AccountController : Controller
{
    private const string ProviderClaim = "prq:oauth_provider";
    private readonly IUsuariosRepository _usuariosRepository;
    private readonly IWebHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    public AccountController(
        IUsuariosRepository usuariosRepository,
        IWebHostEnvironment environment,
        IConfiguration configuration)
    {
        _usuariosRepository = usuariosRepository;
        _environment = environment;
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

        ViewBag.ReturnUrl = returnUrl;
        ViewBag.EnableQuickLogin = _environment.IsDevelopment();
        ViewBag.GoogleLoginEnabled = GoogleLoginConfigured();
        return View();
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ExternalLogin(string provider, string? returnUrl = null)
    {
        if (!GoogleLoginConfigured())
        {
            TempData["LoginError"] = "Google OAuth no está configurado. Añade ClientId y ClientSecret en la configuración.";
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        if (!string.Equals(provider, GoogleDefaults.AuthenticationScheme, StringComparison.Ordinal))
        {
            return BadRequest("Proveedor de autenticación no admitido.");
        }

        var callbackUrl = Url.Action(nameof(GoogleResponse), "Account", new { returnUrl })
            ?? throw new InvalidOperationException("No se pudo crear la URL de retorno de autenticación.");
        var properties = new AuthenticationProperties { RedirectUri = callbackUrl };
        properties.Items["prompt"] = "select_account";
        return Challenge(properties, GoogleDefaults.AuthenticationScheme);
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult GoogleResponse(string? returnUrl = null)
    {
        return RedirectToLocal(returnUrl);
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickLogin(string correo, string? returnUrl = null)
    {
        if (!_environment.IsDevelopment())
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(correo))
        {
            TempData["LoginError"] = "Indica el correo de un usuario existente.";
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        var usuario = _usuariosRepository.BuscarPorCorreo(correo.Trim());
        if (usuario == null || !usuario.Activo)
        {
            TempData["LoginError"] = "No se encontró un usuario activo con ese correo.";
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        var identity = CrearIdentidad(usuario, _usuariosRepository.ObtenerRoles(usuario.Id));
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));
        return RedirectToLocal(returnUrl);
    }

    [Authorize]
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

    [Authorize(Roles = "Administrador")]
    [HttpGet]
    public IActionResult GestionarUsuarios()
    {
        CargarDatosGestionUsuarios();
        return View(_usuariosRepository.ListarUsuariosConRoles());
    }

    [Authorize(Roles = "Administrador")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult GestionarUsuarios(int usuarioId, int idRole)
    {
        var usuarios = _usuariosRepository.ListarUsuariosConRoles().ToList();
        var usuario = usuarios.SingleOrDefault(entity => entity.Id == usuarioId);
        var rolesDisponibles = ObtenerRolesDisponibles();
        if (usuario == null)
        {
            return NotFound();
        }
        if (!rolesDisponibles.Any(role => role.Id == idRole))
        {
            return BadRequest("El rol seleccionado no es válido.");
        }
        var administratorRole = rolesDisponibles.Single(role => role.Nombre == "Administrador");
        if (usuario.PrqUsuariosRoles.Any(relacion =>
                relacion.IdRoleNavigation.Nombre == "Administrador") &&
            idRole != administratorRole.Id &&
            usuarios.Count(entity => entity.PrqUsuariosRoles.Any(relacion =>
                relacion.IdRoleNavigation.Nombre == "Administrador")) <= 1)
        {
            TempData["GestionError"] = "No se puede quitar el rol del único administrador.";
            return RedirectToAction(nameof(GestionarUsuarios));
        }

        _usuariosRepository.CambiarRol(usuarioId, idRole);
        TempData["GestionMensaje"] = "El rol del usuario se actualizó correctamente.";
        CargarDatosGestionUsuarios();
        return View(_usuariosRepository.ListarUsuariosConRoles());
    }

    private void CargarDatosGestionUsuarios()
    {
        ViewBag.Roles = ObtenerRolesDisponibles();
        ViewBag.GestionMensaje = TempData["GestionMensaje"];
        ViewBag.GestionError = TempData["GestionError"];
    }

    private List<PrqRole> ObtenerRolesDisponibles()
    {
        return _usuariosRepository.ListarRoles().ToList();
    }

    private ClaimsIdentity CrearIdentidad(PrqUsuario usuario, IEnumerable<PrqRole> roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.IdExterno),
            new(ClaimTypes.Name, usuario.Nombre),
            new(ClaimTypes.Email, usuario.Correo),
            new(ProviderClaim, usuario.ProveedorOAuth)
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role.Nombre)));
        return new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    }

    private bool GoogleLoginConfigured()
    {
        return !string.IsNullOrWhiteSpace(_configuration["Authentication:Google:ClientId"]) &&
            !string.IsNullOrWhiteSpace(_configuration["Authentication:Google:ClientSecret"]);
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
    }
}
