using System.Data;
using ClosedXML.Excel;
using Dapper;
using EnterpriseRbac.Application.DTOs.Auth;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Rbac;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Domain.Enums;
using EnterpriseRbac.Domain.Exceptions;
using EnterpriseRbac.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EnterpriseRbac.Infrastructure.Services;

public sealed class PageService(AppDbContext db, IConfiguration configuration, IOfficeContext officeContext) : IPageService
{
    public async Task<IReadOnlyList<PageTreeNodeDto>> GetAuthorizedPageTreeAsync(int roleId, int? officeId, CancellationToken ct)
    {
        var connStr = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DefaultConnection is missing.");

        List<FlatPageRow> flatRows;
        await using (var conn = new SqlConnection(connStr))
        {
            var rows = await conn.QueryAsync<FlatPageRow>(
                new CommandDefinition(
                    "dbo.usp_GetAuthorizedPageTree",
                    new { RoleId = roleId, OfficeId = officeId },
                    commandType: CommandType.StoredProcedure,
                    cancellationToken: ct));
            flatRows = rows.ToList();
        }

        return BuildTree(flatRows);
    }

    public async Task<IReadOnlyList<PageDto>> GetAllFlatAsync(CancellationToken ct)
    {
        return await db.Pages
            .AsNoTracking()
            .OrderBy(p => p.ParentPageId)
            .ThenBy(p => p.DisplayOrder)
            .Select(p => new PageDto(p.PageId, p.ParentPageId, p.PageKey, p.PageTitle, p.RoutePath, p.IconName, p.DisplayOrder, p.IsActive, p.IsMenuVisible))
            .ToListAsync(ct);
    }

