namespace EnterpriseRbac.Domain.Entities;

public sealed class User : AuditableEntity, IOfficeScoped
{
    public int UserId { get; set; }
    public int OfficeId { get; set; }
    public int RoleId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public Guid SecurityStamp { get; set; } = Guid.NewGuid();
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    public string CreationType { get; set; } = "Super Admin Created";
    public DateTime? LastLoginAt { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEndUtc { get; set; }

    public Office Office { get; set; } = null!;
    public Role Role { get; set; } = null!;
    public Employee? Employee { get; set; }
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
