using System.ComponentModel.DataAnnotations;

namespace EnterpriseRbac.Application.DTOs.Employees;

public sealed record EmployeeListItemDto(
    int EmployeeId,
    int OfficeId,
    string OfficeName,
    string EmployeeCode,
    string FullName,
    string MaskedCnic,
    string OfficialEmail,
    string PhoneNumber,
    string DepartmentName,
    string DesignationName,
    string EmploymentType,
    string EmploymentStatus,
    DateOnly JoiningDate,
    decimal GrossSalary
);

public sealed record EmployeeDetailDto(
    int EmployeeId,
    int OfficeId,
    string OfficeName,
    string EmployeeCode,
    string FullName,
    string FatherOrSpouseName,
    string CNIC,
    DateOnly DateOfBirth,
    string Gender,
    string MaritalStatus,
    string? BloodGroup,
    string? ProfilePhotoUrl,
    string? PersonalEmail,
    string OfficialEmail,
    string PhoneNumber,
    string EmergencyContactName,
    string EmergencyContactPhone,
    string CurrentAddress,
    string PermanentAddress,
    string City,
    string Country,
    int DepartmentId,
    string DepartmentName,
    int DesignationId,
    string DesignationName,
    int? ReportingManagerId,
    string? ReportingManagerName,
    string EmploymentType,
    DateOnly JoiningDate,
    DateOnly? ProbationEndDate,
    string EmploymentStatus,
    string BankName,
    string? BankBranchCode,
    string BankAccountTitle,
    string BankAccountNumber,
    decimal BasicSalary,
    decimal Allowances,
    decimal GrossSalary,
    string TaxStatus,
    string? NTN,
    int? UserId,
    bool IsSensitiveDataMasked,
    DateTime CreatedAt,
    string? GeneratedTempPassword = null,
    string? EmailDeliveryStatus = null
);

public sealed record CreateEmployeeRequest
{
    public int? OfficeId { get; init; }

    [Required, StringLength(32, MinimumLength = 2), RegularExpression("^[A-Za-z0-9-_]+$")]
    public string EmployeeCode { get; init; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 2)]
    public string FatherOrSpouseName { get; init; } = string.Empty;

    [Required, StringLength(15, MinimumLength = 15), RegularExpression("^[0-9]{5}-[0-9]{7}-[0-9]{1}$")]
    public string CNIC { get; init; } = string.Empty;

    public DateOnly DateOfBirth { get; init; }

    [Required, StringLength(20)]
    public string Gender { get; init; } = string.Empty;

    [Required, StringLength(20)]
    public string MaritalStatus { get; init; } = string.Empty;

    [StringLength(10)]
    public string? BloodGroup { get; init; }

    [StringLength(500)]
    public string? ProfilePhotoUrl { get; init; }

    [EmailAddress, StringLength(150)]
    public string? PersonalEmail { get; init; }

    [Required, EmailAddress, StringLength(150)]
    public string OfficialEmail { get; init; } = string.Empty;

    [Required, StringLength(20, MinimumLength = 7), RegularExpression(@"^[0-9+\-\s()]{7,20}$")]
    public string PhoneNumber { get; init; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 2)]
    public string EmergencyContactName { get; init; } = string.Empty;

    [Required, StringLength(20, MinimumLength = 7), RegularExpression(@"^[0-9+\-\s()]{7,20}$")]
    public string EmergencyContactPhone { get; init; } = string.Empty;

    [Required, StringLength(400, MinimumLength = 5)]
    public string CurrentAddress { get; init; } = string.Empty;

    [Required, StringLength(400, MinimumLength = 5)]
    public string PermanentAddress { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 2)]
    public string City { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 2)]
    public string Country { get; init; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; init; }

    [Range(1, int.MaxValue)]
    public int DesignationId { get; init; }

    public int? ReportingManagerId { get; init; }

    [Required, StringLength(30)]
    public string EmploymentType { get; init; } = string.Empty;

    public DateOnly JoiningDate { get; init; }
    public DateOnly? ProbationEndDate { get; init; }

    [Required, StringLength(30)]
    public string EmploymentStatus { get; init; } = "Active";

    [Required, StringLength(120, MinimumLength = 2)]
    public string BankName { get; init; } = string.Empty;

    [StringLength(30)]
    public string? BankBranchCode { get; init; }

    [Required, StringLength(150, MinimumLength = 2)]
    public string BankAccountTitle { get; init; } = string.Empty;

    [Required, StringLength(34, MinimumLength = 8), RegularExpression(@"^[A-Za-z0-9\-\s]{8,34}$")]
    public string BankAccountNumber { get; init; } = string.Empty;

    [Range(0, 100000000)]
    public decimal BasicSalary { get; init; }

    [Range(0, 50000000)]
    public decimal Allowances { get; init; }

    [Required, StringLength(30)]
    public string TaxStatus { get; init; } = "Filer";

    [RegularExpression(@"^[0-9\-]{7,15}$")]
    public string? NTN { get; init; }

    public bool CreateUserAccount { get; init; } = true;

    [StringLength(128, MinimumLength = 8)]
    public string? InitialPassword { get; init; }
}

