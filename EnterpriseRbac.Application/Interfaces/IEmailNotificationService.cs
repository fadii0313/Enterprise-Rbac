using EnterpriseRbac.Application.DTOs.Common;

namespace EnterpriseRbac.Application.Interfaces;

public sealed record EmailDeliveryLogDto(
    long EmailLogId,
    int? OfficeId,
    int? UserId,
    int? EmployeeId,
    string RecipientEmail,
    string Subject,
    string Status,
    string? ProviderMessageId,
    string? ErrorMessage,
    DateTime CreatedAtUtc);

public interface IEmailNotificationService
{
    Task<EmailDeliveryLogDto> SendOnboardingCredentialsAsync(
        int officeId, int userId, int employeeId, string fullName,
        string usernameEmail, string tempPassword, string? secondaryEmail, CancellationToken ct);

    Task<PagedResult<EmailDeliveryLogDto>> GetLogsPagedAsync(
        int page, int pageSize, string? status, string? search, CancellationToken ct);
}
