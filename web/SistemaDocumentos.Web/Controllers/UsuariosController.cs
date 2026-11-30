using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers
{
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = SistemaDocumentos.Web.Security.WebAuthorization.CanManageUsers)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class UsuariosController(IOptions<ApiEndpointOptions> apiOptions) : Controller
    {
        public IActionResult Index()
        {
            ViewData["ApiBaseUrl"] = apiOptions.Value.BaseUrl;
            return View();
        }
    }
}
