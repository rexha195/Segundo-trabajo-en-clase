using System.ComponentModel.DataAnnotations;

namespace SistemaParqueo.Models.ViewModels;

public class RegistrarEntradaViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Seleccione un automóvil.")]
    public int IdAutomovil { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Seleccione un parqueo.")]
    public int IdParqueo { get; set; }

    public IReadOnlyList<PrqAutomovile> Automoviles { get; set; } = [];
    public IReadOnlyList<PrqParqueo> Parqueos { get; set; } = [];
}
