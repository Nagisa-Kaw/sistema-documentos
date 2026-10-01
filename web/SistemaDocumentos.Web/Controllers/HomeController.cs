using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Models;
using System.Diagnostics;

namespace SistemaDocumentos.Web.Controllers
{
    [Microsoft.AspNetCore.Authorization.Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        public HomeController(ILogger<HomeController> logger, IOptions<ApiEndpointOptions> apiOptions)
        {
            _logger = logger;
            _apiBaseUrl = apiOptions.Value.BaseUrl;
        }

        private readonly string _apiBaseUrl;

        public IActionResult Index()
        {
            ViewData["ApiBaseUrl"] = _apiBaseUrl;
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        public IActionResult Error()
        {
            _logger.LogError("Error Web; correlación {CorrelationId}", HttpContext.TraceIdentifier);
            return View(new ErrorViewModel { RequestId = HttpContext.TraceIdentifier });
        }
    }
}
