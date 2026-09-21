using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Security;

namespace SistemaDocumentos.Web.Controllers;

[Authorize(Policy = WebAuthorization.CanManageSigners)]
public sealed class FirmantesController(IConfiguration configuration) : Controller
{
    public IActionResult Index()
    {
        ViewData["ApiBaseUrl"] = configuration["Api:BaseUrl"]?.TrimEnd('/') ?? "http://localhost:5139";
        return View();
    }
}
