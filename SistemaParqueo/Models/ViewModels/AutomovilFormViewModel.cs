using System.ComponentModel.DataAnnotations;

namespace SistemaParqueo.Models.ViewModels;

public class AutomovilFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "El color es obligatorio.")]
    [Display(Name = "Color")]
    public string Color { get; set; } = string.Empty;

    [Required(ErrorMessage = "El año es obligatorio.")]
    [Display(Name = "Año")]
    public int Ano { get; set; }

    [Required(ErrorMessage = "El fabricante es obligatorio.")]
    [Display(Name = "Fabricante")]
    public string Fabricante { get; set; } = string.Empty;

    [Required(ErrorMessage = "El tipo es obligatorio.")]
    [Display(Name = "Tipo")]
    public string Tipo { get; set; } = string.Empty;
}
