using SistemaParqueo.Models;
using SistemaParqueo.Repositories.Interfaces;
using SistemaParqueo.Repositories.Context;
using SistemaParqueo.Repositories.Json;
using SistemaParqueo.Hubs;
var builder = WebApplication.CreateBuilder(args);
// Usaremos los de Context (Base de datos) para este API
// using SistemaParqueo.Repositories.Json; 

// ... (código existente de builder)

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
// Add services to the container.
builder.Services.AddControllersWithViews()
.AddJsonOptions(options =>
    {
        // Esto le dice al serializador JSON que ignore las referencias circulares
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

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
