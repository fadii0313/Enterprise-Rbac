namespace EnterpriseRbac.Domain.Entities;

public sealed class Employee : AuditableEntity, IOfficeScoped
{
    public int EmployeeId { get; set; }
    public int OfficeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string FatherOrSpouseName { get; set; } = string.Empty;
    public string CNIC { get; set; } = string.Empty;
    public DateOnly DateOfBirth { get; set; }
    public string Gender { get; set; } = string.Empty;
    public string MaritalStatus { get; set; } = string.Empty;
    public string? BloodGroup { get; set; }
    public string? ProfilePhotoUrl { get; set; }
    public string? PersonalEmail { get; set; }
    public string OfficialEmail { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string EmergencyContactName { get; set; } = string.Empty;
    public string EmergencyContactPhone { get; set; } = string.Empty;
    public string CurrentAddress { get; set; } = string.Empty;
    public string PermanentAddress { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;

    public int DepartmentId { get; set; }
    public int DesignationId { get; set; }
    public int? ReportingManagerId { get; set; }
    public string EmploymentType { get; set; } = string.Empty;
    public DateOnly JoiningDate { get; set; }
    public DateOnly? ProbationEndDate { get; set; }
    public string EmploymentStatus { get; set; } = "Active";

    public string BankName { get; set; } = string.Empty;
    public string? BankBranchCode { get; set; }
    public string BankAccountTitle { get; set; } = string.Empty;
    public string BankAccountNumber { get; set; } = string.Empty;
    public decimal BasicSalary { get; set; }
    public decimal Allowances { get; set; }
    public decimal GrossSalary { get; private set; }
    public string TaxStatus { get; set; } = "Filer";
    public string? NTN { get; set; }

    public int? UserId { get; set; }

    public Office Office { get; set; } = null!;
    public Department Department { get; set; } = null!;
    public Designation Designation { get; set; } = null!;
    public Employee? ReportingManager { get; set; }
    public User? User { get; set; }
}

public sealed class AuditLog
{
    public long AuditLogId { get; set; }
    public int? OfficeId { get; set; }
    public int? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? IpAddress { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
