using System.Data;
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
    public async Task<PagedResult<UserDto>> GetPagedAsync(int page, int pageSize, string? search, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Users
            .AsNoTracking()
            .Include(u => u.Office)
            .Include(u => u.Role)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(u => u.FullName.ToLower().Contains(term) || u.Email.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(u => u.RoleId)
            .ThenBy(u => u.FullName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new UserDto(u.UserId, u.OfficeId, u.Office.OfficeName, u.RoleId, u.Role.RoleName, u.Email, u.FullName, u.IsActive, u.LastLoginAt, u.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<UserDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<UserDto> GetByIdAsync(int id, CancellationToken ct)
    {
        var u = await db.Users.AsNoTracking().Include(x => x.Office).Include(x => x.Role)
            .FirstOrDefaultAsync(x => x.UserId == id, ct)
            ?? throw new NotFoundException($"User {id} not found.");

        if (!officeContext.IsSuperAdmin && u.OfficeId != officeContext.UserOfficeId)
            throw new ForbiddenException("Cross-office access is prohibited.");

        return new UserDto(u.UserId, u.OfficeId, u.Office.OfficeName, u.RoleId, u.Role.RoleName, u.Email, u.FullName, u.IsActive, u.LastLoginAt, u.CreatedAt);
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
            IsActive = true
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(ct);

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
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);

        if (securityChanged)
            user.SecurityStamp = Guid.NewGuid();

        await db.SaveChangesAsync(ct);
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
    public async Task<PagedResult<AuditLogDto>> GetPagedAsync(int page, int pageSize, string? entityName, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.AuditLogs.AsNoTracking().AsQueryable();

        if (!officeContext.IsSuperAdmin)
            query = query.Where(a => a.OfficeId == officeContext.UserOfficeId);
        else if (officeContext.CurrentOfficeId.HasValue)
            query = query.Where(a => a.OfficeId == officeContext.CurrentOfficeId.Value);

        if (!string.IsNullOrWhiteSpace(entityName))
            query = query.Where(a => a.EntityName == entityName.Trim());

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.TimestampUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AuditLogDto(
                a.AuditLogId, a.OfficeId, a.UserId, a.UserEmail, a.Action,
                a.EntityName, a.EntityId, a.OldValues, a.NewValues, a.IpAddress, a.TimestampUtc))
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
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
