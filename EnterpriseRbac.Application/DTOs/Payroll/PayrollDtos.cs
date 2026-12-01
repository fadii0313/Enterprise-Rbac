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
    string PaymentStatus
);

public sealed record GeneratePayrollScheduleRequest(
    [property: Range(2020, 2100)] int PayYear,
    [property: Range(1, 12)] int PayMonth,
    [property: Required, RegularExpression("^(All|Specific)$")] string Scope, // "All" or "Specific"
    int? EmployeeId,
    [property: Range(0, 50000000)] decimal Bonus,
    [property: Range(0, 50000000)] decimal Deductions
);

public sealed record UpdatePayrollAdjustmentsRequest(
    [property: Range(0, 50000000)] decimal Bonus,
    [property: Range(0, 50000000)] decimal Deductions,
    [property: Required, RegularExpression("^(Scheduled|Processed|Paid)$")] string PaymentStatus
);

public sealed record BulkPayrollActionRequest(
    [property: Range(2020, 2100)] int PayYear,
    [property: Range(1, 12)] int PayMonth
);

public sealed record GeneratedEmailPreviewDto(
    int PayrollScheduleId,
    string ToEmail,
    string Subject,
    string Body,
    DateTime GeneratedAtUtc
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
