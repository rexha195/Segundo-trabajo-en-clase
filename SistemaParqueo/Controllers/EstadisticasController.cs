using Microsoft.AspNetCore.Mvc;

namespace SistemaParqueo.Controllers;

public class EstadisticasController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
