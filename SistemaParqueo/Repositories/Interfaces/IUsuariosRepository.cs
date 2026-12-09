using SistemaParqueo.Models;

namespace SistemaParqueo.Repositories.Interfaces;

public interface IUsuariosRepository
{
    PrqUsuario? BuscarPorCorreo(string correo);
    PrqUsuario? BuscarPorIdExterno(string proveedorOAuth, string idExterno);
    PrqUsuario RegistrarUsuario(PrqUsuario usuario);
    IEnumerable<PrqRole> ListarRoles();
    IEnumerable<PrqRole> ObtenerRoles(int idUsuario);
    IEnumerable<PrqUsuario> ListarUsuariosConRoles();
    void CambiarRol(int idUsuario, int idRole);
}
