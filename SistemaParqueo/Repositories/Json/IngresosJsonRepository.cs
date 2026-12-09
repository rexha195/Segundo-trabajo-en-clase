using SistemaParqueo.Models;
using SistemaParqueo.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SistemaParqueo.Repositories.Json;

public class IngresosJsonRepository : IIngresosRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        ReferenceHandler = ReferenceHandler.IgnoreCycles
    };

    private readonly string _filePath;
    private List<PrqIngresoautomovile> _ingresos;
    private readonly IAutomovilesRepository _automovilesRepo;
    private readonly IParqueosRepository _parqueosRepo;

    public IngresosJsonRepository(
        IAutomovilesRepository automovilesRepo,
        IParqueosRepository parqueosRepo,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        _automovilesRepo = automovilesRepo;
        _parqueosRepo = parqueosRepo;

        var configuredPath = configuration["OrigenDatos:Archivos:Ingresos"]
            ?? throw new InvalidOperationException("Falta configurar OrigenDatos:Archivos:Ingresos.");
        _filePath = Path.GetFullPath(configuredPath, environment.ContentRootPath);

        if (File.Exists(_filePath))
        {
            string json = File.ReadAllText(_filePath);
            _ingresos = JsonSerializer.Deserialize<List<PrqIngresoautomovile>>(json, JsonOptions) ?? new List<PrqIngresoautomovile>();
            
            foreach (var ingreso in _ingresos)
            {
                ingreso.IdAutomovilNavigation = _automovilesRepo.ObtenerPorId(ingreso.IdAutomovil);
                ingreso.IdParqueoNavigation = _parqueosRepo.ObtenerPorId(ingreso.IdParqueo);
            }
        }
        else
        {
            _ingresos = new List<PrqIngresoautomovile>();
        }
    }

    public IEnumerable<PrqIngresoautomovile> ObtenerTodos()
    {
        return _ingresos
            .OrderByDescending(ingreso => ingreso.FechaHoraEntrada)
            .ToList();
    }

    public PrqIngresoautomovile ObtenerPorId(int id)
    {
        return _ingresos.FirstOrDefault(i => i.Consecutivo == id);
    }

    public IEnumerable<PrqIngresoautomovile> ObtenerPorAutomovil(int idAutomovil)
    {
        return _ingresos
            .Where(i => i.IdAutomovil == idAutomovil)
            .OrderByDescending(i => i.FechaHoraEntrada)
            .ToList();
    }

    public decimal ObtenerPrecioPorHoraPorParqueo(int idParqueo)
    {
        var parqueo = _parqueosRepo.ObtenerPorId(idParqueo);
        return parqueo?.PrecioPorHora ?? 0;
    }

    public IReadOnlyList<EstadisticaHorariaDto> ObtenerEstadisticasPorHora(int idParqueo, DateTime fecha, string tipoMovimiento)
    {
        var fechaConsulta = fecha.Date;
        var esEntrada = string.Equals(tipoMovimiento, "entrada", StringComparison.OrdinalIgnoreCase);
        var esSalida = string.Equals(tipoMovimiento, "salida", StringComparison.OrdinalIgnoreCase);
        if (!esEntrada && !esSalida)
        {
            throw new ArgumentException("El tipo de movimiento debe ser 'entrada' o 'salida'.", nameof(tipoMovimiento));
        }

        var ingresosPorHora = _ingresos
            .Where(i => i.IdParqueo == idParqueo &&
                        (esEntrada
                            ? i.FechaHoraEntrada.Date == fechaConsulta
                            : i.FechaHoraSalida.HasValue && i.FechaHoraSalida.Value.Date == fechaConsulta))
            .Select(i => new
            {
                Hora = esEntrada
                    ? i.FechaHoraEntrada.Hour
                    : i.FechaHoraSalida!.Value.Hour,
                Tipo = (i.IdAutomovilNavigation ?? _automovilesRepo.ObtenerPorId(i.IdAutomovil))?.Tipo
            })
            .ToList();

        return Enumerable.Range(0, 24)
            .Select(hora =>
            {
                var movimientos = ingresosPorHora.Where(i => i.Hora == hora).ToList();
                return new EstadisticaHorariaDto
                {
                    Hora = hora,
                    Total = movimientos.Count,
                    TotalSedan = movimientos.Count(i => string.Equals(i.Tipo, "sedán", StringComparison.OrdinalIgnoreCase)),
                    Total4x4 = movimientos.Count(i => string.Equals(i.Tipo, "4x4", StringComparison.OrdinalIgnoreCase)),
                    TotalOtros = movimientos.Count(i =>
                        !string.Equals(i.Tipo, "sedán", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(i.Tipo, "4x4", StringComparison.OrdinalIgnoreCase))
                };
            })
            .ToList();
    }

    public IEnumerable<PrqIngresoautomovile> ObtenerPorTipoYFechas(string tipo, DateTime fechaInicio, DateTime fechaFin)
    {
        var filtrados = _ingresos
            .Where(i => i.IdAutomovilNavigation != null && 
                        i.IdAutomovilNavigation.Tipo.Contains(tipo, StringComparison.OrdinalIgnoreCase) && 
                        i.FechaHoraEntrada >= fechaInicio && 
                        i.FechaHoraEntrada <= fechaFin)
            .ToList();

        foreach (var ingreso in filtrados)
        {
            decimal precio = ObtenerPrecioPorHoraPorParqueo(ingreso.IdParqueo);
            if (ingreso.IdParqueoNavigation != null)
            {
                ingreso.IdParqueoNavigation.PrecioPorHora = precio;
                ingreso.ParqueoAsociado = ingreso.IdParqueoNavigation;
            }
        }
        return filtrados;
    }

    public IEnumerable<PrqIngresoautomovile> ObtenerPorProvinciaYFechas(string nombreProvincia, DateTime fechaInicio, DateTime fechaFin)
    {
        var filtrados = _ingresos
            .Where(i => i.IdParqueoNavigation != null && 
                        i.IdParqueoNavigation.NombreProvincia.Contains(nombreProvincia, StringComparison.OrdinalIgnoreCase) && 
                        i.FechaHoraEntrada >= fechaInicio && 
                        i.FechaHoraEntrada <= fechaFin)
            .ToList();

        foreach (var ingreso in filtrados)
        {
            decimal precio = ObtenerPrecioPorHoraPorParqueo(ingreso.IdParqueo);
            if (ingreso.IdParqueoNavigation != null)
            {
                ingreso.IdParqueoNavigation.PrecioPorHora = precio;
                ingreso.ParqueoAsociado = ingreso.IdParqueoNavigation;
            }
        }
        return filtrados;
    }

    // --- NUEVOS MÉTODOS PUNTO 9 (JSON) ---

    private void GuardarCambios()
    {
        string json = JsonSerializer.Serialize(_ingresos, JsonOptions);
        File.WriteAllText(_filePath, json);
    }

    public void Insertar(PrqIngresoautomovile ingreso)
    {
        ingreso.Consecutivo = _ingresos.Any() ? _ingresos.Max(i => i.Consecutivo) + 1 : 1;
        _ingresos.Add(ingreso);
        GuardarCambios();
    }

    public void Actualizar(PrqIngresoautomovile ingreso)
    {
        var existente = _ingresos.FirstOrDefault(i => i.Consecutivo == ingreso.Consecutivo);
        if (existente != null)
        {
            existente.IdParqueo = ingreso.IdParqueo;
            existente.IdAutomovil = ingreso.IdAutomovil;
            existente.FechaHoraEntrada = ingreso.FechaHoraEntrada;
            existente.FechaHoraSalida = ingreso.FechaHoraSalida;
            GuardarCambios();
        }
    }

    public void Borrar(int id)
    {
        var ingreso = _ingresos.FirstOrDefault(i => i.Consecutivo == id);
        if (ingreso != null)
        {
            _ingresos.Remove(ingreso);
            GuardarCambios();
        }
    }
}