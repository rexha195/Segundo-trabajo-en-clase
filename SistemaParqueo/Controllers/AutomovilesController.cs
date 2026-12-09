using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaParqueo.Models;
using SistemaParqueo.Models.ViewModels;

namespace SistemaParqueo.Controllers;

public class AutomovilesController : Controller
{
    private readonly HttpClient _api;
    private readonly ILogger<AutomovilesController> _logger;

    public AutomovilesController(IHttpClientFactory httpClientFactory, ILogger<AutomovilesController> logger)
    {
        _api = httpClientFactory.CreateClient("ParqueoApi");
        _logger = logger;
    }

    public async Task<IActionResult> Index(int? anioInferior, int? anioSuperior)
    {
        var model = new AutomovilIndexViewModel
        {
            AnioInferior = anioInferior,
            AnioSuperior = anioSuperior
        };

        if (anioInferior.HasValue && anioSuperior.HasValue && anioInferior > anioSuperior)
        {
            ModelState.AddModelError(string.Empty, "El año inferior no puede ser mayor que el año superior.");
            return View(model);
        }

        var query = new List<string>();
        if (anioInferior.HasValue)
            query.Add($"anioInicio={Uri.EscapeDataString(anioInferior.Value.ToString())}");
        if (anioSuperior.HasValue)
            query.Add($"anioFin={Uri.EscapeDataString(anioSuperior.Value.ToString())}");

        try
        {
            var url = "api/AutomovilesApi/buscar";
            if (query.Count > 0)
                url += "?" + string.Join("&", query);

            var automoviles = await _api.GetFromJsonAsync<List<PrqAutomovile>>(url);
            model.Automoviles = automoviles ?? [];
            return View(model);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo consultar la lista de automóviles en el Web API.");
            ModelState.AddModelError(string.Empty, "No fue posible conectarse al Web API de automóviles.");
            return View(model);
        }
    }

    public IActionResult ConsultaMaestroDetalle()
    {
        return View();
    }

    public async Task<IActionResult> Details(int id)
    {
        var automovil = await ObtenerAutomovil(id);
        return automovil == null ? NotFound() : View(automovil);
    }

    [Authorize(Roles = "Administrador")]
    public IActionResult Create()
    {
        return View(new AutomovilFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Create(AutomovilFormViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        try
        {
            using var response = await _api.PostAsJsonAsync("api/AutomovilesApi", AEntidad(model));
            if (!response.IsSuccessStatusCode)
            {
                await AgregarErrorApi(response);
                return View(model);
            }

            return RedirectToAction(nameof(Index));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo crear el automóvil en el Web API.");
            ModelState.AddModelError(string.Empty, "No fue posible conectarse al Web API de automóviles.");
            return View(model);
        }
    }

    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Edit(int id)
    {
        var automovil = await ObtenerAutomovil(id);
        if (automovil == null)
            return NotFound();

        return View(DesdeEntidad(automovil));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Edit(int id, AutomovilFormViewModel model)
    {
        if (id != model.Id)
            return BadRequest();
        if (!ModelState.IsValid)
            return View(model);

        try
        {
            using var response = await _api.PutAsJsonAsync($"api/AutomovilesApi/{id}", AEntidad(model));
            if (response.StatusCode == HttpStatusCode.NotFound)
                return NotFound();
            if (!response.IsSuccessStatusCode)
            {
                await AgregarErrorApi(response);
                return View(model);
            }

            return RedirectToAction(nameof(Index));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo actualizar el automóvil {AutomovilId} en el Web API.", id);
            ModelState.AddModelError(string.Empty, "No fue posible conectarse al Web API de automóviles.");
            return View(model);
        }
    }

    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> Delete(int id)
    {
        var automovil = await ObtenerAutomovil(id);
        return automovil == null ? NotFound() : View(automovil);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Administrador")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        try
        {
            using var response = await _api.DeleteAsync($"api/AutomovilesApi/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound)
                return NotFound();
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("El Web API respondió {StatusCode} al eliminar el automóvil {AutomovilId}.",
                    (int)response.StatusCode, id);
                return StatusCode((int)response.StatusCode, "No se pudo eliminar el automóvil.");
            }

            return RedirectToAction(nameof(Index));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo eliminar el automóvil {AutomovilId} en el Web API.", id);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "No fue posible conectarse al Web API de automóviles.");
        }
    }

    private async Task<PrqAutomovile?> ObtenerAutomovil(int id)
    {
        try
        {
            using var response = await _api.GetAsync($"api/AutomovilesApi/{id}");
            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<PrqAutomovile>();
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se pudo consultar el automóvil {AutomovilId} en el Web API.", id);
            throw;
        }
    }

    private async Task AgregarErrorApi(HttpResponseMessage response)
    {
        var detalle = await response.Content.ReadAsStringAsync();
        _logger.LogError("El Web API respondió {StatusCode}: {Detalle}", (int)response.StatusCode, detalle);
        ModelState.AddModelError(string.Empty,
            $"El Web API rechazó la operación (código {(int)response.StatusCode}).");
    }

    private static PrqAutomovile AEntidad(AutomovilFormViewModel model)
    {
        return new PrqAutomovile
        {
            Id = model.Id,
            Color = model.Color,
            Ano = model.Ano,
            Fabricante = model.Fabricante,
            Tipo = model.Tipo
        };
    }

    private static AutomovilFormViewModel DesdeEntidad(PrqAutomovile automovil)
    {
        return new AutomovilFormViewModel
        {
            Id = automovil.Id,
            Color = automovil.Color,
            Ano = automovil.Ano,
            Fabricante = automovil.Fabricante,
            Tipo = automovil.Tipo
        };
    }
}
