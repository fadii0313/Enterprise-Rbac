namespace EnterpriseRbac.Domain.Entities;

public sealed class MonthlyPayrollSchedule : AuditableEntity, IOfficeScoped
{
    public int PayrollScheduleId { get; set; }
    public int OfficeId { get; set; }
    public int EmployeeId { get; set; }
    public int PayYear { get; set; }
    public int PayMonth { get; set; }
    public decimal BasicSalary { get; set; }
    public decimal Allowances { get; set; }
    public decimal Bonus { get; set; }
    public decimal Deductions { get; set; }
    public decimal NetSalary { get; private set; }
    public string ScheduleScope { get; set; } = "All";
    public bool SlipGenerated { get; set; }
    public DateTime? SlipGeneratedAtUtc { get; set; }
    public string? SlipNumber { get; set; }
    public bool EmailGenerated { get; set; }
    public DateTime? EmailGeneratedAtUtc { get; set; }
    public string EmailStatus { get; set; } = "Pending";
    public string PaymentStatus { get; set; } = "Scheduled";

    public Office Office { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
}
