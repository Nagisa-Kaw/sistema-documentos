using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SistemaDocumentos.Web.Models;

namespace SistemaDocumentos.Web.Controllers;

[EnableRateLimiting("validacion-web")]
public sealed class ValidacionController(IHttpClientFactory clientFactory, ILogger<ValidacionController> logger) : Controller
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Index() => View(new ValidacionPublicaViewModel());

    [HttpPost("/Validacion")]
    [ValidateAntiForgeryToken]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Consultar([FromForm] string? codigo, CancellationToken cancellationToken)
    {
        var model = new ValidacionPublicaViewModel { CodigoIngresado = codigo };
        if (string.IsNullOrWhiteSpace(codigo)) return View("Index", model);

        var input = codigo.Trim();
        if (Uri.TryCreate(input, UriKind.Absolute, out var uri) && uri.Segments.Length > 0)
        {
            input = uri.Segments[^1].Trim('/');
        }

        model.ConsultaRealizada = true;
        if (input.Length > 128)
        {
            model.Resultado = new ResultadoValidacionPublica();
            return View("Index", model);
        }

        var porToken = input.Length == 64 && input.All(Uri.IsHexDigit);
        model.Resultado = await ConsultarAsync(input, porToken, model, cancellationToken);
        return View("Index", model);
    }

    [HttpGet("/Validacion/Documento/{token}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Documento(string token, CancellationToken cancellationToken)
    {
        var model = new ValidacionPublicaViewModel
        {
            DesdeQr = true,
            ConsultaRealizada = true
        };
        if (token.Length > 128)
        {
            model.Resultado = new ResultadoValidacionPublica();
            return View("Index", model);
        }

        model.Resultado = await ConsultarAsync(token, true, model, cancellationToken);
        return View("Index", model);
    }

    private async Task<ResultadoValidacionPublica?> ConsultarAsync(
        string input, bool porToken, ValidacionPublicaViewModel model, CancellationToken cancellationToken)
    {
        try
        {
            var client = clientFactory.CreateClient("ValidacionPublica");
            var route = porToken ? "documentos" : "codigos";
            using var response = await client.GetAsync(
                $"api/validacion/{route}/{Uri.EscapeDataString(input)}", cancellationToken);
            if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                model.ErrorServicio = true;
                return null;
            }
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<ResultadoValidacionPublica>(cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning("No fue posible completar una consulta de validación pública.");
            model.ErrorServicio = true;
            return null;
        }
    }
}
