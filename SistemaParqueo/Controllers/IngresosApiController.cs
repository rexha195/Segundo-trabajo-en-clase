using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using SistemaParqueo.Hubs;
using SistemaParqueo.Models;
using SistemaParqueo.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SistemaParqueo.Controllers;

[Route("api/[controller]")]
[ApiController]
public class IngresosApiController : ControllerBase
{
    private readonly IIngresosRepository _repository;
    private readonly IHubContext<ParqueoHub> _hubContext;

    public IngresosApiController(IIngresosRepository repository, IHubContext<ParqueoHub> hubContext)
    {
        _repository = repository;
        _hubContext = hubContext;
    }

    // GET: api/IngresosApi
    [HttpGet]
    public ActionResult<IEnumerable<PrqIngresoautomovile>> GetAll()
    {
        return Ok(_repository.ObtenerTodos());
    }

    // GET: api/IngresosApi/5
    [HttpGet("{id}")]
    public ActionResult<PrqIngresoautomovile> GetById(int id)
    {
        var ingreso = _repository.ObtenerPorId(id);
        if (ingreso == null) return NotFound();
        return Ok(ingreso);
    }

    // GET: api/IngresosApi/porAutomovil/5
    [HttpGet("porAutomovil/{idAutomovil:int}")]
    public ActionResult<IEnumerable<PrqIngresoautomovile>> GetByAutomovil(int idAutomovil)
    {
        return Ok(_repository.ObtenerPorAutomovil(idAutomovil));
    }

    // GET: api/IngresosApi/estadisticas
    [HttpGet("estadisticas")]
    public ActionResult<IReadOnlyList<EstadisticaHorariaDto>> ObtenerEstadisticas(
        [FromQuery] int idParqueo,
        [FromQuery] DateTime fecha,
        [FromQuery] string tipoMovimiento = "entrada")
    {
        if (!string.Equals(tipoMovimiento, "entrada", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(tipoMovimiento, "salida", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("El tipo de movimiento debe ser 'entrada' o 'salida'.");
        }

        return Ok(_repository.ObtenerEstadisticasPorHora(idParqueo, fecha, tipoMovimiento));
    }

    // GET: api/IngresosApi/buscarPorTipo
    [HttpGet("buscarPorTipo")]
    public ActionResult<IEnumerable<PrqIngresoautomovile>> GetByTipo([FromQuery] string tipo, [FromQuery] DateTime fechaInicio, [FromQuery] DateTime fechaFin)
    {
        var resultados = _repository.ObtenerPorTipoYFechas(tipo, fechaInicio, fechaFin);
        return Ok(resultados);
    }

    // GET: api/IngresosApi/buscarPorProvincia
    [HttpGet("buscarPorProvincia")]
    public ActionResult<IEnumerable<PrqIngresoautomovile>> GetByProvincia([FromQuery] string provincia, [FromQuery] DateTime fechaInicio, [FromQuery] DateTime fechaFin)
    {
        var resultados = _repository.ObtenerPorProvinciaYFechas(provincia, fechaInicio, fechaFin);
        return Ok(resultados);
    }

    // POST: api/IngresosApi
    [HttpPost]
    public async Task<ActionResult> Insertar([FromBody] PrqIngresoautomovile ingreso)
    {
        if (ingreso == null) return BadRequest();
        _repository.Insertar(ingreso);
        var fecha = ingreso.FechaHoraEntrada.Date;
        var estadisticas = _repository.ObtenerEstadisticasPorHora(ingreso.IdParqueo, fecha, "entrada");
        await _hubContext.Clients.All.SendAsync(
            "ActualizarGraficas", ingreso.IdParqueo, fecha, "entrada", estadisticas);
        return CreatedAtAction(nameof(GetById), new { id = ingreso.Consecutivo }, ingreso);
    }

    // PUT: api/IngresosApi/5
    [HttpPut("{id}")]
    public async Task<ActionResult> Actualizar(int id, [FromBody] PrqIngresoautomovile ingreso)
    {
        if (id != ingreso.Consecutivo) return BadRequest("El ID de la ruta no coincide con el consecutivo del objeto.");
        
        var existente = _repository.ObtenerPorId(id);
        if (existente == null) return NotFound();

        _repository.Actualizar(ingreso);
        var tipoMovimiento = ingreso.FechaHoraSalida.HasValue ? "salida" : "entrada";
        var fecha = tipoMovimiento == "salida"
            ? ingreso.FechaHoraSalida!.Value.Date
            : ingreso.FechaHoraEntrada.Date;
        var estadisticas = _repository.ObtenerEstadisticasPorHora(ingreso.IdParqueo, fecha, tipoMovimiento);
        await _hubContext.Clients.All.SendAsync(
            "ActualizarGraficas", ingreso.IdParqueo, fecha, tipoMovimiento, estadisticas);
        return NoContent();
    }

    // DELETE: api/IngresosApi/5
    [HttpDelete("{id}")]
    public ActionResult Borrar(int id)
    {
        var existente = _repository.ObtenerPorId(id);
        if (existente == null) return NotFound();

        _repository.Borrar(id);
        return NoContent();
    }
}