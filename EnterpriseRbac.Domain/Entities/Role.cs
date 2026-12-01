namespace EnterpriseRbac.Domain.Entities;

public sealed class Role
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsSystemRole { get; set; } = true;

    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<RolePagePermission> RolePagePermissions { get; set; } = new List<RolePagePermission>();
}
