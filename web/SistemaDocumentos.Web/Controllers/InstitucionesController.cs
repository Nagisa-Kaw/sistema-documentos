using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Security;

namespace SistemaDocumentos.Web.Controllers;

[Authorize(Policy = WebAuthorization.CanManageCatalogs)]
public sealed class InstitucionesController(IConfiguration configuration) : Controller
{
    public IActionResult Index()
    {
        ViewData["Title"] = "Instituciones"; ViewData["CatalogKind"] = "instituciones";
        ViewData["ApiBaseUrl"] = configuration["Api:BaseUrl"]?.TrimEnd('/') ?? "http://localhost:5139";
        return View("~/Views/Shared/CatalogoAdministrativo.cshtml");
    }
}

[Authorize(Policy = WebAuthorization.CanManageCatalogs)]
public sealed class TiposDocumentoController(IConfiguration configuration) : Controller
{
    public IActionResult Index()
    {
        ViewData["Title"] = "Tipos de documento"; ViewData["CatalogKind"] = "tipos-documento";
        ViewData["ApiBaseUrl"] = configuration["Api:BaseUrl"]?.TrimEnd('/') ?? "http://localhost:5139";
        return View("~/Views/Shared/CatalogoAdministrativo.cshtml");
    }
}
