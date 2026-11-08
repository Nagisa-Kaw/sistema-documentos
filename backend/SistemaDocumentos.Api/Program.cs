using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Hosting;
using SistemaDocumentos.Api.Operations;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Firmantes;
using SistemaDocumentos.Api.Services.Usuarios;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args.Where(x => x is not "--sd-migrate" and not "--sd-bootstrap-admin" and not "--sd-authorize-global-admin" and not "--confirm-global-access").ToArray());
ExternalHosting.Configure(builder, "SistemaDocumentos.Api");
SistemaDocumentos.Api.Services.Rendering.RenderingSetup.AddDocumentRendering(builder);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
// Las rutas de validaciÃ³n contienen tokens: no registrarlas en el log HTTP de Information.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.Routing.EndpointMiddleware", LogLevel.Warning);

// Add services to the container.

builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
{
    // No reflejar valores, nombres arbitrarios ni excepciones JSON del cliente.
    options.InvalidModelStateResponseFactory = context => new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(
        new Microsoft.AspNetCore.Mvc.ProblemDetails
        {
            Status = 400, Title = "Solicitud invÃ¡lida", Detail = "La solicitud no cumple el contrato del endpoint.",
            Extensions = { ["correlationId"] = context.HttpContext.TraceIdentifier }
        });
});

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx => ctx.ProblemDetails.Extensions["correlationId"] = ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<PlantillasExceptionHandler>();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var connectionString = OperationalSetup.ValidateConfiguration(builder);

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 0))));

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 12;
    })
    .AddRoles<IdentityRole>()
    .AddSignInManager()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddAuthentication(o =>
    {
        o.DefaultAuthenticateScheme = MobileAuthentication.Selector;
        o.DefaultChallengeScheme = MobileAuthentication.Selector;
        o.DefaultSignInScheme = IdentityConstants.ApplicationScheme;
    })
    .AddPolicyScheme(MobileAuthentication.Selector, null, o => o.ForwardDefaultSelector = context =>
        context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            ? MobileAuthentication.Scheme : IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.AddAuthentication().AddBearerToken(MobileAuthentication.Scheme, o =>
{
    o.BearerTokenExpiration = TimeSpan.FromMinutes(15);
    o.RefreshTokenExpiration = TimeSpan.FromHours(8);
});
builder.Services.Configure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, options =>
{
    options.Cookie.Name = ".SistemaDocumentos.Auth";
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Events.OnValidatePrincipal = async context =>
    {
        var signIn = context.HttpContext.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
        var user = await signIn.ValidateSecurityStampAsync(context.Principal);
        if (user?.Activo != true)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
        else context.HttpContext.Items["DebeCambiarPassword"] = user.DebeCambiarPassword;
    };
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.AddPolicy(DocumentAuthorization.CanManageUsers, policy => policy.RequireRole(DocumentAuthorization.Administrador).AddRequirements(new GlobalInstitutionAdministrator()));
    options.AddPolicy(DocumentAuthorization.CanViewAudit, policy => policy.RequireRole(DocumentAuthorization.Administrador).AddRequirements(new GlobalInstitutionAdministrator()));
    options.AddPolicy(DocumentAuthorization.CanManageDocumentStatus, policy => policy.RequireRole(DocumentAuthorization.Administrador));
    options.AddPolicy(DocumentAuthorization.CanManageCatalogs, policy => policy.RequireRole(DocumentAuthorization.Administrador).AddRequirements(new GlobalInstitutionAdministrator()));
    options.AddPolicy(DocumentAuthorization.CanManageSigners, policy => policy.RequireRole(DocumentAuthorization.Administrador));
    options.AddPolicy(DocumentAuthorization.CanSelectSigners, policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Disenador, DocumentAuthorization.Emisor));
    options.AddPolicy(DocumentAuthorization.AdminOnly,
        policy => policy.RequireRole(DocumentAuthorization.Administrador).AddRequirements(new GlobalInstitutionAdministrator()));
    options.AddPolicy(DocumentAuthorization.CanManageTemplates,
        policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Disenador));
    options.AddPolicy(DocumentAuthorization.CanViewTemplates,
        policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Disenador,
            DocumentAuthorization.Emisor, DocumentAuthorization.Consulta));
    options.AddPolicy(DocumentAuthorization.CanIssueDocuments,
        policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Emisor));
    options.AddPolicy(DocumentAuthorization.CanViewDocuments,
        policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Emisor,
            DocumentAuthorization.Consulta));
});
builder.Services.Configure<PlantillasOptions>(builder.Configuration.GetSection(PlantillasOptions.SectionName));
builder.Services.Configure<DocumentosOptions>(builder.Configuration.GetSection(DocumentosOptions.SectionName));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<InstitutionAccessScope>();
builder.Services.AddScoped<IAuthorizationHandler, GlobalInstitutionAdministratorHandler>();
builder.Services.AddScoped<CurrentUserAccessor>();
builder.Services.AddScoped<LoteExecutionActor>();
builder.Services.AddOptions<LotesOptions>().Bind(builder.Configuration.GetSection("Lotes")).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddHostedService<LotesWorker>();
builder.Services.AddScoped<AccountWriteLock>();
builder.Services.AddScoped<UsuariosService>();
builder.Services.AddScoped<AuditoriaService>();
builder.Services.AddScoped<PlantillasService>();
builder.Services.AddScoped<PlantillaEvolutionService>();
builder.Services.AddScoped<DocumentosService>();
builder.Services.AddScoped<DocumentoOperationStore>();
builder.Services.AddOptions<ConsultaDocumentalOptions>().Bind(builder.Configuration.GetSection("ConsultaDocumental"))
    .ValidateDataAnnotations().Validate(x => new[] { x.Nombre, x.Curso, x.Evento, x.TiposConstancia }.All(a => a.All(s => !string.IsNullOrWhiteSpace(s) && s.Length <= 80)), "Aliases/cÃ³digos documentales invÃ¡lidos").ValidateOnStart();
