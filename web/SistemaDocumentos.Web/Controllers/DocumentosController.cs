using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers;

[Microsoft.AspNetCore.Authorization.Authorize(Policy = SistemaDocumentos.Web.Security.WebAuthorization.CanViewDocuments)]
public class DocumentosController(IOptions<ApiEndpointOptions> apiOptions) : Controller
{
    public IActionResult Buscar()
    {
        ViewData["ApiBaseUrl"] = apiOptions.Value.BaseUrl.TrimEnd('/');
        return View();
    }

    [Microsoft.AspNetCore.Authorization.Authorize(Policy = SistemaDocumentos.Web.Security.WebAuthorization.CanIssueDocuments)]
    public IActionResult Masiva()
    {
        ViewData["ApiBaseUrl"] = apiOptions.Value.BaseUrl.TrimEnd('/');
        return View();
    }

    public IActionResult Index()
    {
        ViewData["ApiBaseUrl"] = apiOptions.Value.BaseUrl.TrimEnd('/');
        return View();
    }
}
