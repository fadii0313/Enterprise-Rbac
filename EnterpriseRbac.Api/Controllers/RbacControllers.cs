using EnterpriseRbac.Api.Security;
using EnterpriseRbac.Application.DTOs.Auth;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Rbac;
using EnterpriseRbac.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseRbac.Api.Controllers;

[ApiController]
[Route("api/v1/pages")]
public sealed class PagesController(IPageService pageService, IOfficeContext officeContext) : ControllerBase
{
    [HasPermission("dashboard", "view")]
    [HttpGet("authorized-tree")]
    public async Task<ActionResult<IReadOnlyList<PageTreeNodeDto>>> GetAuthorizedTree(CancellationToken ct)
    {
        var officeId = officeContext.IsSuperAdmin ? officeContext.CurrentOfficeId : officeContext.UserOfficeId;
        return Ok(await pageService.GetAuthorizedPageTreeAsync(officeContext.CurrentRoleId, officeId, ct));
    }

    [Authorize(Roles = "SuperAdmin")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PageDto>>> GetAllFlat(CancellationToken ct)
        => Ok(await pageService.GetAllFlatAsync(ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpGet("paged")]
    public async Task<ActionResult<PagedResult<PageDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default)
        => Ok(await pageService.GetPagedAsync(page, pageSize, search, isActive, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpPost]
    public async Task<ActionResult<PageDto>> Create([FromBody] CreatePageRequest request, CancellationToken ct)
        => Ok(await pageService.CreateAsync(request, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<PageDto>> Update(int id, [FromBody] UpdatePageRequest request, CancellationToken ct)
        => Ok(await pageService.UpdateAsync(id, request, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await pageService.DeleteAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/permissions")]
public sealed class PermissionsController(IPermissionService permissionService) : ControllerBase
{
    [Authorize(Roles = "SuperAdmin")]
    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<RoleDto>>> GetRoles(CancellationToken ct)
        => Ok(await permissionService.GetRolesAsync(ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpGet("matrix")]
    public async Task<ActionResult<IReadOnlyList<RolePagePermissionDto>>> GetMatrix(
        [FromQuery] int roleId,
        [FromQuery] int? officeId = null,
        CancellationToken ct = default)
        => Ok(await permissionService.GetMatrixAsync(roleId, officeId, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpPut("matrix")]
    public async Task<IActionResult> UpdateMatrix([FromBody] UpdateRolePermissionsRequest request, CancellationToken ct)
    {
        await permissionService.UpdateMatrixAsync(request, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/users")]
public sealed class UsersController(IUserService userService) : ControllerBase
{
    [HasPermission("admin.users", "view")]
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? creationType = null,
        CancellationToken ct = default)
        => Ok(await userService.GetPagedAsync(page, pageSize, search, ct, isActive, creationType));

    [HasPermission("admin.users", "view")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserDto>> GetById(int id, CancellationToken ct)
        => Ok(await userService.GetByIdAsync(id, ct));

    [HasPermission("admin.users", "create")]
    [HttpPost]
    public async Task<ActionResult<UserDto>> Create([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        var created = await userService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.UserId }, created);
    }

    [HasPermission("admin.users", "edit")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserDto>> Update(int id, [FromBody] UpdateUserRequest request, CancellationToken ct)
        => Ok(await userService.UpdateAsync(id, request, ct));

    [HasPermission("admin.users", "delete")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await userService.DeleteAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/audit-logs")]
public sealed class AuditLogsController(IAuditLogService auditLogService) : ControllerBase
{
    [HasPermission("admin.audit", "view")]
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30,
        [FromQuery] string? entityName = null,
        [FromQuery] string? action = null,
        [FromQuery] string? search = null,
        [FromQuery] int? userId = null,
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        CancellationToken ct = default)
        => Ok(await auditLogService.GetPagedAsync(page, pageSize, entityName, ct, action, search, userId, fromUtc, toUtc));

    [HasPermission("admin.audit", "view")]
    [HttpGet("facets")]
    public async Task<ActionResult<AuditLogFacetsDto>> GetFacets(CancellationToken ct = default)
        => Ok(await auditLogService.GetFacetsAsync(ct));

    [HasPermission("admin.audit", "view")]
    [HttpGet("export-excel")]
    public async Task<IActionResult> ExportExcel(
        [FromQuery] string? entityName = null,
        [FromQuery] string? action = null,
        [FromQuery] string? search = null,
        [FromQuery] int? userId = null,
        [FromQuery] DateTime? fromUtc = null,
        [FromQuery] DateTime? toUtc = null,
        CancellationToken ct = default)
    {
        var bytes = await auditLogService.ExportExcelAsync(entityName, action, search, userId, fromUtc, toUtc, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"PPRA_Audit_Logs_{DateTime.UtcNow:yyyyMMdd_HHmm}.xlsx");
    }
}

[ApiController]
[Route("api/v1/email-logs")]
public sealed class EmailLogsController(IEmailNotificationService emailNotificationService) : ControllerBase
{
    [HasPermission("admin.audit", "view")]
    [HttpGet]
    public async Task<ActionResult<PagedResult<EmailDeliveryLogDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
        => Ok(await emailNotificationService.GetLogsPagedAsync(page, pageSize, status, search, ct));
}
