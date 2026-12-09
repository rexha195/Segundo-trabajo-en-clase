using Microsoft.EntityFrameworkCore;
using SistemaParqueo.Models;
using SistemaParqueo.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SistemaParqueo.Repositories.Context;

public class IngresosContextRepository : IIngresosRepository
{
    private readonly ParqueoContext _context;

    public IngresosContextRepository(ParqueoContext context)
    {
        _context = context;
    }

    public IEnumerable<PrqIngresoautomovile> ObtenerTodos()
    {
        var ingresos = _context.PrqIngresoautomoviles
            .AsNoTracking()
            .Include(ingreso => ingreso.IdAutomovilNavigation)
            .Include(ingreso => ingreso.IdParqueoNavigation)
            .OrderByDescending(ingreso => ingreso.FechaHoraEntrada)
            .ToList();

        foreach (var ingreso in ingresos)
        {
            ingreso.ParqueoAsociado = ingreso.IdParqueoNavigation;
        }

        return ingresos;
    }

    public PrqIngresoautomovile ObtenerPorId(int id)
    {
        return _context.PrqIngresoautomoviles
            .Include(i => i.IdAutomovilNavigation)
            .Include(i => i.IdParqueoNavigation)
            .FirstOrDefault(i => i.Consecutivo == id);
    }

    public IEnumerable<PrqIngresoautomovile> ObtenerPorAutomovil(int idAutomovil)
    {
        return _context.PrqIngresoautomoviles
            .AsNoTracking()
            .Where(i => i.IdAutomovil == idAutomovil)
            .OrderByDescending(i => i.FechaHoraEntrada)
            .ToList();
    }

    public decimal ObtenerPrecioPorHoraPorParqueo(int idParqueo)
    {
        var parqueo = _context.PrqParqueos.Find(idParqueo);
        return parqueo?.PrecioPorHora ?? 0;
    }

    public IReadOnlyList<EstadisticaHorariaDto> ObtenerEstadisticasPorHora(int idParqueo, DateTime fecha, string tipoMovimiento)
    {
        var inicioUtc = DateTime.SpecifyKind(fecha.Date, DateTimeKind.Utc);
        var finUtc = inicioUtc.AddDays(1);
        var esEntrada = string.Equals(tipoMovimiento, "entrada", StringComparison.OrdinalIgnoreCase);
        var esSalida = string.Equals(tipoMovimiento, "salida", StringComparison.OrdinalIgnoreCase);
        if (!esEntrada && !esSalida)
        {
            throw new ArgumentException("El tipo de movimiento debe ser 'entrada' o 'salida'.", nameof(tipoMovimiento));
        }

        var ingresosPorHora = esEntrada
            ? _context.PrqIngresoautomoviles
                .AsNoTracking()
                .Where(i => i.IdParqueo == idParqueo &&
                            i.FechaHoraEntrada >= inicioUtc &&
                            i.FechaHoraEntrada < finUtc)
                .Select(i => new
                {
                    Hora = i.FechaHoraEntrada.Hour,
                    Tipo = i.IdAutomovilNavigation!.Tipo
                })
                .ToList()
            : _context.PrqIngresoautomoviles
                .AsNoTracking()
                .Where(i => i.IdParqueo == idParqueo &&
                            i.FechaHoraSalida.HasValue &&
                            i.FechaHoraSalida.Value >= inicioUtc &&
                            i.FechaHoraSalida.Value < finUtc)
                .Select(i => new
                {
                    Hora = i.FechaHoraSalida!.Value.Hour,
                    Tipo = i.IdAutomovilNavigation!.Tipo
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
        var ingresos = _context.PrqIngresoautomoviles
            .Include(i => i.IdAutomovilNavigation)
            .Include(i => i.IdParqueoNavigation)
            .Where(i => i.IdAutomovilNavigation.Tipo.Contains(tipo) && 
                        i.FechaHoraEntrada >= fechaInicio && 
                        i.FechaHoraEntrada <= fechaFin)
            .ToList();

        foreach (var ingreso in ingresos)
        {
            decimal precio = ObtenerPrecioPorHoraPorParqueo(ingreso.IdParqueo);
            if (ingreso.IdParqueoNavigation != null)
            {
                ingreso.IdParqueoNavigation.PrecioPorHora = precio;
                ingreso.ParqueoAsociado = ingreso.IdParqueoNavigation;
            }
        }
        return ingresos;
    }

    public IEnumerable<PrqIngresoautomovile> ObtenerPorProvinciaYFechas(string nombreProvincia, DateTime fechaInicio, DateTime fechaFin)
    {
        var ingresos = _context.PrqIngresoautomoviles
            .Include(i => i.IdAutomovilNavigation)
            .Include(i => i.IdParqueoNavigation)
            .Where(i => i.IdParqueoNavigation.NombreProvincia.Contains(nombreProvincia) && 
                        i.FechaHoraEntrada >= fechaInicio && 
                        i.FechaHoraEntrada <= fechaFin)
            .ToList();

        foreach (var ingreso in ingresos)
        {
            decimal precio = ObtenerPrecioPorHoraPorParqueo(ingreso.IdParqueo);
            if (ingreso.IdParqueoNavigation != null)
            {
                ingreso.IdParqueoNavigation.PrecioPorHora = precio;
                ingreso.ParqueoAsociado = ingreso.IdParqueoNavigation;
            }
        }
        return ingresos;
    }

    // --- NUEVOS MÉTODOS PUNTO 9 ---

    public void Insertar(PrqIngresoautomovile ingreso)
    {
        ingreso.FechaHoraEntrada = DateTime.SpecifyKind(ingreso.FechaHoraEntrada, DateTimeKind.Utc);
        if (ingreso.FechaHoraSalida.HasValue)
        {
            ingreso.FechaHoraSalida = DateTime.SpecifyKind(ingreso.FechaHoraSalida.Value, DateTimeKind.Utc);
        }

        _context.PrqIngresoautomoviles.Add(ingreso);
        _context.SaveChanges();
    }

    public void Actualizar(PrqIngresoautomovile ingreso)
    {
        ingreso.FechaHoraEntrada = DateTime.SpecifyKind(ingreso.FechaHoraEntrada, DateTimeKind.Utc);
        if (ingreso.FechaHoraSalida.HasValue)
        {
            ingreso.FechaHoraSalida = DateTime.SpecifyKind(ingreso.FechaHoraSalida.Value, DateTimeKind.Utc);
        }

        _context.ChangeTracker.Clear();
        _context.PrqIngresoautomoviles.Update(ingreso);
        _context.SaveChanges();
    }

    public void Borrar(int id)
    {
        var ingreso = _context.PrqIngresoautomoviles.Find(id);
        if (ingreso != null)
        {
            _context.PrqIngresoautomoviles.Remove(ingreso);
            _context.SaveChanges();
        }
    }
}