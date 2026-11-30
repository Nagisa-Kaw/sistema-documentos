using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Security;

namespace SistemaDocumentos.Web.Controllers;

[Authorize(Policy = WebAuthorization.CanManageCatalogs)]
public sealed class InstitucionesController(IOptions<ApiEndpointOptions> apiOptions) : Controller
{
    public IActionResult Index()
    {
        ViewData["Title"] = "Instituciones"; ViewData["CatalogKind"] = "instituciones";
        ViewData["ApiBaseUrl"] = apiOptions.Value.BaseUrl.TrimEnd('/');
        return View("~/Views/Shared/CatalogoAdministrativo.cshtml");
    }
}

[Authorize(Policy = WebAuthorization.CanManageCatalogs)]
public sealed class TiposDocumentoController(IOptions<ApiEndpointOptions> apiOptions) : Controller
{
    public IActionResult Index()
    {
        ViewData["Title"] = "Tipos de documento"; ViewData["CatalogKind"] = "tipos-documento";
        ViewData["ApiBaseUrl"] = apiOptions.Value.BaseUrl.TrimEnd('/');
        return View("~/Views/Shared/CatalogoAdministrativo.cshtml");
    }
}
