namespace EnterpriseRbac.Domain.Entities;

public sealed class EmailDeliveryLog
{
    public long EmailLogId { get; set; }
    public int? OfficeId { get; set; }
    public int? UserId { get; set; }
    public int? EmployeeId { get; set; }
    public string RecipientEmail { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending"; // Sent | Failed | Skipped
    public string? ProviderMessageId { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int? CreatedBy { get; set; }
}
