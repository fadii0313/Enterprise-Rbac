using EnterpriseRbac.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace EnterpriseRbac.Api.Security;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class HasPermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "PERM:";

    public HasPermissionAttribute(string pageKey, string action)
    {
        PageKey = pageKey;
        Action = action;
        Policy = $"{PolicyPrefix}{pageKey}:{action}";
    }

    public string PageKey { get; }
    public string Action { get; }
}

public sealed record PermissionRequirement(string PageKey, string Action) : IAuthorizationRequirement;

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(HasPermissionAttribute.PolicyPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var payload = policyName[HasPermissionAttribute.PolicyPrefix.Length..];
            var parts = payload.Split(':', 2);
            if (parts.Length == 2)
            {
                var policy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(parts[0], parts[1]))
                    .Build();
                return Task.FromResult<AuthorizationPolicy?>(policy);
            }
        }

        return base.GetPolicyAsync(policyName);
    }
}

public sealed class PermissionAuthorizationHandler(
    IOfficeContext officeContext,
    IPermissionService permissionService)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (officeContext.CurrentUserId == 0 || officeContext.CurrentRoleId == 0)
            return;

        if (officeContext.IsSuperAdmin)
        {
            context.Succeed(requirement);
            return;
        }

        var allowed = await permissionService.HasPermissionAsync(
            officeContext.CurrentRoleId,
            officeContext.UserOfficeId,
            requirement.PageKey,
            requirement.Action,
            CancellationToken.None);

        if (allowed)
            context.Succeed(requirement);
    }
}
