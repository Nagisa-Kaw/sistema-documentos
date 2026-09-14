using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers;

[Microsoft.AspNetCore.Authorization.Authorize(Policy = SistemaDocumentos.Web.Security.WebAuthorization.CanViewDocuments)]
public class DocumentosController(IConfiguration configuration) : Controller
{
    public IActionResult Index()
    {
        ViewData["ApiBaseUrl"] = configuration["Api:BaseUrl"]?.TrimEnd('/') ?? "http://localhost:5139";
        return View();
    }
}
