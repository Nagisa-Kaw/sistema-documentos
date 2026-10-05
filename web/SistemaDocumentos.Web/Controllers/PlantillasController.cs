using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers;

[Microsoft.AspNetCore.Authorization.Authorize(Policy = SistemaDocumentos.Web.Security.WebAuthorization.CanViewTemplates)]
public class PlantillasController(IOptions<ApiEndpointOptions> apiOptions) : Controller
{
    public IActionResult Index()
    {
        ViewData["ApiBaseUrl"] = apiOptions.Value.BaseUrl.TrimEnd('/');
        return View();
    }
    public IActionResult Oficios()
    {
        ViewData["ApiBaseUrl"] = apiOptions.Value.BaseUrl.TrimEnd('/');
        ViewData["OficioEditor"] = true;
        return View("Index");
    }
}
