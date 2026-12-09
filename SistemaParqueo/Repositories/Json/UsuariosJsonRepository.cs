using System.Text.Json;
using System.Text.Json.Serialization;
using SistemaParqueo.Models;
using SistemaParqueo.Repositories.Interfaces;

namespace SistemaParqueo.Repositories.Json;

public class UsuariosJsonRepository : IUsuariosRepository
{
    private const string RolPorDefecto = "Read-only";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        ReferenceHandler = ReferenceHandler.IgnoreCycles
    };

    private readonly string _rolesFilePath;
    private readonly string _usuariosFilePath;
    private readonly string _usuariosRolesFilePath;
    private readonly List<PrqRole> _roles;
    private readonly List<PrqUsuario> _usuarios;
    private readonly List<PrqUsuarioRole> _usuariosRoles;

    public UsuariosJsonRepository(IConfiguration configuration, IHostEnvironment environment)
    {
        _rolesFilePath = GetPath(configuration, environment, "Roles");
        _usuariosFilePath = GetPath(configuration, environment, "Usuarios");
        _usuariosRolesFilePath = GetPath(configuration, environment, "UsuariosRoles");

        _roles = LeerArchivo<PrqRole>(_rolesFilePath);
        _usuarios = LeerArchivo<PrqUsuario>(_usuariosFilePath);
        _usuariosRoles = LeerArchivo<PrqUsuarioRole>(_usuariosRolesFilePath);

        if (AgregarRolesBase())
        {
            Guardar(_rolesFilePath, _roles);
        }
        CrearArchivosSiNoExisten();
    }

    public PrqUsuario? BuscarPorCorreo(string correo)
    {
        var usuario = _usuarios.SingleOrDefault(entity => entity.Correo == correo);
        return usuario == null ? null : CargarRoles(usuario);
    }

    public PrqUsuario? BuscarPorIdExterno(string proveedorOAuth, string idExterno)
    {
        var usuario = _usuarios.SingleOrDefault(entity =>
            entity.ProveedorOAuth == proveedorOAuth && entity.IdExterno == idExterno);
        return usuario == null ? null : CargarRoles(usuario);
    }

    public PrqUsuario RegistrarUsuario(PrqUsuario usuario)
    {
        if (_usuarios.Any(existente =>
                existente.Correo == usuario.Correo ||
                (existente.ProveedorOAuth == usuario.ProveedorOAuth && existente.IdExterno == usuario.IdExterno)))
        {
            throw new InvalidOperationException("Ya existe un usuario con ese correo o identidad externa.");
        }

        var rolPorDefecto = _roles.SingleOrDefault(role => role.Nombre == RolPorDefecto)
            ?? throw new InvalidOperationException("No está configurado el rol Read-only.");

        usuario.Id = _usuarios.Count == 0 ? 1 : _usuarios.Max(entity => entity.Id) + 1;
        usuario.PrqUsuariosRoles = new List<PrqUsuarioRole>();
        _usuarios.Add(usuario);
        var relacion = new PrqUsuarioRole
        {
            Id = _usuariosRoles.Count == 0 ? 1 : _usuariosRoles.Max(entity => entity.Id) + 1,
            IdUsuario = usuario.Id,
            IdRole = rolPorDefecto.Id
        };
        _usuariosRoles.Add(relacion);
        Guardar(_usuariosFilePath, _usuarios.Select(UsuarioJson.From).ToList());
        Guardar(_usuariosRolesFilePath, _usuariosRoles.Select(UsuarioRoleJson.From).ToList());
        return CargarRoles(usuario);
    }

    public IEnumerable<PrqRole> ObtenerRoles(int idUsuario)
    {
        return _usuariosRoles
            .Where(relacion => relacion.IdUsuario == idUsuario)
            .Select(relacion => _roles.SingleOrDefault(role => role.Id == relacion.IdRole)
                ?? throw new InvalidOperationException($"No existe el rol con id {relacion.IdRole}."))
            .ToList();
    }

    public IEnumerable<PrqRole> ListarRoles()
    {
        return _roles.OrderBy(role => role.Id).ToList();
    }

    public IEnumerable<PrqUsuario> ListarUsuariosConRoles()
    {
        return _usuarios.Select(CargarRoles).ToList();
    }

    public void CambiarRol(int idUsuario, int idRole)
    {
        if (!_usuarios.Any(usuario => usuario.Id == idUsuario))
        {
            throw new KeyNotFoundException($"No existe el usuario con id {idUsuario}.");
        }
        if (!_roles.Any(role => role.Id == idRole))
        {
            throw new KeyNotFoundException($"No existe el rol con id {idRole}.");
        }

        _usuariosRoles.RemoveAll(relacion => relacion.IdUsuario == idUsuario);
        _usuariosRoles.Add(new PrqUsuarioRole
        {
            Id = _usuariosRoles.Count == 0 ? 1 : _usuariosRoles.Max(entity => entity.Id) + 1,
            IdUsuario = idUsuario,
            IdRole = idRole
        });
        Guardar(_usuariosRolesFilePath, _usuariosRoles.Select(UsuarioRoleJson.From).ToList());
    }

    private PrqUsuario CargarRoles(PrqUsuario usuario)
    {
        usuario.PrqUsuariosRoles = _usuariosRoles
            .Where(relacion => relacion.IdUsuario == usuario.Id)
            .Select(relacion => new PrqUsuarioRole
            {
                Id = relacion.Id,
                IdUsuario = relacion.IdUsuario,
                IdRole = relacion.IdRole,
                IdUsuarioNavigation = usuario,
                IdRoleNavigation = _roles.SingleOrDefault(role => role.Id == relacion.IdRole)
                    ?? throw new InvalidOperationException($"No existe el rol con id {relacion.IdRole}.")
            })
            .ToList();
        return usuario;
    }

    private bool AgregarRolesBase()
    {
        var rolesBase = new[]
        {
            ("Read-only", "Acceso de solo lectura."),
            ("Cajero", "Gestiona las operaciones de caja."),
            ("Administrador", "Administra el sistema.")
        };
        var huboCambios = false;
        foreach (var (nombre, descripcion) in rolesBase)
        {
            if (_roles.Any(role => role.Nombre == nombre))
            {
                continue;
            }

            _roles.Add(new PrqRole
            {
                Id = _roles.Count == 0 ? 1 : _roles.Max(role => role.Id) + 1,
                Nombre = nombre,
                Descripcion = descripcion
            });
            huboCambios = true;
        }

        return huboCambios;
    }

    private void CrearArchivosSiNoExisten()
    {
        if (!File.Exists(_usuariosFilePath))
        {
            Guardar(_usuariosFilePath, _usuarios.Select(UsuarioJson.From).ToList());
        }
        if (!File.Exists(_usuariosRolesFilePath))
        {
            Guardar(_usuariosRolesFilePath, _usuariosRoles.Select(UsuarioRoleJson.From).ToList());
        }
    }

    private static string GetPath(IConfiguration configuration, IHostEnvironment environment, string fileName)
    {
        var configuredPath = configuration[$"OrigenDatos:Archivos:{fileName}"]
            ?? throw new InvalidOperationException($"Falta configurar OrigenDatos:Archivos:{fileName}.");
        return Path.GetFullPath(configuredPath, environment.ContentRootPath);
    }

    private static List<T> LeerArchivo<T>(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return new List<T>();
        }

        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<List<T>>(json, JsonOptions) ?? new List<T>();
    }

    private static void Guardar<T>(string filePath, T value)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        File.WriteAllText(filePath, JsonSerializer.Serialize(value, JsonOptions));
    }

    private sealed record UsuarioJson(int Id, string Nombre, string Correo, string ProveedorOAuth, string IdExterno, bool Activo)
    {
        public static UsuarioJson From(PrqUsuario usuario) =>
            new(usuario.Id, usuario.Nombre, usuario.Correo, usuario.ProveedorOAuth, usuario.IdExterno, usuario.Activo);
    }

    private sealed record UsuarioRoleJson(int Id, int IdUsuario, int IdRole)
    {
        public static UsuarioRoleJson From(PrqUsuarioRole usuarioRole) =>
            new(usuarioRole.Id, usuarioRole.IdUsuario, usuarioRole.IdRole);
    }
}
