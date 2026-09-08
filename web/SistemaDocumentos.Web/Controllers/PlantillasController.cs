using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers;

public class PlantillasController(IConfiguration configuration) : Controller
{
    public IActionResult Index()
    {
        ViewData["ApiBaseUrl"] = configuration["Api:BaseUrl"]?.TrimEnd('/') ?? "http://localhost:5139";
        return View();
    }
}
