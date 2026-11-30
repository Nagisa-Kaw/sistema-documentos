using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Security;

namespace SistemaDocumentos.Web.Controllers;

[Authorize(Policy = WebAuthorization.CanViewAudit)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuditoriaController(IOptions<ApiEndpointOptions> apiOptions) : Controller
{
    public IActionResult Index() { ViewData["ApiBaseUrl"] = apiOptions.Value.BaseUrl; return View(); }
}
