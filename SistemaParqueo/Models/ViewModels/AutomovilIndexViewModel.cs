namespace SistemaParqueo.Models.ViewModels;

public class AutomovilIndexViewModel
{
    public int? AnioInferior { get; set; }
    public int? AnioSuperior { get; set; }
    public IEnumerable<PrqAutomovile> Automoviles { get; set; } = [];
}
