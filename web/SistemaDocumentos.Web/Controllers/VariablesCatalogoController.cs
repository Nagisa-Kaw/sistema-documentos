using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Web.Security;

namespace SistemaDocumentos.Web.Controllers;

[Authorize(Policy = WebAuthorization.AdminOnly), Route("Plantillas/Variables")]
public sealed class VariablesCatalogoController(IHttpClientFactory clients) : Controller
{
    public sealed class VariablePage
    {
        [Required, StringLength(80), RegularExpression("^[A-Z][A-Z0-9_]{0,79}$")]
        public string Clave { get; set; } = "";
        [Required, RegularExpression("^(TEXTO|NUMERO|FECHA|BOOLEANO)$")]
        public string Tipo { get; set; } = "TEXTO";
        [StringLength(500)] public string? Descripcion { get; set; }
        public IReadOnlyList<VariableEntry> Variables { get; set; } = [];
    }
    public sealed record VariableEntry(long Id, string Clave, string Tipo, string? Descripcion);

    private HttpRequestMessage RequestFor(HttpMethod method)
    {
        var request = new HttpRequestMessage(method, "api/catalogos/variables");
        request.Headers.TryAddWithoutValidation("Cookie", Request.Headers.Cookie.ToString());
        if (method != HttpMethod.Get) request.Headers.Add("X-SistemaDocs-Request", "1");
        return request;
    }
    private async Task LoadAsync(VariablePage page, CancellationToken ct)
    {
        using var request = RequestFor(HttpMethod.Get);
        using var response = await clients.CreateClient("ApiAuth").SendAsync(request, ct);
        if (response.IsSuccessStatusCode)
            page.Variables = await response.Content.ReadFromJsonAsync<VariableEntry[]>(ct) ?? [];
        else ModelState.AddModelError("", "No fue posible consultar el catálogo. Verifica la sesión y la disponibilidad de la API.");
    }
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var page = new VariablePage();
        try { await LoadAsync(page, ct); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        { ModelState.AddModelError("", "El catálogo no está disponible por ahora."); }
        return View(page);
    }
    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(8192)]
    public async Task<IActionResult> Create([Bind("Clave,Tipo,Descripcion")] VariablePage page, CancellationToken ct)
    {
        try
        {
            if (ModelState.IsValid)
            {
                using var request = RequestFor(HttpMethod.Post);
                request.Content = JsonContent.Create(new { page.Clave, page.Tipo, page.Descripcion });
                using var response = await clients.CreateClient("ApiAuth").SendAsync(request, ct);
                if (response.StatusCode == HttpStatusCode.Unauthorized) return Challenge();
                if (response.StatusCode == HttpStatusCode.Forbidden) return Forbid();
                if (response.StatusCode == HttpStatusCode.Created)
                {
                    TempData["VariableCreada"] = page.Clave;
                    return RedirectToAction(nameof(Index));
                }
                var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(ct);
                ModelState.AddModelError("", problem?.Detail ?? "No fue posible registrar la variable.");
            }
            await LoadAsync(page, ct);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        { ModelState.AddModelError("", "El servicio no confirmó el alta. Consulta el catálogo antes de reintentar."); }
        return View("Index", page);
    }
}
