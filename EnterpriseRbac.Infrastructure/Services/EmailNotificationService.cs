using System.Net.Http.Json;
using System.Text.Json;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EnterpriseRbac.Infrastructure.Services;

public sealed class EmailNotificationService(
    AppDbContext db,
    IOfficeContext officeContext,
    IConfiguration? configuration = null,
    HttpClient? httpClient = null) : IEmailNotificationService
{
    private readonly HttpClient _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

    public async Task<EmailDeliveryLogDto> SendOnboardingCredentialsAsync(
        int officeId, int userId, int employeeId, string fullName,
        string usernameEmail, string tempPassword, string? secondaryEmail, CancellationToken ct)
    {
        var apiUrl = configuration?["EmailSettings:ApiUrl"];
        var apiToken = configuration?["EmailSettings:ApiToken"];
        var senderEmail = configuration?["EmailSettings:SenderEmail"];
        var senderName = configuration?["EmailSettings:SenderName"] ?? "PPRA";
        var loginUrl = configuration?["EmailSettings:SystemLoginUrl"] ?? "http://192.168.12.142:8085/login";

        var recipients = new List<string> { usernameEmail };
        if (!string.IsNullOrWhiteSpace(secondaryEmail) &&
            !secondaryEmail.Trim().Equals(usernameEmail, StringComparison.OrdinalIgnoreCase))
        {
            recipients.Add(secondaryEmail.Trim());
        }

        var subject = "Welcome to PPRA HRMS — Your Login Credentials";
        var body = $"""
            Dear {fullName},

            Your employee account has been created in the PPRA HRMS Portal.

            Login Credentials:
            - Username (Email): {usernameEmail}
            - Temporary Password: {tempPassword}
            - System Login URL: {loginUrl}

            Password Reset Instructions:
            1. Open the System Login URL above and sign in with your Username and Temporary Password.
            2. You will be prompted automatically to change your temporary password on your first login.
            3. Choose a strong password (minimum 8 characters) and keep it confidential.

            Regards,
            PPRA Human Resources Administration
            """;

        var log = new EmailDeliveryLog
        {
            OfficeId = officeId,
            UserId = userId,
            EmployeeId = employeeId,
            RecipientEmail = string.Join(", ", recipients),
            Subject = subject,
            Status = "Pending",
            CreatedAtUtc = DateTime.UtcNow,
            CreatedBy = officeContext.CurrentUserId > 0 ? officeContext.CurrentUserId : null
        };

        if (string.IsNullOrWhiteSpace(apiUrl) || string.IsNullOrWhiteSpace(apiToken) || string.IsNullOrWhiteSpace(senderEmail))
        {
            log.Status = "Skipped";
            log.ErrorMessage = "EmailSettings are not configured.";
            db.EmailDeliveryLogs.Add(log);
            await db.SaveChangesAsync(ct);
            return ToDto(log);
        }

        try
        {
            var payload = new Dictionary<string, object?>
            {
                ["to"] = recipients.ToArray(),
                ["from"] = $"{senderName} <{senderEmail}>",
                ["subject"] = subject,
                ["plain_body"] = body
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, apiUrl)
            {
                Content = JsonContent.Create(payload)
            };
            req.Headers.Add("X-Server-API-Key", apiToken);

            using var resp = await _http.SendAsync(req, ct);
            var respText = await resp.Content.ReadAsStringAsync(ct);

            if (!resp.IsSuccessStatusCode)
            {
                log.Status = "Failed";
                log.ErrorMessage = $"HTTP {(int)resp.StatusCode}: {Truncate(respText, 900)}";
            }
            else
            {
                using var doc = JsonDocument.Parse(respText);
                var apiStatus = doc.RootElement.TryGetProperty("status", out var st) ? st.GetString() : null;
                var msgId = doc.RootElement.TryGetProperty("data", out var dataEl) &&
                            dataEl.TryGetProperty("message_id", out var mid)
                    ? mid.GetString()
                    : null;

                if (string.Equals(apiStatus, "success", StringComparison.OrdinalIgnoreCase))
                {
                    log.Status = "Sent";
                    log.ProviderMessageId = Truncate(msgId, 120);
                }
                else
                {
                    log.Status = "Failed";
                    log.ErrorMessage = Truncate(respText, 900);
                }
            }
        }
        catch (Exception ex)
        {
            log.Status = "Failed";
            log.ErrorMessage = Truncate(ex.Message, 900);
        }

        db.EmailDeliveryLogs.Add(log);
        await db.SaveChangesAsync(ct);
        return ToDto(log);
    }

    public async Task<PagedResult<EmailDeliveryLogDto>> GetLogsPagedAsync(
        int page, int pageSize, string? status, string? search, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.EmailDeliveryLogs.AsNoTracking().AsQueryable();

        if (!officeContext.IsSuperAdmin)
            query = query.Where(x => x.OfficeId == officeContext.UserOfficeId);
        else if (officeContext.CurrentOfficeId.HasValue)
            query = query.Where(x => x.OfficeId == officeContext.CurrentOfficeId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status.Trim());

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(x =>
                x.RecipientEmail.ToLower().Contains(term) ||
                x.Subject.ToLower().Contains(term) ||
                (x.ErrorMessage != null && x.ErrorMessage.ToLower().Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(x => x.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => ToDto(x))
            .ToListAsync(ct);

        return new PagedResult<EmailDeliveryLogDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    private static EmailDeliveryLogDto ToDto(EmailDeliveryLog x) => new(
        x.EmailLogId, x.OfficeId, x.UserId, x.EmployeeId,
        x.RecipientEmail, x.Subject, x.Status, x.ProviderMessageId, x.ErrorMessage, x.CreatedAtUtc);

    private static string? Truncate(string? s, int max) =>
        string.IsNullOrEmpty(s) ? s : (s.Length <= max ? s : s[..max]);
}