public sealed record UpdateEmployeeRequest
{
    [Required, StringLength(150, MinimumLength = 2)]
    public string FullName { get; init; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 2)]
    public string FatherOrSpouseName { get; init; } = string.Empty;

    [Required, StringLength(15, MinimumLength = 15), RegularExpression("^[0-9]{5}-[0-9]{7}-[0-9]{1}$")]
    public string CNIC { get; init; } = string.Empty;

    public DateOnly DateOfBirth { get; init; }

    [Required, StringLength(20)]
    public string Gender { get; init; } = string.Empty;

    [Required, StringLength(20)]
    public string MaritalStatus { get; init; } = string.Empty;

    [StringLength(10)]
    public string? BloodGroup { get; init; }

    [StringLength(500)]
    public string? ProfilePhotoUrl { get; init; }

    [EmailAddress, StringLength(150)]
    public string? PersonalEmail { get; init; }

    [Required, EmailAddress, StringLength(150)]
    public string OfficialEmail { get; init; } = string.Empty;

    [Required, StringLength(20, MinimumLength = 7), RegularExpression(@"^[0-9+\-\s()]{7,20}$")]
    public string PhoneNumber { get; init; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 2)]
    public string EmergencyContactName { get; init; } = string.Empty;

    [Required, StringLength(20, MinimumLength = 7), RegularExpression(@"^[0-9+\-\s()]{7,20}$")]
    public string EmergencyContactPhone { get; init; } = string.Empty;

    [Required, StringLength(400, MinimumLength = 5)]
    public string CurrentAddress { get; init; } = string.Empty;

    [Required, StringLength(400, MinimumLength = 5)]
    public string PermanentAddress { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 2)]
    public string City { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 2)]
    public string Country { get; init; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; init; }

    [Range(1, int.MaxValue)]
    public int DesignationId { get; init; }

    public int? ReportingManagerId { get; init; }

    [Required, StringLength(30)]
    public string EmploymentType { get; init; } = string.Empty;

    public DateOnly JoiningDate { get; init; }
    public DateOnly? ProbationEndDate { get; init; }

    [Required, StringLength(30)]
    public string EmploymentStatus { get; init; } = "Active";

    [Required, StringLength(120, MinimumLength = 2)]
    public string BankName { get; init; } = string.Empty;

    [StringLength(30)]
    public string? BankBranchCode { get; init; }

    [Required, StringLength(150, MinimumLength = 2)]
    public string BankAccountTitle { get; init; } = string.Empty;

    [Required, StringLength(34, MinimumLength = 8), RegularExpression(@"^[A-Za-z0-9\-\s]{8,34}$")]
    public string BankAccountNumber { get; init; } = string.Empty;

    [Range(0, 100000000)]
    public decimal BasicSalary { get; init; }

    [Range(0, 50000000)]
    public decimal Allowances { get; init; }

    [Required, StringLength(30)]
    public string TaxStatus { get; init; } = "Filer";

    [RegularExpression(@"^[0-9\-]{7,15}$")]
    public string? NTN { get; init; }
}

public sealed record UpdateOwnProfileRequest
{
    [Required, StringLength(20, MinimumLength = 7), RegularExpression(@"^[0-9+\-\s()]{7,20}$")]
    public string PhoneNumber { get; init; } = string.Empty;

    [Required, StringLength(400, MinimumLength = 5)]
    public string CurrentAddress { get; init; } = string.Empty;
}

public sealed record EmployeeExcelImportResultDto(
    int ImportedCount,
    int SkippedCount,
    IReadOnlyList<string> Errors,
    IReadOnlyList<EmployeeListItemDto> ImportedEmployees
);
