using Microsoft.AspNetCore.Mvc;

namespace SistemaDocumentos.Web.Controllers
{
    [Microsoft.AspNetCore.Authorization.Authorize(Policy = SistemaDocumentos.Web.Security.WebAuthorization.AdminOnly)]
    public class ConfiguracionController(IHttpClientFactory factory) : Controller
    {
        public async Task<IActionResult> Index(CancellationToken ct)
        {
            Models.OperationalViewModel? model = null;
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, "api/configuracion/diagnostico");
                request.Headers.TryAddWithoutValidation("Cookie", Request.Headers.Cookie.ToString());
                using var response = await factory.CreateClient("ApiAuth").SendAsync(request, ct);
                if (response.IsSuccessStatusCode) model = await response.Content.ReadFromJsonAsync<Models.OperationalViewModel>(ct);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { }
            ViewData["DiagnosticAvailable"] = model is not null;
            return View("Index", model ?? new Models.OperationalViewModel());
        }
        public Task<IActionResult> Diagnostico(CancellationToken ct) => Index(ct);
    }
}
