using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.HttpOverrides;
using SistemaParqueo.Models;
using SistemaParqueo.Repositories.Interfaces;
using SistemaParqueo.Repositories.Context;
using SistemaParqueo.Repositories.Json;
using SistemaParqueo.Hubs;
var builder = WebApplication.CreateBuilder(args);
// Usaremos los de Context (Base de datos) para este API
// using SistemaParqueo.Repositories.Json; 

// ... (código existente de builder)

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    options.ForwardLimit = 1;
});

builder.Services.AddControllersWithViews(); // Asegúrate de que esta línea esté
builder.Services.AddSignalR();
builder.Services.AddHttpClient("ParqueoApi", client =>
{
    var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
        ?? throw new InvalidOperationException("Falta configurar ApiBaseUrl.");
    client.BaseAddress = new Uri(apiBaseUrl);
});
// Registramos el contexto de BD
builder.Services.AddDbContext<ParqueoContext>(); 

// Inyección de dependencias para los repositorios
RegistrarRepositorio<IAutomovilesRepository, AutomovilesContextRepository, AutomovilesJsonRepository>(
    builder.Services, builder.Configuration, "Automoviles");
RegistrarRepositorio<IParqueosRepository, ParqueosContextRepository, ParqueosJsonRepository>(
    builder.Services, builder.Configuration, "Parqueos");
RegistrarRepositorio<IIngresosRepository, IngresosContextRepository, IngresosJsonRepository>(
    builder.Services, builder.Configuration, "Ingresos");
RegistrarRepositorio<IUsuariosRepository, UsuariosContextRepository, UsuariosJsonRepository>(
    builder.Services, builder.Configuration, "Usuarios");

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
var authenticationBuilder = builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Events.OnValidatePrincipal = async context =>
        {
            var repository = context.HttpContext.RequestServices.GetRequiredService<IUsuariosRepository>();
            var identity = context.Principal?.Identity as ClaimsIdentity;
            var provider = identity?.FindFirst("prq:oauth_provider")?.Value;
            var externalId = identity?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var user = provider == null || externalId == null
                ? null
                : repository.BuscarPorIdExterno(provider, externalId);

            if (user == null || !user.Activo)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return;
            }

            foreach (var roleClaim in identity!.FindAll(identity.RoleClaimType).ToList())
            {
                identity.RemoveClaim(roleClaim);
            }
            foreach (var role in repository.ObtenerRoles(user.Id))
            {
                identity.AddClaim(new Claim(identity.RoleClaimType, role.Nombre));
            }
            context.ShouldRenew = true;
        };
    });

if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    authenticationBuilder.AddGoogle(options =>
    {
        options.ClientId = googleClientId;
        options.ClientSecret = googleClientSecret;
        options.Events.OnCreatingTicket = async context =>
        {
            var identity = context.Principal?.Identity as ClaimsIdentity;
            var email = identity?.FindFirst(ClaimTypes.Email)?.Value;
            var name = identity?.FindFirst(ClaimTypes.Name)?.Value;
            var externalId = identity?.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(email) &&
                context.User.TryGetProperty("email", out var emailElement))
            {
                email = emailElement.GetString();
            }
            if (string.IsNullOrWhiteSpace(name) &&
                context.User.TryGetProperty("name", out var nameElement))
            {
                name = nameElement.GetString();
            }
            if (string.IsNullOrWhiteSpace(externalId) &&
                context.User.TryGetProperty("sub", out var subjectElement))
            {
                externalId = subjectElement.GetString();
            }

            if (!context.User.TryGetProperty("email_verified", out var verifiedElement) ||
                verifiedElement.ValueKind != JsonValueKind.True ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(name) ||
                string.IsNullOrWhiteSpace(externalId) ||
                identity == null)
            {
                context.Fail("Google no devolvió un correo verificado, nombre e identificador válidos.");
                return;
            }

            if (!identity.HasClaim(ClaimTypes.Email, email))
            {
                identity.AddClaim(new Claim(ClaimTypes.Email, email));
            }
            if (!identity.HasClaim(ClaimTypes.Name, name))
            {
                identity.AddClaim(new Claim(ClaimTypes.Name, name));
            }
            if (!identity.HasClaim(ClaimTypes.NameIdentifier, externalId))
            {
                identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, externalId));
            }

            var repository = context.HttpContext.RequestServices.GetRequiredService<IUsuariosRepository>();
            const string provider = "Google";
            var user = repository.BuscarPorIdExterno(provider, externalId);
            if (user == null)
            {
                var matchingEmail = repository.BuscarPorCorreo(email);
                if (matchingEmail != null)
                {
                    if (matchingEmail.ProveedorOAuth != provider || matchingEmail.IdExterno != externalId)
                    {
                        context.Fail("El correo ya está asociado a otra identidad externa.");
                        return;
                    }
                    user = matchingEmail;
                }
                else
                {
                    user = repository.RegistrarUsuario(new PrqUsuario
                    {
                        Nombre = name,
                        Correo = email,
                        ProveedorOAuth = provider,
                        IdExterno = externalId,
                        Activo = true
                    });
                }
            }

            if (!user.Activo)
            {
                context.Fail("La cuenta está desactivada.");
                return;
            }

            if (!identity.HasClaim(claim => claim.Type == "prq:oauth_provider"))
            {
                identity.AddClaim(new Claim("prq:oauth_provider", provider));
            }
            foreach (var role in repository.ObtenerRoles(user.Id))
            {
                if (!identity.HasClaim(identity.RoleClaimType, role.Nombre))
                {
                    identity.AddClaim(new Claim(identity.RoleClaimType, role.Nombre));
                }
            }
        };
    });
}
builder.Services.AddAuthorization();

// Add services to the container.
builder.Services.AddControllersWithViews()
.AddJsonOptions(options =>
    {
        // Esto le dice al serializador JSON que ignore las referencias circulares
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapHub<ParqueoHub>("/parqueoHub");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();

static void RegistrarRepositorio<TRepository, TDatabase, TJson>(
    IServiceCollection services,
    IConfiguration configuration,
    string repositoryName)
    where TRepository : class
    where TDatabase : class, TRepository
    where TJson : class, TRepository
{
    var source = configuration[$"OrigenDatos:{repositoryName}"];
    if (string.Equals(source, "Database", StringComparison.OrdinalIgnoreCase))
    {
        services.AddScoped<TRepository, TDatabase>();
        return;
    }

    if (string.Equals(source, "Json", StringComparison.OrdinalIgnoreCase))
    {
        services.AddScoped<TRepository, TJson>();
        return;
    }

    throw new InvalidOperationException(
        $"OrigenDatos:{repositoryName} debe ser 'Database' o 'Json'. Valor recibido: '{source ?? "(no configurado)"}'.");
}
