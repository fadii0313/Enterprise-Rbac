namespace EnterpriseRbac.Application.DTOs.Rbac;

public sealed record PageDto(
    int PageId,
    int? ParentPageId,
    string PageKey,
    string PageTitle,
    string? RoutePath,
    string? IconName,
    int DisplayOrder,
    bool IsActive,
    bool IsMenuVisible
);

public sealed record CreatePageRequest(
    int? ParentPageId,
    string PageKey,
    string PageTitle,
    string? RoutePath,
    string? IconName,
    int DisplayOrder,
    bool IsMenuVisible
);

public sealed record UpdatePageRequest(
    int? ParentPageId,
    string PageTitle,
    string? RoutePath,
    string? IconName,
    int DisplayOrder,
    bool IsActive,
    bool IsMenuVisible
);

public sealed record RoleDto(
    int RoleId,
    string RoleName,
    string Description
);

public sealed record RolePagePermissionDto(
    int PageId,
    int? ParentPageId,
    string PageKey,
    string PageTitle,
    int TreeLevel,
    bool CanView,
    bool CanCreate,
    bool CanEdit,
    bool CanDelete,
    bool CanExport
);

public sealed record PermissionMatrixItemRequest(
    int PageId,
    bool CanView,
    bool CanCreate,
    bool CanEdit,
    bool CanDelete,
    bool CanExport
);

public sealed record UpdateRolePermissionsRequest(
    int? OfficeId,
    int RoleId,
    List<PermissionMatrixItemRequest> Permissions
);

public sealed record UserDto(
    int UserId,
    int OfficeId,
    string OfficeName,
    int RoleId,
    string RoleName,
    string Email,
    string FullName,
    bool IsActive,
    DateTime? LastLoginAt,
    DateTime CreatedAt,
    int? LinkedEmployeeId = null,
    string? LinkedEmployeeCode = null,
    string? LinkedEmployeeName = null,
    string CreationType = "Super Admin Created",
    string? CreatedByName = null,
    int? UpdatedBy = null,
    string? UpdatedByName = null,
    DateTime? UpdatedAt = null
);

public sealed record CreateUserRequest(
    int? OfficeId,
    int RoleId,
    string Email,
    string FullName,
    string Password,
    int? EmployeeId = null
);

public sealed record UpdateUserRequest(
    int OfficeId,
    int RoleId,
    string FullName,
    bool IsActive,
    string? NewPassword,
    int? EmployeeId = null
);

public sealed record AuditLogDto(
    long AuditLogId,
    int? OfficeId,
    int? UserId,
    string? UserEmail,
    string? UserFullName,
    string Action,
    string EntityName,
    string? EntityId,
    string? OldValues,
    string? NewValues,
    string? IpAddress,
    DateTime TimestampUtc
);
