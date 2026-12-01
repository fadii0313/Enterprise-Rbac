namespace EnterpriseRbac.Domain.Entities;

public sealed class Page : AuditableEntity
{
    public int PageId { get; set; }
    public int? ParentPageId { get; set; }
    public string PageKey { get; set; } = string.Empty;
    public string PageTitle { get; set; } = string.Empty;
    public string? RoutePath { get; set; }
    public string? IconName { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsMenuVisible { get; set; } = true;

    public Page? ParentPage { get; set; }
    public ICollection<Page> ChildPages { get; set; } = new List<Page>();
    public ICollection<RolePagePermission> RolePagePermissions { get; set; } = new List<RolePagePermission>();
}

public sealed class RolePagePermission
{
    public int PermissionId { get; set; }
    public int? OfficeId { get; set; }
    public int RoleId { get; set; }
    public int PageId { get; set; }
    public bool CanView { get; set; }
    public bool CanCreate { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanExport { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int? CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public int? UpdatedBy { get; set; }

    public Office? Office { get; set; }
    public Role Role { get; set; } = null!;
    public Page Page { get; set; } = null!;
}
