namespace EnterpriseRbac.Domain.Entities;

public sealed class AttendanceRecord : AuditableEntity, IOfficeScoped
{
    public int AttendanceId { get; set; }
    public int OfficeId { get; set; }
    public int EmployeeId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public DateTime? CheckInUtc { get; set; }
    public DateTime? CheckOutUtc { get; set; }
    public string Status { get; set; } = "Present"; // Present | Absent | Late | Leave | Half-Day
    public string? Remarks { get; set; }

    public Office Office { get; set; } = null!;
    public Employee Employee { get; set; } = null!;
}
