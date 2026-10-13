using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using SistemaDocumentos.Web.Security;
using SistemaDocumentos.Hosting;

var builder = WebApplication.CreateBuilder(args);
ExternalHosting.Configure(builder, "SistemaDocumentos.Web");
// El HttpClient interno usa tokens en URL; no registrarlos a nivel Information.
builder.Logging.AddFilter("System.Net.Http.HttpClient.ValidacionPublica", LogLevel.Warning);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<CorrelationHandler>();
builder.Services.AddScoped<AccountCookieEvents>();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.Cookie.Name = ".SistemaDocumentos.Auth";
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/Cuenta/Login";
        options.AccessDeniedPath = "/Cuenta/Denegado";
        options.EventsType = typeof(AccountCookieEvents);
    });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.AddPolicy(WebAuthorization.CanManageUsers, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.CanViewAudit, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.AdminOnly, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.CanManageSigners, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.CanManageCatalogs, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.CanManageTemplates, policy => policy.RequireRole("Administrador", "Diseñador"));
    options.AddPolicy(WebAuthorization.CanViewTemplates, policy => policy.RequireRole("Administrador", "Diseñador", "Emisor", "Consulta"));
    options.AddPolicy(WebAuthorization.CanIssueDocuments, policy => policy.RequireRole("Administrador", "Emisor"));
    options.AddPolicy(WebAuthorization.CanViewDocuments, policy => policy.RequireRole("Administrador", "Emisor", "Consulta"));
});
builder.Services.AddHttpClient("ApiAuth", (provider, client) =>
{
    var api = provider.GetRequiredService<IOptions<ApiEndpointOptions>>().Value;
    client.BaseAddress = new Uri(api.BaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(10);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false }).AddHttpMessageHandler<CorrelationHandler>();
builder.Services.AddHttpClient("ValidacionPublica", (provider, client) =>
{
    var api = provider.GetRequiredService<IOptions<ApiEndpointOptions>>().Value;
    client.BaseAddress = new Uri(api.BaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(10);
}).AddHttpMessageHandler<CorrelationHandler>();


HostingSetup.Require(HostingSetup.ValidOrigin(builder.Configuration["Api:BaseUrl"], !builder.Environment.IsDevelopment()), "Api:BaseUrl");
builder.Services.Configure<ApiEndpointOptions>(builder.Configuration.GetSection("Api"));
builder.AddOperationalHosting(api: false);
var app = builder.Build();
app.UseOperationalHosting(api: false);
app.UseExceptionHandler("/Home/Error");
app.MapGet("/health/live", () => Results.Json(new { status = "Healthy" })).AllowAnonymous().RequireRateLimiting("health");

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.Use(async (context, next) =>
{
    var isPublic = context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null;
    if (!isPublic && context.Items["AuthUnavailable"] is true)
    {
        // Solo presentación: conservar el bloqueo de acceso y HTTP 503 si la sesión no se puede comprobar.
        context.Response.Headers.CacheControl = "no-store";
        var result = new Microsoft.AspNetCore.Mvc.ViewResult
        {
            ViewName = "~/Views/Shared/ServicioNoDisponible.cshtml",
            StatusCode = StatusCodes.Status503ServiceUnavailable
        };
        await result.ExecuteResultAsync(new Microsoft.AspNetCore.Mvc.ActionContext(context,
            new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor()));
        return;
    }
    var accountAction = context.Request.Path.Value?.ToLowerInvariant() is "/cuenta/cambiarpassword" or "/cuenta/logout";
    if (context.User.Identity?.IsAuthenticated == true && context.Items["DebeCambiarPassword"] is true && !accountAction && !isPublic)
    { context.Response.Redirect("/Cuenta/CambiarPassword"); return; }
    await next(context);
});
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
