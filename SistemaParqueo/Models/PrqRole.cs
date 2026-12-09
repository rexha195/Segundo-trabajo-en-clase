namespace SistemaParqueo.Models;

public class PrqRole
{
    public int Id { get; set; }
    public string Nombre { get; set; } = null!;
    public string Descripcion { get; set; } = null!;

    public virtual ICollection<PrqUsuarioRole> PrqUsuariosRoles { get; set; } = new List<PrqUsuarioRole>();
}
