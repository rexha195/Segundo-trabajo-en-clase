namespace SistemaParqueo.Models;

public class PrqUsuarioRole
{
    public int Id { get; set; }
    public int IdUsuario { get; set; }
    public int IdRole { get; set; }

    public virtual PrqUsuario IdUsuarioNavigation { get; set; } = null!;
    public virtual PrqRole IdRoleNavigation { get; set; } = null!;
}
