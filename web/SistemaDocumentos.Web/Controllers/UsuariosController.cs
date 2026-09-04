using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers
{
    public class UsuariosController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
