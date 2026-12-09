namespace SistemaParqueo.Models.ViewModels;

public class RegistrarSalidaViewModel
{
    public PrqIngresoautomovile Ingreso { get; set; } = new();
    public DateTime FechaHoraSalidaUtc { get; set; }
    public decimal PrecioPorHora { get; set; }
    public decimal TotalEstimado { get; set; }
}
