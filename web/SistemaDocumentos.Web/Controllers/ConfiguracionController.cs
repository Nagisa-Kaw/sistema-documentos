using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers
{
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = SistemaDocumentos.Web.Security.WebAuthorization.AdminOnly)]
    public class ConfiguracionController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
