using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers
{
    public class DocumentosController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}