    public async Task<PagedResult<PageDto>> GetPagedAsync(int page, int pageSize, string? search, bool? isActive, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Pages.AsNoTracking().AsQueryable();
        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(p =>
                p.PageKey.ToLower().Contains(term) ||
                p.PageTitle.ToLower().Contains(term) ||
                (p.RoutePath != null && p.RoutePath.ToLower().Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(p => p.ParentPageId)
            .ThenBy(p => p.DisplayOrder)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new PageDto(p.PageId, p.ParentPageId, p.PageKey, p.PageTitle, p.RoutePath, p.IconName, p.DisplayOrder, p.IsActive, p.IsMenuVisible))
            .ToListAsync(ct);

        return new PagedResult<PageDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<PageDto> CreateAsync(CreatePageRequest request, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can manage pages.");

        var key = request.PageKey.Trim().ToLowerInvariant();
        if (await db.Pages.IgnoreQueryFilters().AnyAsync(p => !p.IsDeleted && p.PageKey == key, ct))
            throw new ConflictException($"Page key '{key}' already exists.");

        if (request.ParentPageId.HasValue && !await db.Pages.AnyAsync(p => p.PageId == request.ParentPageId.Value, ct))
            throw new NotFoundException($"Parent page {request.ParentPageId} not found.");

        var entity = new Page
        {
            ParentPageId = request.ParentPageId,
            PageKey = key,
            PageTitle = request.PageTitle.Trim(),
            RoutePath = string.IsNullOrWhiteSpace(request.RoutePath) ? null : request.RoutePath.Trim(),
            IconName = string.IsNullOrWhiteSpace(request.IconName) ? "FileText" : request.IconName.Trim(),
            DisplayOrder = request.DisplayOrder,
            IsActive = true,
            IsMenuVisible = request.IsMenuVisible
        };

        db.Pages.Add(entity);
        await db.SaveChangesAsync(ct);

        // Grant SuperAdmin full access to new page
        db.RolePagePermissions.Add(new RolePagePermission
        {
            OfficeId = null,
            RoleId = (int)RoleType.SuperAdmin,
            PageId = entity.PageId,
            CanView = true,
            CanCreate = true,
            CanEdit = true,
            CanDelete = true,
            CanExport = true
        });
        await db.SaveChangesAsync(ct);

        return new PageDto(entity.PageId, entity.ParentPageId, entity.PageKey, entity.PageTitle, entity.RoutePath, entity.IconName, entity.DisplayOrder, entity.IsActive, entity.IsMenuVisible);
    }

    public async Task<PageDto> UpdateAsync(int pageId, UpdatePageRequest request, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can manage pages.");

        var entity = await db.Pages.FirstOrDefaultAsync(p => p.PageId == pageId, ct)
            ?? throw new NotFoundException($"Page {pageId} not found.");

        if (request.ParentPageId == pageId)
            throw new DomainValidationException("A page cannot be its own parent.");

        entity.ParentPageId = request.ParentPageId;
        entity.PageTitle = request.PageTitle.Trim();
        entity.RoutePath = string.IsNullOrWhiteSpace(request.RoutePath) ? null : request.RoutePath.Trim();
        entity.IconName = string.IsNullOrWhiteSpace(request.IconName) ? entity.IconName : request.IconName.Trim();
        entity.DisplayOrder = request.DisplayOrder;
        entity.IsActive = request.IsActive;
        entity.IsMenuVisible = request.IsMenuVisible;

        await db.SaveChangesAsync(ct);

        return new PageDto(entity.PageId, entity.ParentPageId, entity.PageKey, entity.PageTitle, entity.RoutePath, entity.IconName, entity.DisplayOrder, entity.IsActive, entity.IsMenuVisible);
    }

    public async Task DeleteAsync(int pageId, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can manage pages.");

        var entity = await db.Pages.FirstOrDefaultAsync(p => p.PageId == pageId, ct)
            ?? throw new NotFoundException($"Page {pageId} not found.");

        if (await db.Pages.AnyAsync(p => p.ParentPageId == pageId, ct))
            throw new ConflictException("Cannot delete a page that has child pages.");

        entity.IsDeleted = true;
        await db.SaveChangesAsync(ct);
    }

    private static List<PageTreeNodeDto> BuildTree(List<FlatPageRow> flatRows)
    {
        var map = flatRows.ToDictionary(
            r => r.PageId,
            r => new PageTreeNodeDto
            {
                PageId = r.PageId,
                ParentPageId = r.ParentPageId,
                PageKey = r.PageKey,
                PageTitle = r.PageTitle,
                RoutePath = r.RoutePath,
                IconName = r.IconName,
                DisplayOrder = r.DisplayOrder,
                IsMenuVisible = r.IsMenuVisible,
                CanView = r.CanView,
                CanCreate = r.CanCreate,
                CanEdit = r.CanEdit,
                CanDelete = r.CanDelete,
                CanExport = r.CanExport,
                TreeLevel = r.TreeLevel
            });

        var roots = new List<PageTreeNodeDto>();
        foreach (var row in flatRows)
        {
            var node = map[row.PageId];
            if (row.ParentPageId.HasValue && map.TryGetValue(row.ParentPageId.Value, out var parent))
                parent.Children.Add(node);
            else
                roots.Add(node);
        }
        return roots;
    }

    private sealed class FlatPageRow
    {
        public int PageId { get; set; }
        public int? ParentPageId { get; set; }
        public string PageKey { get; set; } = string.Empty;
        public string PageTitle { get; set; } = string.Empty;
        public string? RoutePath { get; set; }
        public string? IconName { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsMenuVisible { get; set; }
        public bool CanView { get; set; }
        public bool CanCreate { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
        public bool CanExport { get; set; }
        public int TreeLevel { get; set; }
    }
}

public sealed class PermissionService(AppDbContext db, IOfficeContext officeContext) : IPermissionService
{
    public async Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct)
    {
        return await db.Roles
            .AsNoTracking()
            .OrderBy(r => r.RoleId)
            .Select(r => new RoleDto(r.RoleId, r.RoleName, r.Description))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<RolePagePermissionDto>> GetMatrixAsync(int roleId, int? officeId, CancellationToken ct)
    {
        if (roleId is < 1 or > 3)
            throw new DomainValidationException("Invalid RoleId. Strictly 3 roles exist (1=SuperAdmin, 2=Admin, 3=Employee).");

        var effectiveOfficeId = roleId == (int)RoleType.SuperAdmin ? (int?)null : (officeId ?? officeContext.CurrentOfficeId ?? officeContext.UserOfficeId);

        var pages = await db.Pages.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.ParentPageId).ThenBy(p => p.DisplayOrder).ToListAsync(ct);
        var perms = await db.RolePagePermissions
            .AsNoTracking()
            .Where(r => r.RoleId == roleId && (r.OfficeId == effectiveOfficeId || r.OfficeId == null))
            .ToListAsync(ct);

        var ordered = new List<RolePagePermissionDto>();
        void Traverse(int? parentId, int level)
        {
            foreach (var p in pages.Where(x => x.ParentPageId == parentId).OrderBy(x => x.DisplayOrder))
            {
                var perm = perms.FirstOrDefault(x => x.PageId == p.PageId && x.OfficeId == effectiveOfficeId)
                        ?? perms.FirstOrDefault(x => x.PageId == p.PageId && x.OfficeId == null);

                bool isSa = roleId == (int)RoleType.SuperAdmin;
                ordered.Add(new RolePagePermissionDto(
                    p.PageId, p.ParentPageId, p.PageKey, p.PageTitle, level,
                    isSa || (perm?.CanView ?? false),
                    isSa || (perm?.CanCreate ?? false),
                    isSa || (perm?.CanEdit ?? false),
                    isSa || (perm?.CanDelete ?? false),
                    isSa || (perm?.CanExport ?? false)
                ));
                Traverse(p.PageId, level + 1);
            }
        }

        Traverse(null, 0);
        return ordered;
    }

    public async Task UpdateMatrixAsync(UpdateRolePermissionsRequest request, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can modify role permissions.");

        if (request.RoleId == (int)RoleType.SuperAdmin)
            throw new DomainValidationException("SuperAdmin permissions cannot be restricted or modified.");

        var targetOfficeId = request.OfficeId ?? officeContext.CurrentOfficeId ?? officeContext.UserOfficeId;
        var existing = await db.RolePagePermissions
            .Where(r => r.RoleId == request.RoleId && r.OfficeId == targetOfficeId)
            .ToListAsync(ct);

        foreach (var item in request.Permissions)
        {
            var row = existing.FirstOrDefault(x => x.PageId == item.PageId);
            if (row is null)
            {
                db.RolePagePermissions.Add(new RolePagePermission
                {
                    OfficeId = targetOfficeId,
                    RoleId = request.RoleId,
                    PageId = item.PageId,
                    CanView = item.CanView,
                    CanCreate = item.CanCreate,
                    CanEdit = item.CanEdit,
                    CanDelete = item.CanDelete,
                    CanExport = item.CanExport,
                    CreatedBy = officeContext.CurrentUserId
                });
            }
            else
            {
                row.CanView = item.CanView;
                row.CanCreate = item.CanCreate;
                row.CanEdit = item.CanEdit;
                row.CanDelete = item.CanDelete;
                row.CanExport = item.CanExport;
                row.UpdatedAt = DateTime.UtcNow;
                row.UpdatedBy = officeContext.CurrentUserId;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> HasPermissionAsync(int roleId, int? officeId, string pageKey, string action, CancellationToken ct)
    {
        if (roleId == (int)RoleType.SuperAdmin)
            return true;

        var page = await db.Pages.AsNoTracking().FirstOrDefaultAsync(p => p.PageKey == pageKey && p.IsActive, ct);
        if (page is null) return false;

        var perm = await db.RolePagePermissions
            .AsNoTracking()
            .Where(r => r.RoleId == roleId && r.PageId == page.PageId && (r.OfficeId == officeId || r.OfficeId == null))
            .OrderByDescending(r => r.OfficeId.HasValue)
            .FirstOrDefaultAsync(ct);

        if (perm is null) return false;

        return action.ToLowerInvariant() switch
        {
            "view" => perm.CanView,
            "create" => perm.CanCreate,
            "edit" => perm.CanEdit,
            "delete" => perm.CanDelete,
            "export" => perm.CanExport,
            _ => false
        };
    }
}

public sealed class UserService(AppDbContext db, IOfficeContext officeContext) : IUserService
{
    public async Task<PagedResult<UserDto>> GetPagedAsync(int page, int pageSize, string? search, CancellationToken ct, bool? isActive = null, string? creationType = null)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Users
            .AsNoTracking()
            .Include(u => u.Office)
            .Include(u => u.Role)
            .AsQueryable();

        if (isActive.HasValue)
            query = query.Where(u => u.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(creationType))
        {
            var ctFilter = creationType.Trim();
            query = query.Where(u => u.CreationType == ctFilter);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(u => u.FullName.ToLower().Contains(term) || u.Email.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var userRows = await query
            .OrderBy(u => u.RoleId)
            .ThenBy(u => u.FullName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var userIds = userRows.Select(u => u.UserId).ToList();
        var auditActorIds = userRows
            .SelectMany(u => new[] { u.CreatedBy, u.UpdatedBy })
            .Where(x => x.HasValue)
            .Select(x => x!.Value)
            .Distinct()
            .ToList();

        var actorNames = auditActorIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => auditActorIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => $"{u.FullName} ({u.Email})", ct);

        var linkedEmps = userIds.Count == 0
            ? new Dictionary<int, (int EmployeeId, string EmployeeCode, string FullName)>()
            : (await db.Employees.IgnoreQueryFilters().AsNoTracking()
                .Where(e => !e.IsDeleted && e.UserId.HasValue && userIds.Contains(e.UserId.Value))
                .Select(e => new { UserId = e.UserId!.Value, e.EmployeeId, e.EmployeeCode, e.FullName })
                .ToListAsync(ct))
                .GroupBy(e => e.UserId)
                .ToDictionary(g => g.Key, g => (g.First().EmployeeId, g.First().EmployeeCode, g.First().FullName));

        var items = userRows.Select(u =>
        {
            var hasEmp = linkedEmps.TryGetValue(u.UserId, out var emp);
            var createdByName = u.CreatedBy.HasValue && actorNames.TryGetValue(u.CreatedBy.Value, out var cn) ? cn : null;
            var updatedByName = u.UpdatedBy.HasValue && actorNames.TryGetValue(u.UpdatedBy.Value, out var un) ? un : null;
            return new UserDto(
                u.UserId, u.OfficeId, u.Office.OfficeName, u.RoleId, u.Role.RoleName,
                u.Email, u.FullName, u.IsActive, u.LastLoginAt, u.CreatedAt,
                hasEmp ? emp.EmployeeId : null,
                hasEmp ? emp.EmployeeCode : null,
                hasEmp ? emp.FullName : null,
                u.CreationType,
                createdByName,
                u.UpdatedBy,
                updatedByName,
                u.UpdatedAt);
        }).ToList();

        return new PagedResult<UserDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<UserDto> GetByIdAsync(int id, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().Include(x => x.Office).Include(x => x.Role)
            .FirstOrDefaultAsync(x => x.UserId == id, ct)
            ?? throw new NotFoundException($"User {id} not found.");

        if (!officeContext.IsSuperAdmin && u.OfficeId != officeContext.UserOfficeId)
            throw new ForbiddenException("Cross-office access is prohibited.");

        var emp = await db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(e => !e.IsDeleted && e.UserId == u.UserId)
            .Select(e => new { e.EmployeeId, e.EmployeeCode, e.FullName })
            .FirstOrDefaultAsync(ct);

        var actorIds = new[] { u.CreatedBy, u.UpdatedBy }.Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
        var actorNames = actorIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(x => actorIds.Contains(x.UserId))
                .ToDictionaryAsync(x => x.UserId, x => $"{x.FullName} ({x.Email})", ct);

        return new UserDto(
            u.UserId, u.OfficeId, u.Office.OfficeName, u.RoleId, u.Role.RoleName,
            u.Email, u.FullName, u.IsActive, u.LastLoginAt, u.CreatedAt,
            emp?.EmployeeId, emp?.EmployeeCode, emp?.FullName,
            u.CreationType,
            u.CreatedBy.HasValue && actorNames.TryGetValue(u.CreatedBy.Value, out var cn) ? cn : null,
            u.UpdatedBy,
            u.UpdatedBy.HasValue && actorNames.TryGetValue(u.UpdatedBy.Value, out var un) ? un : null,
            u.UpdatedAt);
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin && request.RoleId == (int)RoleType.SuperAdmin)
            throw new ForbiddenException("Admins cannot create SuperAdmin accounts.");

        var targetOfficeId = officeContext.IsSuperAdmin
            ? (request.OfficeId ?? officeContext.CurrentOfficeId ?? officeContext.UserOfficeId)
            : officeContext.UserOfficeId;

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.IgnoreQueryFilters().AnyAsync(u => !u.IsDeleted && u.Email.ToLower() == email, ct))
            throw new ConflictException($"Email '{email}' is already registered.");

        var user = new User
        {
            OfficeId = targetOfficeId,
            RoleId = request.RoleId,
            Email = email,
            FullName = request.FullName.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            SecurityStamp = Guid.NewGuid(),
            IsActive = true,
            MustChangePassword = true,
            CreationType = officeContext.IsSuperAdmin ? "Super Admin Created" : "Admin Created"
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

        if (request.EmployeeId.HasValue && request.EmployeeId.Value > 0)
        {
            var emp = await db.Employees.IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => !e.IsDeleted && e.EmployeeId == request.EmployeeId.Value, ct)
                ?? throw new NotFoundException($"Employee {request.EmployeeId.Value} not found.");
            if (!officeContext.IsSuperAdmin && emp.OfficeId != officeContext.UserOfficeId)
                throw new ForbiddenException("Cross-office employee linking is prohibited.");
            emp.UserId = user.UserId;
            await db.SaveChangesAsync(ct);
        }

        return await GetByIdAsync(user.UserId, ct);
    }

    public async Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == id, ct)
            ?? throw new NotFoundException($"User {id} not found.");

        if (!officeContext.IsSuperAdmin)
        {
            if (user.OfficeId != officeContext.UserOfficeId)
                throw new ForbiddenException("Cross-office access is prohibited.");
            if (user.RoleId == (int)RoleType.SuperAdmin || request.RoleId == (int)RoleType.SuperAdmin)
                throw new ForbiddenException("Admins cannot modify or promote SuperAdmin accounts.");
        }

        if (user.RoleId == (int)RoleType.SuperAdmin && (request.RoleId != (int)RoleType.SuperAdmin || !request.IsActive))
            throw new DomainValidationException("SuperAdmin cannot be downgraded or deactivated.");

        bool securityChanged = user.RoleId != request.RoleId || user.IsActive != request.IsActive || !string.IsNullOrWhiteSpace(request.NewPassword);

        user.OfficeId = officeContext.IsSuperAdmin ? request.OfficeId : officeContext.UserOfficeId;
        user.RoleId = request.RoleId;
        user.FullName = request.FullName.Trim();
        user.IsActive = request.IsActive;

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            user.MustChangePassword = true;
        }

        if (securityChanged)
            user.SecurityStamp = Guid.NewGuid();

        await db.SaveChangesAsync(ct);

        if (request.EmployeeId.HasValue)
        {
            var prevLinked = await db.Employees.IgnoreQueryFilters()
                .Where(e => !e.IsDeleted && e.UserId == user.UserId)
                .ToListAsync(ct);
            foreach (var p in prevLinked) p.UserId = null;

            if (request.EmployeeId.Value > 0)
            {
                var emp = await db.Employees.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(e => !e.IsDeleted && e.EmployeeId == request.EmployeeId.Value, ct)
                    ?? throw new NotFoundException($"Employee {request.EmployeeId.Value} not found.");
                if (!officeContext.IsSuperAdmin && emp.OfficeId != officeContext.UserOfficeId)
                    throw new ForbiddenException("Cross-office employee linking is prohibited.");
                emp.UserId = user.UserId;
            }

            await db.SaveChangesAsync(ct);
        }

        return await GetByIdAsync(user.UserId, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.UserId == id, ct)
            ?? throw new NotFoundException($"User {id} not found.");

        if (user.RoleId == (int)RoleType.SuperAdmin)
            throw new ForbiddenException("SuperAdmin accounts cannot be deleted.");

        if (!officeContext.IsSuperAdmin && user.OfficeId != officeContext.UserOfficeId)
            throw new ForbiddenException("Cross-office access is prohibited.");

        user.IsDeleted = true;
        user.IsActive = false;
        user.SecurityStamp = Guid.NewGuid();
        await db.SaveChangesAsync(ct);
    }
}

public sealed class AuditLogService(AppDbContext db, IOfficeContext officeContext) : IAuditLogService
{
    private IQueryable<AuditLog> BuildFilteredQuery(
        string? entityName, string? action, string? search, int? userId, DateTime? fromUtc, DateTime? toUtc)
    {
        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!officeContext.IsSuperAdmin)
            query = query.Where(a => a.OfficeId == officeContext.UserOfficeId);
        else if (officeContext.CurrentOfficeId.HasValue)
            query = query.Where(a => a.OfficeId == officeContext.CurrentOfficeId.Value);

        if (!string.IsNullOrWhiteSpace(entityName))
            query = query.Where(a => a.EntityName == entityName.Trim());

        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(a => a.Action == action.Trim());

        if (userId.HasValue)
            query = query.Where(a => a.UserId == userId.Value);

        if (fromUtc.HasValue)
            query = query.Where(a => a.TimestampUtc >= fromUtc.Value);

        if (toUtc.HasValue)
            query = query.Where(a => a.TimestampUtc <= toUtc.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            var matchingUserIds = db.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => u.FullName.ToLower().Contains(term) || u.Email.ToLower().Contains(term))
                .Select(u => u.UserId);

            query = query.Where(a =>
                (a.UserEmail != null && a.UserEmail.ToLower().Contains(term)) ||
                (a.UserId.HasValue && matchingUserIds.Contains(a.UserId.Value)) ||
                a.Action.ToLower().Contains(term) ||
                a.EntityName.ToLower().Contains(term) ||
                (a.EntityId != null && a.EntityId.ToLower().Contains(term)) ||
                (a.NewValues != null && a.NewValues.ToLower().Contains(term)) ||
                (a.OldValues != null && a.OldValues.ToLower().Contains(term)) ||
                (a.IpAddress != null && a.IpAddress.ToLower().Contains(term)));
        }

        return query;
    }

    private async Task<List<AuditLogDto>> MapAuditDtosAsync(List<AuditLog> rows, CancellationToken ct)
    {
        var userIds = rows.Where(r => r.UserId.HasValue).Select(r => r.UserId!.Value).Distinct().ToList();
        var userNames = userIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => userIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        return rows.Select(a => new AuditLogDto(
            a.AuditLogId,
            a.OfficeId,
            a.UserId,
            a.UserEmail,
            a.UserId.HasValue && userNames.TryGetValue(a.UserId.Value, out var name) ? name : null,
            a.Action,
            a.EntityName,
            a.EntityId,
            a.OldValues,
            a.NewValues,
            a.IpAddress,
            a.TimestampUtc)).ToList();
    }

    public async Task<PagedResult<AuditLogDto>> GetPagedAsync(
        int page, int pageSize, string? entityName, CancellationToken ct,
        string? action = null, string? search = null, int? userId = null, DateTime? fromUtc = null, DateTime? toUtc = null)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 1000);

