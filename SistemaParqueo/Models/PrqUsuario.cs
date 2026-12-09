namespace SistemaParqueo.Models;

public class PrqUsuario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = null!;
    public string Correo { get; set; } = null!;
    public string ProveedorOAuth { get; set; } = null!;
    public string IdExterno { get; set; } = null!;
    public bool Activo { get; set; }

    public virtual ICollection<PrqUsuarioRole> PrqUsuariosRoles { get; set; } = new List<PrqUsuarioRole>();
}
