using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Data;

namespace SistemaDocumentos.Api.Security;

// Scoped, resolved from current database grants. Request bodies, JWT/cookie role
// claims and client-supplied institution IDs cannot initialize this boundary.
public sealed class InstitutionAccessScope
{
    public string? UserId { get; private set; }
    public long? InstitutionId { get; private set; }
    public bool Global { get; private set; }
    internal bool SystemTask { get; private set; }
    public bool Allowed => Global || InstitutionId.HasValue;
    internal void ForQueueMaintenance() => SystemTask = true;
    public async Task LoadAsync(ApplicationDbContext db, string userId, CancellationToken ct)
    {
        SystemTask = false; Global = false; InstitutionId = null; UserId = userId;
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId, ct);
        if (user is null || !user.Activo || user.DebeCambiarPassword) return;
        Global = user.AccesoGlobalInstitucional && await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id
            where ur.UserId == userId && role.Name == DocumentAuthorization.Administrador select ur).AnyAsync(ct);
        if (user.InstitucionId is { } id && await db.Instituciones.IgnoreQueryFilters().AnyAsync(x => x.Id == id && x.Activa, ct)) InstitutionId = id;
    }
}

public sealed class GlobalInstitutionAdministrator : IAuthorizationRequirement;
public sealed class GlobalInstitutionAdministratorHandler(InstitutionAccessScope access)
    : AuthorizationHandler<GlobalInstitutionAdministrator>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, GlobalInstitutionAdministrator requirement)
    {
        if (access.Global) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public sealed class InstitutionAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, InstitutionAccessScope access, ApplicationDbContext db)
    {
        if (context.User.Identity?.IsAuthenticated == true && context.User.FindFirstValue(ClaimTypes.NameIdentifier) is { } user)
            await access.LoadAsync(db, user, context.RequestAborted);
        var anonymous = context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null;
        var auth = context.Request.Path.StartsWithSegments("/api/auth") || context.Request.Path.StartsWithSegments("/api/mobile/auth");
        if (!anonymous && !auth && context.User.Identity?.IsAuthenticated == true && !access.Allowed)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { code = "institution_access_denied", detail = "La cuenta requiere una institución activa o autorización administrativa global explícita." });
            return;
        }
        await next(context);
    }
}