        var query = BuildFilteredQuery(entityName, action, search, userId, fromUtc, toUtc);
        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(a => a.TimestampUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = await MapAuditDtosAsync(rows, ct);
        return new PagedResult<AuditLogDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<AuditLogFacetsDto> GetFacetsAsync(CancellationToken ct)
    {
        var baseQuery = BuildFilteredQuery(null, null, null, null, null, null);
        var actions = await baseQuery.Select(a => a.Action).Distinct().OrderBy(x => x).ToListAsync(ct);
        var entities = await baseQuery.Select(a => a.EntityName).Distinct().OrderBy(x => x).ToListAsync(ct);
        var userIds = await baseQuery.Where(a => a.UserId.HasValue).Select(a => a.UserId!.Value).Distinct().ToListAsync(ct);

        var users = userIds.Count == 0
            ? new List<AuditUserFacetDto>()
            : await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => userIds.Contains(u.UserId))
                .OrderBy(u => u.FullName)
                .Select(u => new AuditUserFacetDto(u.UserId, u.FullName, u.Email))
                .ToListAsync(ct);

        return new AuditLogFacetsDto(actions, entities, users);
    }

    public async Task<byte[]> ExportExcelAsync(
        string? entityName, string? action, string? search, int? userId, DateTime? fromUtc, DateTime? toUtc, CancellationToken ct)
    {
        var query = BuildFilteredQuery(entityName, action, search, userId, fromUtc, toUtc);
        var rows = await query
            .OrderByDescending(a => a.TimestampUtc)
            .Take(5000)
            .ToListAsync(ct);

        var items = await MapAuditDtosAsync(rows, ct);

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Audit Logs");

        var logoPath = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Assets", "ppra-logo.png"),
            Path.Combine(Directory.GetCurrentDirectory(), "Assets", "ppra-logo.png"),
            Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "ppra-logo.png")
        }.FirstOrDefault(File.Exists);

        if (logoPath is not null)
        {
            var pic = ws.AddPicture(logoPath).MoveTo(ws.Cell("A1"), 4, 4);
            pic.WithSize(54, 54);
        }

        ws.Range("A1:I1").Merge();
        ws.Cell("A1").Value = "PUBLIC PROCUREMENT REGULATORY AUTHORITY (PPRA)";
        ws.Cell("A1").Style.Font.Bold = true;
        ws.Cell("A1").Style.Font.FontSize = 13;
        ws.Cell("A1").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        ws.Range("A2:I2").Merge();
        ws.Cell("A2").Value = $"Audit Logs Report — Generated {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC ({items.Count} record(s))";
        ws.Cell("A2").Style.Font.FontSize = 10;
        ws.Cell("A2").Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        var headers = new[] { "Timestamp (UTC)", "User Name", "User Email", "Action", "Entity", "Entity ID", "Old Values", "New Values", "IP Address" };
        for (var i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(4, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#ECFDF5");
            cell.Style.Font.FontColor = XLColor.FromHtml("#01411C");
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        for (var r = 0; r < items.Count; r++)
        {
            var rowIdx = 5 + r;
            var item = items[r];
            ws.Cell(rowIdx, 1).Value = item.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss");
            ws.Cell(rowIdx, 2).Value = item.UserFullName ?? "System";
            ws.Cell(rowIdx, 3).Value = item.UserEmail ?? "";
            ws.Cell(rowIdx, 4).Value = item.Action;
            ws.Cell(rowIdx, 5).Value = item.EntityName;
            ws.Cell(rowIdx, 6).Value = item.EntityId ?? "";
            ws.Cell(rowIdx, 7).Value = item.OldValues ?? "";
            ws.Cell(rowIdx, 8).Value = item.NewValues ?? "";
            ws.Cell(rowIdx, 9).Value = item.IpAddress ?? "";

            if (r % 2 == 1)
            {
                ws.Range(rowIdx, 1, rowIdx, 9).Style.Fill.BackgroundColor = XLColor.FromHtml("#F0FDF4");
            }
        }

        ws.Columns().AdjustToContents(12, 45);
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task WriteAsync(
        int? officeId, int? userId, string? userEmail, string action, string entityName,
        string? entityId, string? oldValues, string? newValues, string? ipAddress, CancellationToken ct)
    {
        db.AuditLogs.Add(new AuditLog
        {
            OfficeId = officeId,
            UserId = userId,
            UserEmail = userEmail,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValues = oldValues,
            NewValues = newValues,
            IpAddress = ipAddress,
            TimestampUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }
}
