using System.Security.Claims;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Enums;

namespace EnterpriseRbac.Api.Security;

public sealed class HttpOfficeContext(IHttpContextAccessor httpContextAccessor) : IOfficeContext
{
    private ClaimsPrincipal? User => httpContextAccessor.HttpContext?.User;

    public int CurrentUserId =>
        int.TryParse(User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? User?.FindFirstValue("sub"), out var id) ? id : 0;

    public string CurrentUserEmail =>
        User?.FindFirstValue(ClaimTypes.Email) ?? User?.FindFirstValue("email") ?? string.Empty;

    public int CurrentRoleId =>
        int.TryParse(User?.FindFirstValue("role_id"), out var r) ? r : 0;

    public int UserOfficeId =>
        int.TryParse(User?.FindFirstValue("office_id"), out var o) ? o : 0;

    public bool IsSuperAdmin => CurrentRoleId == (int)RoleType.SuperAdmin;
    public bool IsAdmin => CurrentRoleId == (int)RoleType.Admin;
    public bool IsEmployee => CurrentRoleId == (int)RoleType.Employee;

    public int? CurrentOfficeId
    {
        get
        {
            if (CurrentUserId == 0) return null;

            if (IsSuperAdmin)
            {
                var header = httpContextAccessor.HttpContext?.Request.Headers["X-Office-Id"].FirstOrDefault();
                if (int.TryParse(header, out var requestedOfficeId))
                {
                    return requestedOfficeId <= 0 ? null : requestedOfficeId;
                }
                return null; // Default for SuperAdmin: All Offices
            }

            // Non-SuperAdmins are strictly locked to their JWT office_id
            return UserOfficeId;
        }
    }

    public string? ClientIp =>
        httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
