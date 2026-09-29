using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Security;

namespace SistemaDocumentos.Web.Controllers;

[Authorize(Policy = WebAuthorization.CanViewAudit)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuditoriaController(IConfiguration configuration) : Controller
{
    public IActionResult Index() { ViewData["ApiBaseUrl"] = configuration["Api:BaseUrl"] ?? "http://localhost:5139"; return View(); }
}
