namespace SistemaDocumentos.Hosting;

public sealed class CorrelationHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (accessor.HttpContext is { } context) request.Headers.TryAddWithoutValidation("X-Correlation-ID", context.TraceIdentifier);
        return base.SendAsync(request, ct);
    }
}
