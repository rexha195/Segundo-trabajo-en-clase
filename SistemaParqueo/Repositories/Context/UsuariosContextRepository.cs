using Microsoft.EntityFrameworkCore;
using SistemaParqueo.Models;
using SistemaParqueo.Repositories.Interfaces;

namespace SistemaParqueo.Repositories.Context;

public class UsuariosContextRepository : IUsuariosRepository
{
    private const string RolPorDefecto = "Read-only";
    private readonly ParqueoContext _context;

    public UsuariosContextRepository(ParqueoContext context)
    {
        _context = context;
    }

    public PrqUsuario? BuscarPorCorreo(string correo)
    {
        return _context.PrqUsuarios
            .Include(usuario => usuario.PrqUsuariosRoles)
            .ThenInclude(usuarioRole => usuarioRole.IdRoleNavigation)
            .SingleOrDefault(usuario => usuario.Correo == correo);
    }

    public PrqUsuario? BuscarPorIdExterno(string proveedorOAuth, string idExterno)
    {
        return _context.PrqUsuarios
            .Include(usuario => usuario.PrqUsuariosRoles)
            .ThenInclude(usuarioRole => usuarioRole.IdRoleNavigation)
            .SingleOrDefault(usuario =>
                usuario.ProveedorOAuth == proveedorOAuth && usuario.IdExterno == idExterno);
    }

    public PrqUsuario RegistrarUsuario(PrqUsuario usuario)
    {
        if (_context.PrqUsuarios.Any(existente =>
                existente.Correo == usuario.Correo ||
                (existente.ProveedorOAuth == usuario.ProveedorOAuth && existente.IdExterno == usuario.IdExterno)))
        {
            throw new InvalidOperationException("Ya existe un usuario con ese correo o identidad externa.");
        }

        var rolPorDefecto = _context.PrqRoles.SingleOrDefault(role => role.Nombre == RolPorDefecto)
            ?? throw new InvalidOperationException("No está configurado el rol Read-only.");

        usuario.PrqUsuariosRoles = new List<PrqUsuarioRole>
        {
            new() { IdRoleNavigation = rolPorDefecto }
        };
        _context.PrqUsuarios.Add(usuario);
        _context.SaveChanges();
        return usuario;
    }

    public IEnumerable<PrqRole> ObtenerRoles(int idUsuario)
    {
        return _context.PrqUsuariosRoles
            .Where(usuarioRole => usuarioRole.IdUsuario == idUsuario)
            .Select(usuarioRole => usuarioRole.IdRoleNavigation)
            .ToList();
    }

    public IEnumerable<PrqRole> ListarRoles()
    {
        return _context.PrqRoles.OrderBy(role => role.Id).ToList();
    }

    public IEnumerable<PrqUsuario> ListarUsuariosConRoles()
    {
        return _context.PrqUsuarios
            .Include(usuario => usuario.PrqUsuariosRoles)
            .ThenInclude(usuarioRole => usuarioRole.IdRoleNavigation)
            .ToList();
    }

    public void CambiarRol(int idUsuario, int idRole)
    {
        var usuario = _context.PrqUsuarios
            .Include(entity => entity.PrqUsuariosRoles)
            .SingleOrDefault(entity => entity.Id == idUsuario)
            ?? throw new KeyNotFoundException($"No existe el usuario con id {idUsuario}.");
        var roleExists = _context.PrqRoles.Any(role => role.Id == idRole);
        if (!roleExists)
        {
            throw new KeyNotFoundException($"No existe el rol con id {idRole}.");
        }

        _context.PrqUsuariosRoles.RemoveRange(usuario.PrqUsuariosRoles);
        usuario.PrqUsuariosRoles = new List<PrqUsuarioRole>
        {
            new() { IdUsuario = idUsuario, IdRole = idRole }
        };
        _context.SaveChanges();
    }
}
