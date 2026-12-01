namespace EnterpriseRbac.Domain.Entities;

public sealed class Department : AuditableEntity, IOfficeScoped
{
    public int DepartmentId { get; set; }
    public int OfficeId { get; set; }
    public string DepartmentCode { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public Office Office { get; set; } = null!;
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}

public sealed class Designation : AuditableEntity, IOfficeScoped
{
    public int DesignationId { get; set; }
    public int OfficeId { get; set; }
    public string DesignationCode { get; set; } = string.Empty;
    public string DesignationName { get; set; } = string.Empty;
    public int LevelRank { get; set; } = 1;
    public bool IsActive { get; set; } = true;

    public Office Office { get; set; } = null!;
    public ICollection<Employee> Employees { get; set; } = new List<Employee>();
}
