using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaParqueo.Models;
using SistemaParqueo.Models.ViewModels;

namespace SistemaParqueo.Controllers;

public class IngresosController : Controller
{
    private const string CajeroOAdministrador = "Cajero,Administrador";
    private readonly HttpClient _api;
    private readonly ILogger<IngresosController> _logger;

    public IngresosController(IHttpClientFactory httpClientFactory, ILogger<IngresosController> logger)
    {
        _api = httpClientFactory.CreateClient("ParqueoApi");
        _logger = logger;
    }

    [AllowAnonymous]
    public async Task<IActionResult> Index()
    {
        try
        {
            var ingresos = await _api.GetFromJsonAsync<List<PrqIngresoautomovile>>("api/IngresosApi")
                ?? throw new InvalidOperationException("El Web API devolvió una lista de ingresos vacía.");
            foreach (var ingreso in ingresos)
            {
                ingreso.ParqueoAsociado = ingreso.IdParqueoNavigation;
            }

            return View(ingresos);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo consultar la lista de ingresos en el Web API.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "No fue posible conectarse al Web API de ingresos.");
        }
    }

    [AllowAnonymous]
    public async Task<IActionResult> Details(int id)
    {
        try
        {
            var ingreso = await ObtenerIngresoAsync(id);
            return ingreso == null ? NotFound() : View(ingreso);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo consultar el ingreso {IngresoId} en el Web API.", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "No fue posible conectarse al Web API de ingresos.");
        }
    }

    [Authorize(Roles = CajeroOAdministrador)]
    [HttpGet]
    public async Task<IActionResult> RegistrarEntrada()
    {
        var model = new RegistrarEntradaViewModel();
        try
        {
            await CargarOpcionesEntradaAsync(model);
            return View(model);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudieron cargar automóviles y parqueos para registrar una entrada.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "No fue posible cargar los datos necesarios desde el Web API.");
        }
    }

    [Authorize(Roles = CajeroOAdministrador)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegistrarEntrada(RegistrarEntradaViewModel model)
    {
        try
        {
            await CargarOpcionesEntradaAsync(model);
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (!model.Automoviles.Any(auto => auto.Id == model.IdAutomovil))
            {
                ModelState.AddModelError(nameof(model.IdAutomovil), "El automóvil seleccionado no existe.");
                return View(model);
            }
            if (!model.Parqueos.Any(parqueo => parqueo.Id == model.IdParqueo))
            {
                ModelState.AddModelError(nameof(model.IdParqueo), "El parqueo seleccionado no existe.");
                return View(model);
            }

            var ingresos = await _api.GetFromJsonAsync<List<PrqIngresoautomovile>>("api/IngresosApi")
                ?? throw new InvalidOperationException("El Web API devolvió una lista de ingresos vacía.");
            if (ingresos.Any(ingreso =>
                    ingreso.IdAutomovil == model.IdAutomovil && !ingreso.FechaHoraSalida.HasValue))
            {
                ModelState.AddModelError(nameof(model.IdAutomovil),
                    "El automóvil ya tiene una entrada activa.");
                return View(model);
            }

            var entrada = new PrqIngresoautomovile
            {
                IdAutomovil = model.IdAutomovil,
                IdParqueo = model.IdParqueo,
                FechaHoraEntrada = DateTime.UtcNow
            };
            using var response = await _api.PostAsJsonAsync("api/IngresosApi", entrada);
            if (!response.IsSuccessStatusCode)
            {
                await AgregarErrorApi(response, "registrar la entrada");
                return View(model);
            }

            return RedirectToAction(nameof(Index));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo registrar una entrada en el Web API.");
            ModelState.AddModelError(string.Empty, "No fue posible conectarse al Web API de ingresos.");
            return View(model);
        }
    }

    [Authorize(Roles = CajeroOAdministrador)]
    [HttpGet]
    public async Task<IActionResult> RegistrarSalida(int id)
    {
        try
        {
            var ingreso = await ObtenerIngresoAsync(id);
            if (ingreso == null)
            {
                return NotFound();
            }
            if (ingreso.FechaHoraSalida.HasValue)
            {
                return BadRequest("Este ingreso ya tiene registrada su salida.");
            }

            return View(await CrearModeloSalidaAsync(ingreso));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo preparar la salida del ingreso {IngresoId}.", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "No fue posible conectarse al Web API de ingresos.");
        }
    }

    [Authorize(Roles = CajeroOAdministrador)]
    [HttpPost, ActionName("RegistrarSalida")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmarSalida(int id)
    {
        try
        {
            var ingreso = await ObtenerIngresoAsync(id);
            if (ingreso == null)
            {
                return NotFound();
            }
            if (ingreso.FechaHoraSalida.HasValue)
            {
                return BadRequest("Este ingreso ya tiene registrada su salida.");
            }

            var salidaUtc = DateTime.UtcNow;
            var entradaUtc = ComoUtc(ingreso.FechaHoraEntrada);
            if (salidaUtc < entradaUtc)
            {
                return BadRequest("La hora de entrada es posterior a la hora actual.");
            }

            var precioPorHora = await ObtenerPrecioPorHoraAsync(ingreso);
            var monto = CalcularMonto(entradaUtc, salidaUtc, precioPorHora);
            var actualizacion = new PrqIngresoautomovile
            {
                Consecutivo = ingreso.Consecutivo,
                IdAutomovil = ingreso.IdAutomovil,
                IdParqueo = ingreso.IdParqueo,
                FechaHoraEntrada = entradaUtc,
                FechaHoraSalida = salidaUtc
            };
            using var response = await _api.PutAsJsonAsync($"api/IngresosApi/{id}", actualizacion);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return NotFound();
            }
            if (!response.IsSuccessStatusCode)
            {
                await AgregarErrorApi(response, "registrar la salida");
                return View(await CrearModeloSalidaAsync(ingreso));
            }

            TempData["CobroRegistrado"] = $"Salida registrada. Total a cancelar: ₡ {monto:N2}";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo registrar la salida del ingreso {IngresoId}.", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "No fue posible conectarse al Web API de ingresos.");
        }
    }

    [Authorize(Roles = "Administrador")]
    [HttpGet]
    public async Task<IActionResult> Eliminar(int id)
    {
        try
        {
            var ingreso = await ObtenerIngresoAsync(id);
            return ingreso == null ? NotFound() : View(ingreso);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo consultar el ingreso {IngresoId} para eliminarlo.", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "No fue posible conectarse al Web API de ingresos.");
        }
    }

    [Authorize(Roles = "Administrador")]
    [HttpPost, ActionName("Eliminar")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EliminarConfirmado(int id)
    {
        try
        {
            using var response = await _api.DeleteAsync($"api/IngresosApi/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return NotFound();
            }
            if (!response.IsSuccessStatusCode)
            {
                await AgregarErrorApi(response, "eliminar el ingreso");
                return StatusCode((int)response.StatusCode, "No se pudo eliminar el ingreso.");
            }

            return RedirectToAction(nameof(Index));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo eliminar el ingreso {IngresoId} en el Web API.", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "No fue posible conectarse al Web API de ingresos.");
        }
    }

    private async Task<PrqIngresoautomovile?> ObtenerIngresoAsync(int id)
    {
        using var response = await _api.GetAsync($"api/IngresosApi/{id}");
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        var ingreso = await response.Content.ReadFromJsonAsync<PrqIngresoautomovile>()
            ?? throw new InvalidOperationException($"El Web API devolvió vacío el ingreso {id}.");
        ingreso.ParqueoAsociado = ingreso.IdParqueoNavigation;
        return ingreso;
    }

    private async Task CargarOpcionesEntradaAsync(RegistrarEntradaViewModel model)
    {
        model.Automoviles = await _api.GetFromJsonAsync<List<PrqAutomovile>>("api/AutomovilesApi/buscar")
            ?? throw new InvalidOperationException("El Web API devolvió vacía la lista de automóviles.");
        model.Parqueos = await _api.GetFromJsonAsync<List<PrqParqueo>>("api/ParqueosApi")
            ?? throw new InvalidOperationException("El Web API devolvió vacía la lista de parqueos.");
    }

    private async Task<decimal> ObtenerPrecioPorHoraAsync(PrqIngresoautomovile ingreso)
    {
        if (ingreso.IdParqueoNavigation != null)
        {
            return ingreso.IdParqueoNavigation.PrecioPorHora;
        }

        var parqueo = await _api.GetFromJsonAsync<PrqParqueo>($"api/ParqueosApi/{ingreso.IdParqueo}")
            ?? throw new InvalidOperationException($"No se encontró el parqueo {ingreso.IdParqueo}.");
        return parqueo.PrecioPorHora;
    }

    private async Task<RegistrarSalidaViewModel> CrearModeloSalidaAsync(PrqIngresoautomovile ingreso)
    {
        var entradaUtc = ComoUtc(ingreso.FechaHoraEntrada);
        var salidaUtc = DateTime.UtcNow;
        var precioPorHora = await ObtenerPrecioPorHoraAsync(ingreso);
        return new RegistrarSalidaViewModel
        {
            Ingreso = ingreso,
            FechaHoraSalidaUtc = salidaUtc,
            PrecioPorHora = precioPorHora,
            TotalEstimado = CalcularMonto(entradaUtc, salidaUtc, precioPorHora)
        };
    }

    private async Task AgregarErrorApi(HttpResponseMessage response, string operacion)
    {
        var detalle = await response.Content.ReadAsStringAsync();
        _logger.LogError("El Web API respondió {StatusCode} al {Operacion}: {Detalle}",
            (int)response.StatusCode, operacion, detalle);
        ModelState.AddModelError(string.Empty,
            $"El Web API rechazó la operación (código {(int)response.StatusCode}).");
    }

    private static DateTime ComoUtc(DateTime valor)
    {
        return valor.Kind switch
        {
            DateTimeKind.Utc => valor,
            DateTimeKind.Local => valor.ToUniversalTime(),
            _ => DateTime.SpecifyKind(valor, DateTimeKind.Utc)
        };
    }

    private static decimal CalcularMonto(DateTime entrada, DateTime salida, decimal precioPorHora)
    {
        var horasCobrables = (decimal)Math.Ceiling(Math.Max(0, (salida - entrada).TotalHours));
        return horasCobrables * precioPorHora;
    }
}
