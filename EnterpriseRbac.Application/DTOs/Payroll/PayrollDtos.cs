using System.ComponentModel.DataAnnotations;

namespace EnterpriseRbac.Application.DTOs.Payroll;

public sealed record PayrollScheduleDto(
    int PayrollScheduleId,
    int OfficeId,
    string OfficeName,
    int EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string OfficialEmail,
    string DepartmentName,
    int PayYear,
    int PayMonth,
    decimal BasicSalary,
    decimal Allowances,
    decimal Bonus,
    decimal Deductions,
    decimal NetSalary,
    string ScheduleScope,
    bool SlipGenerated,
    DateTime? SlipGeneratedAtUtc,
    string? SlipNumber,
    bool EmailGenerated,
    DateTime? EmailGeneratedAtUtc,
    string EmailStatus,
    string PaymentStatus,
    string Cnic = ""
);

public sealed record GeneratePayrollScheduleRequest
{
    [Range(2020, 2100)]
    public int PayYear { get; init; }

    [Range(1, 12)]
    public int PayMonth { get; init; }

    [Required, RegularExpression("^(All|Specific)$")]
    public string Scope { get; init; } = "All";

    public int? EmployeeId { get; init; }

    [Range(0, 50000000)]
    public decimal Bonus { get; init; }

    [Range(0, 50000000)]
    public decimal Deductions { get; init; }

    public bool ForceRegenerate { get; init; } = false;
    public bool GenerateSlips { get; init; } = false;
    public bool GenerateEmails { get; init; } = false;
}

public sealed record PayrollExistingItemDto(
    int EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    bool SlipGenerated,
    bool EmailGenerated,
    string? CreatedByName,
    DateTime CreatedAtUtc
);

public sealed record PayrollExistingCheckDto(
    bool HasExisting,
    int ExistingCount,
    int MissingCount,
    int SlipsGeneratedCount,
    int EmailsGeneratedCount,
    string? CreatedByName,
    DateTime? LastCreatedAtUtc,
    IReadOnlyList<PayrollExistingItemDto> ExistingItems
);

public sealed record UpdatePayrollAdjustmentsRequest
{
    [Range(0, 50000000)]
    public decimal Bonus { get; init; }

    [Range(0, 50000000)]
    public decimal Deductions { get; init; }

    [Required, RegularExpression("^(Scheduled|Processed|Paid)$")]
    public string PaymentStatus { get; init; } = "Scheduled";
}

public sealed record BulkPayrollActionRequest
{
    [Range(2020, 2100)]
    public int PayYear { get; init; }

    [Range(1, 12)]
    public int PayMonth { get; init; }
}

public sealed record GeneratedEmailPreviewDto(
    int PayrollScheduleId,
    string ToEmail,
    string Subject,
    string Body,
    DateTime GeneratedAtUtc,
    string? AttachmentFileName = null
);

public sealed record GeneratedSlipDto(
    int PayrollScheduleId,
    string SlipNumber,
    string OfficeName,
    string EmployeeCode,
    string EmployeeName,
    string DepartmentName,
    string DesignationName,
    int PayYear,
    int PayMonth,
    decimal BasicSalary,
    decimal Allowances,
    decimal Bonus,
    decimal Deductions,
    decimal NetSalary,
    string BankName,
    string MaskedBankAccount,
    DateTime GeneratedAtUtc
);
