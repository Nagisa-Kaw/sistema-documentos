using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Security;

namespace SistemaDocumentos.Web.Controllers;

[Authorize(Policy = WebAuthorization.CanManageSigners)]
public sealed class FirmantesController(IOptions<ApiEndpointOptions> apiOptions) : Controller
{
    [Authorize(Policy = WebAuthorization.AdminOnly)]
    public IActionResult CambioMasivo()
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