builder.Services.AddScoped<ConsultaDocumentalService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddOptions<SistemaDocumentos.Api.Services.Exportaciones.ExportOptions>().Bind(builder.Configuration.GetSection("Exportaciones")).ValidateDataAnnotations().ValidateOnStart();
builder.Services.AddSingleton<SistemaDocumentos.Api.Services.Exportaciones.ExportCapacity>();
builder.Services.AddSingleton<SistemaDocumentos.Api.Services.Exportaciones.ExportTemporaryStore>();
builder.Services.AddSingleton<SistemaDocumentos.Api.Services.Exportaciones.PdfImageRasterizer>();
builder.Services.AddScoped<SistemaDocumentos.Api.Services.Exportaciones.DocumentExportService>();
builder.Services.AddRateLimiter(o => o.AddPolicy("exportaciones", ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
    ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit=30,Window=TimeSpan.FromMinutes(1),QueueLimit=0 })));
builder.Services.AddScoped<DocumentoCicloVidaService>();
builder.Services.AddScoped<CatalogosService>();
builder.Services.AddScoped<InstitucionLogoStorage>();
builder.Services.AddScoped<LotesService>();
builder.Services.AddScoped<FirmantesService>();
builder.Services.AddScoped<FirmanteDesignResolver>();
builder.Services.AddSingleton<FirmaStorage>();
builder.Services.AddSingleton<ExcelImportStore>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<ExcelImportStore>());
builder.Services.AddScoped<ValidacionDocumentosService>();
builder.Services.AddScoped<FolioGenerator>();
builder.Services.AddSingleton<DisenoStorage>();
builder.Services.AddSingleton<DocumentoStorage>();
builder.Services.AddSingleton<DocumentoPreparationStore>();
builder.Services.AddSingleton<DocumentoDesignResolver>();



var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy("SistemaDocumentosWeb", policy =>
{
    if (allowedOrigins.Length > 0)
    {
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
    }
}));

builder.AddOperationalHosting(api: true);
var app = builder.Build();
if (await InstallationCommands.TryRunAsync(args, app.Services, app.Configuration)) return;
_ = app.Services.GetRequiredService<ResourceStorage>();
app.UseOperationalHosting(api: true);
app.UseExceptionHandler();
app.UseStatusCodePages(async ctx => await Results.Problem(statusCode: ctx.HttpContext.Response.StatusCode, extensions: new Dictionary<string, object?> { ["correlationId"] = ctx.HttpContext.TraceIdentifier }).ExecuteAsync(ctx.HttpContext));
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.MapOperationalHealth();
if (app.Environment.IsDevelopment())
{
    await DevelopmentIdentitySeeder.SeedAsync(app.Services, app.Configuration);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().RequireAuthorization(DocumentAuthorization.AdminOnly);
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseCors("SistemaDocumentosWeb");
app.UseRateLimiter();
app.UseAuthentication();
app.Use(MobileAuthentication.ValidateAsync);
app.Use(async (context, next) =>
{
    var allowed = context.Request.Path.Value?.ToLowerInvariant() is "/api/auth/me" or "/api/auth/cambiar-password" or "/api/auth/logout" or
        "/api/mobile/auth/me" or "/api/mobile/auth/cambiar-password" or "/api/mobile/auth/logout";
    if (context.User.Identity?.IsAuthenticated == true && context.Items["DebeCambiarPassword"] is true && !allowed &&
        context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() == null)
    {
        context.Response.StatusCode = 403;
        await context.Response.WriteAsJsonAsync(new { code = "password_change_required", detail = "Debes cambiar tu contraseÃ±a antes de continuar." }); return;
    }
    await next(context);
});
app.UseMiddleware<InstitutionAccessMiddleware>();
app.UseMiddleware<CicloVidaAuditMiddleware>();
app.UseAuthorization();
// El encabezado personalizado + CORS impide POST de formularios externos con la cookie de Identity.
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    var isAdministrativeWrite = !HttpMethods.IsGet(context.Request.Method) &&
        !HttpMethods.IsHead(context.Request.Method) &&
        !HttpMethods.IsOptions(context.Request.Method) &&
        (path.StartsWithSegments("/api/catalogos") || path.StartsWithSegments("/api/usuarios") || path.Equals("/api/auth/cambiar-password", StringComparison.OrdinalIgnoreCase) || path.StartsWithSegments("/api/instituciones") || path.StartsWithSegments("/api/tipos-documento") || path.StartsWithSegments("/api/firmantes") || path.StartsWithSegments("/api/plantillas") || path.StartsWithSegments("/api/documentos") ||
         path.Equals("/api/auth/logout", StringComparison.OrdinalIgnoreCase));
    if (isAdministrativeWrite && context.Request.Headers["X-SistemaDocs-Request"] != "1")
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    await next(context);
});

app.MapControllers();

app.Run();
