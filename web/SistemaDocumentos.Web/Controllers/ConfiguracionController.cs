using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers
{
    public class ConfiguracionController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
