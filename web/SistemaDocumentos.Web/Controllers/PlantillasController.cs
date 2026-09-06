using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers;

public class PlantillasController : Controller
{
    public IActionResult Index()
    {
        return View();
    }
}
