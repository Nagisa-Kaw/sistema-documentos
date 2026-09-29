using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers
{
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = SistemaDocumentos.Web.Security.WebAuthorization.CanManageUsers)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public class UsuariosController(IConfiguration configuration) : Controller
    {
        public IActionResult Index()
        {
            ViewData["ApiBaseUrl"] = configuration["Api:BaseUrl"] ?? "http://localhost:5139";
            return View();
        }
    }
}
