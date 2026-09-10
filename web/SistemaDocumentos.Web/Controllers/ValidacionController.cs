using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers
{
    public class ValidacionController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }

        [HttpGet("/Validacion/Documento/{token}")]
        public IActionResult Documento(string token)
        {
            ViewData["CodigoInicial"] = token;
            ViewData["ValidacionPendiente"] = "La consulta pública se conectará a la API en la siguiente fase.";
            return View("Index");
        }
    }
}
