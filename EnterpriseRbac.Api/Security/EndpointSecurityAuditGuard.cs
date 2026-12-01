using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;

namespace EnterpriseRbac.Api.Security;

public static class EndpointSecurityAuditGuard
{
    private static readonly HashSet<string> AllowedAnonymousRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        "POST api/v1/auth/login",
        "POST api/v1/auth/refresh"
    };

    public static void VerifyAllEndpointsSecured(EndpointDataSource endpointDataSource)
    {
        var violations = new List<string>();

        foreach (var endpoint in endpointDataSource.Endpoints.OfType<RouteEndpoint>())
        {
            var cad = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>();
            if (cad is null) continue;

            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? new[] { "ANY" };
            var route = endpoint.RoutePattern.RawText ?? string.Empty;

            var allowAnonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            if (allowAnonymous)
            {
                foreach (var m in methods)
                {
                    var signature = $"{m} {route}".Trim();
                    if (!AllowedAnonymousRoutes.Contains(signature))
                    {
                        violations.Add($"Disallowed [AllowAnonymous] on endpoint '{signature}' ({cad.ControllerName}.{cad.ActionName}).");
                    }
                }
                continue;
            }

            var hasPermission = endpoint.Metadata.GetMetadata<HasPermissionAttribute>() is not null;
            var authorizeAttributes = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
            var isSuperAdminOnly = authorizeAttributes.Any(a =>
                string.Equals(a.Roles, "SuperAdmin", StringComparison.Ordinal));

            if (!hasPermission && !isSuperAdminOnly)
            {
                violations.Add($"Loose endpoint '{string.Join(",", methods)} {route}' ({cad.ControllerName}.{cad.ActionName}) lacks [HasPermission(...)] or [Authorize(Roles = \"SuperAdmin\")].");
            }
        }

        if (violations.Count > 0)
        {
            throw new InvalidOperationException(
                "Endpoint security audit failed! Violations:\n - " + string.Join("\n - ", violations));
        }
    }
}
