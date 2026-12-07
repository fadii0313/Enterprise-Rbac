using System.Globalization;
using ClosedXML.Excel;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Payroll;
using EnterpriseRbac.Application.DTOs.Rbac;
using EnterpriseRbac.Application.Helpers;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Domain.Exceptions;
using EnterpriseRbac.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseRbac.Infrastructure.Services;

public sealed class PayrollService(
    AppDbContext db,
    IOfficeContext officeContext,
    IAuditLogService auditLogService) : IPayrollService
{
    private async Task<int?> TryResolveOwnEmployeeIdAsync(CancellationToken ct)
    {
        var userId = officeContext.CurrentUserId;
        var userEmail = officeContext.CurrentUserEmail?.Trim().ToLowerInvariant();
        var empId = await db.Employees
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => !e.IsDeleted && (e.UserId == userId || (userEmail != null && e.OfficialEmail.ToLower() == userEmail)))
            .Select(e => (int?)e.EmployeeId)
            .FirstOrDefaultAsync(ct);
        return empId;
    }

    public async Task<IReadOnlyList<PayrollScheduleDto>> GetSchedulesAsync(
        int year, int month, int? employeeId, bool? slipGenerated, bool? emailGenerated, CancellationToken ct)
    {
        var query = db.MonthlyPayrollSchedules
            .AsNoTracking()
            .Include(p => p.Office)
            .Include(p => p.Employee)
            .ThenInclude(e => e.Department)
            .Where(p => p.PayYear == year && p.PayMonth == month);

        if (officeContext.IsEmployee)
        {
            var ownEmpId = await TryResolveOwnEmployeeIdAsync(ct);
            if (!ownEmpId.HasValue) return [];
            query = query.Where(p => p.EmployeeId == ownEmpId.Value && p.SlipGenerated);
        }
        else if (employeeId.HasValue)
        {
            query = query.Where(p => p.EmployeeId == employeeId.Value);
        }
        if (slipGenerated.HasValue)
            query = query.Where(p => p.SlipGenerated == slipGenerated.Value);
        if (emailGenerated.HasValue)
            query = query.Where(p => p.EmailGenerated == emailGenerated.Value);

        return await query
            .OrderBy(p => p.Office.OfficeName)
            .ThenBy(p => p.Employee.EmployeeCode)
            .Select(p => new PayrollScheduleDto(
                p.PayrollScheduleId,
                p.OfficeId,
                p.Office.OfficeName,
                p.EmployeeId,
                p.Employee.EmployeeCode,
                p.Employee.FullName,
                p.Employee.OfficialEmail,
                p.Employee.Department.DepartmentName,
                p.PayYear,
                p.PayMonth,
                p.BasicSalary,
                p.Allowances,
                p.Bonus,
                p.Deductions,
                p.BasicSalary + p.Allowances + p.Bonus - p.Deductions,
                p.ScheduleScope,
                p.SlipGenerated,
                p.SlipGeneratedAtUtc,
                p.SlipNumber,
                p.EmailGenerated,
                p.EmailGeneratedAtUtc,
                p.EmailStatus,
                p.PaymentStatus,
                p.Employee.CNIC))
            .ToListAsync(ct);
    }

    public async Task<PagedResult<PayrollScheduleDto>> GetSchedulesPagedAsync(
        int year, int month, int? employeeId, bool? slipGenerated, bool? emailGenerated, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.MonthlyPayrollSchedules
            .AsNoTracking()
            .Include(p => p.Office)
            .Include(p => p.Employee)
            .ThenInclude(e => e.Department)
            .Where(p => p.PayYear == year && p.PayMonth == month);

        if (officeContext.IsEmployee)
        {
            var ownEmpId = await TryResolveOwnEmployeeIdAsync(ct);
            if (!ownEmpId.HasValue)
                return new PagedResult<PayrollScheduleDto> { Items = [], TotalCount = 0, Page = page, PageSize = pageSize };
            query = query.Where(p => p.EmployeeId == ownEmpId.Value && p.SlipGenerated);
        }
        else if (employeeId.HasValue)
        {
            query = query.Where(p => p.EmployeeId == employeeId.Value);
        }
        if (slipGenerated.HasValue)
            query = query.Where(p => p.SlipGenerated == slipGenerated.Value);
        if (emailGenerated.HasValue)
            query = query.Where(p => p.EmailGenerated == emailGenerated.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(p => p.Office.OfficeName)
            .ThenBy(p => p.Employee.EmployeeCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new PayrollScheduleDto(
                p.PayrollScheduleId,
                p.OfficeId,
                p.Office.OfficeName,
                p.EmployeeId,
                p.Employee.EmployeeCode,
                p.Employee.FullName,
                p.Employee.OfficialEmail,
                p.Employee.Department.DepartmentName,
                p.PayYear,
                p.PayMonth,
                p.BasicSalary,
                p.Allowances,
                p.Bonus,
                p.Deductions,
                p.BasicSalary + p.Allowances + p.Bonus - p.Deductions,
                p.ScheduleScope,
                p.SlipGenerated,
                p.SlipGeneratedAtUtc,
                p.SlipNumber,
                p.EmailGenerated,
                p.EmailGeneratedAtUtc,
                p.EmailStatus,
                p.PaymentStatus,
                p.Employee.CNIC))
            .ToListAsync(ct);

        return new PagedResult<PayrollScheduleDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<PagedResult<PayrollScheduleDto>> GetHistoryAsync(int? employeeId, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.MonthlyPayrollSchedules
            .AsNoTracking()
            .Include(p => p.Office)
            .Include(p => p.Employee).ThenInclude(e => e.Department)
            .AsQueryable();

        if (officeContext.IsEmployee)
        {
            var ownEmpId = await TryResolveOwnEmployeeIdAsync(ct);
            if (!ownEmpId.HasValue)
                return new PagedResult<PayrollScheduleDto> { Items = [], TotalCount = 0, Page = page, PageSize = pageSize };
            query = query.Where(p => p.EmployeeId == ownEmpId.Value && p.SlipGenerated);
        }
        else if (employeeId.HasValue)
        {
            query = query.Where(p => p.EmployeeId == employeeId.Value);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.PayYear)
            .ThenByDescending(p => p.PayMonth)
            .ThenBy(p => p.Employee.EmployeeCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new PayrollScheduleDto(
                p.PayrollScheduleId, p.OfficeId, p.Office.OfficeName, p.EmployeeId,
                p.Employee.EmployeeCode, p.Employee.FullName, p.Employee.OfficialEmail,
                p.Employee.Department.DepartmentName, p.PayYear, p.PayMonth,
                p.BasicSalary, p.Allowances, p.Bonus, p.Deductions,
                p.BasicSalary + p.Allowances + p.Bonus - p.Deductions,
                p.ScheduleScope, p.SlipGenerated, p.SlipGeneratedAtUtc, p.SlipNumber,
                p.EmailGenerated, p.EmailGeneratedAtUtc, p.EmailStatus, p.PaymentStatus, p.Employee.CNIC))
            .ToListAsync(ct);

        return new PagedResult<PayrollScheduleDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<PagedResult<AuditLogDto>> GetPayrollLogsAsync(int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        if (officeContext.IsEmployee)
            return new PagedResult<AuditLogDto> { Items = [], TotalCount = 0, Page = page, PageSize = pageSize };

        var query = db.AuditLogs
            .AsNoTracking()
            .Where(a => a.EntityName == nameof(MonthlyPayrollSchedule));

        if (!officeContext.IsSuperAdmin)
            query = query.Where(a => a.OfficeId == officeContext.UserOfficeId);
        else if (officeContext.CurrentOfficeId.HasValue)
            query = query.Where(a => a.OfficeId == officeContext.CurrentOfficeId.Value);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(a => a.TimestampUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var userIds = rows.Where(r => r.UserId.HasValue).Select(r => r.UserId!.Value).Distinct().ToList();
        var userNames = await db.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => userIds.Contains(u.UserId))
            .ToDictionaryAsync(u => u.UserId, u => u.FullName, ct);

        var items = rows.Select(a => new AuditLogDto(
            a.AuditLogId,
            a.OfficeId,
            a.UserId,
            a.UserEmail,
            a.UserId.HasValue && userNames.TryGetValue(a.UserId.Value, out var name) ? name : null,
            a.Action,
            a.EntityName,
            a.EntityId,
            a.OldValues,
            a.NewValues,
            a.IpAddress,
            a.TimestampUtc)).ToList();

        return new PagedResult<AuditLogDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<PayrollExistingCheckDto> CheckExistingAsync(
        int year, int month, string scope, int? employeeId, CancellationToken ct)
    {
        var empQuery = db.Employees
            .AsNoTracking()
            .Where(e => e.EmploymentStatus == "Active" || e.EmploymentStatus == "Probation");

        if (scope == "Specific" && employeeId.HasValue)
            empQuery = empQuery.Where(e => e.EmployeeId == employeeId.Value);

        var targetEmployees = await empQuery.Select(e => e.EmployeeId).ToListAsync(ct);
        var targetSet = targetEmployees.ToHashSet();

        var existingRows = await db.MonthlyPayrollSchedules
            .AsNoTracking()
            .Include(p => p.Employee)
            .Where(p => p.PayYear == year && p.PayMonth == month && targetSet.Contains(p.EmployeeId))
            .OrderBy(p => p.Employee.EmployeeCode)
            .ToListAsync(ct);

        var creatorIds = existingRows
            .Select(r => r.UpdatedBy ?? r.CreatedBy)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var userMap = creatorIds.Count == 0
            ? new Dictionary<int, string>()
            : await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => creatorIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => $"{u.FullName} ({u.Email})", ct);

        var items = existingRows.Select(r =>
        {
            var uid = r.UpdatedBy ?? r.CreatedBy;
            var creatorName = uid.HasValue && userMap.TryGetValue(uid.Value, out var name) ? name : "System / Admin";
            return new PayrollExistingItemDto(
                r.EmployeeId,
                r.Employee.EmployeeCode,
                r.Employee.FullName,
                r.SlipGenerated,
                r.EmailGenerated,
                creatorName,
                r.UpdatedAt ?? r.CreatedAt);
        }).ToList();

        var latestItem = items.OrderByDescending(i => i.CreatedAtUtc).FirstOrDefault();

        return new PayrollExistingCheckDto(
            HasExisting: items.Count > 0,
            ExistingCount: items.Count,
            MissingCount: Math.Max(0, targetEmployees.Count - items.Count),
            SlipsGeneratedCount: items.Count(i => i.SlipGenerated),
            EmailsGeneratedCount: items.Count(i => i.EmailGenerated),
            CreatedByName: latestItem?.CreatedByName,
            LastCreatedAtUtc: latestItem?.CreatedAtUtc,
            ExistingItems: items);
    }

    public async Task<IReadOnlyList<PayrollScheduleDto>> GenerateAsync(
        GeneratePayrollScheduleRequest request, CancellationToken ct)
    {
        var empQuery = db.Employees
            .AsNoTracking()
            .Where(e => e.EmploymentStatus == "Active" || e.EmploymentStatus == "Probation");

        if (request.Scope == "Specific")
            empQuery = empQuery.Where(e => e.EmployeeId == request.EmployeeId!.Value);

        var employees = await empQuery.ToListAsync(ct);
        if (employees.Count == 0)
            throw new NotFoundException("No active employees found in the current scope for payroll scheduling.");

        var existingRows = await db.MonthlyPayrollSchedules
            .Where(p => p.PayYear == request.PayYear && p.PayMonth == request.PayMonth)
            .ToDictionaryAsync(p => p.EmployeeId, ct);

        var affectedRows = new List<MonthlyPayrollSchedule>();
        var now = DateTime.UtcNow;

        foreach (var emp in employees)
        {
            if (emp.BasicSalary + emp.Allowances + request.Bonus < request.Deductions)
                throw new DomainValidationException($"Deductions exceed gross pay for {emp.FullName} ({emp.EmployeeCode}).");

            if (existingRows.TryGetValue(emp.EmployeeId, out var existing))
            {
                if (!request.ForceRegenerate)
                    continue;

                existing.BasicSalary = emp.BasicSalary;
                existing.Allowances = emp.Allowances;
                existing.Bonus = request.Bonus;
                existing.Deductions = request.Deductions;
                existing.ScheduleScope = request.Scope;
                affectedRows.Add(existing);
            }
            else
            {
                var row = new MonthlyPayrollSchedule
                {
                    OfficeId = emp.OfficeId,
                    EmployeeId = emp.EmployeeId,
                    PayYear = request.PayYear,
                    PayMonth = request.PayMonth,
                    BasicSalary = emp.BasicSalary,
                    Allowances = emp.Allowances,
                    Bonus = request.Bonus,
                    Deductions = request.Deductions,
                    ScheduleScope = request.Scope,
                    SlipGenerated = false,
                    EmailGenerated = false,
                    EmailStatus = "Pending",
                    PaymentStatus = "Scheduled"
                };
                db.MonthlyPayrollSchedules.Add(row);
                affectedRows.Add(row);
            }
        }

        await db.SaveChangesAsync(ct);

        if ((request.GenerateSlips || request.GenerateEmails) && affectedRows.Count > 0)
        {
            foreach (var row in affectedRows)
            {
                if (request.GenerateSlips)
                {
                    row.SlipGenerated = true;
                    row.SlipGeneratedAtUtc = now;
                    row.SlipNumber = $"SLP-{row.PayYear}{row.PayMonth:D2}-{row.PayrollScheduleId:D4}";
                    if (row.PaymentStatus == "Scheduled") row.PaymentStatus = "Processed";
                }
                if (request.GenerateEmails)
                {
                    row.EmailGenerated = true;
                    row.EmailGeneratedAtUtc = now;
                    row.EmailStatus = "Generated";
                }
            }
            await db.SaveChangesAsync(ct);
        }

        return await GetSchedulesAsync(request.PayYear, request.PayMonth, request.Scope == "Specific" ? request.EmployeeId : null, null, null, ct);
    }

    public async Task<PayrollScheduleDto> UpdateAdjustmentsAsync(
        int id, UpdatePayrollAdjustmentsRequest request, CancellationToken ct)
    {
        var row = await db.MonthlyPayrollSchedules
            .Include(p => p.Office)
            .Include(p => p.Employee).ThenInclude(e => e.Department)
            .FirstOrDefaultAsync(p => p.PayrollScheduleId == id, ct)
            ?? throw new NotFoundException($"Payroll schedule {id} not found.");

        if (!officeContext.IsSuperAdmin && row.OfficeId != officeContext.UserOfficeId)
            throw new ForbiddenException("Cross-office access is prohibited.");

        if (row.BasicSalary + row.Allowances + request.Bonus < request.Deductions)
            throw new DomainValidationException("Deductions cannot exceed total earnings (Basic + Allowances + Bonus).");

        row.Bonus = request.Bonus;
        row.Deductions = request.Deductions;
        row.PaymentStatus = request.PaymentStatus;
        await db.SaveChangesAsync(ct);

        return new PayrollScheduleDto(
            row.PayrollScheduleId, row.OfficeId, row.Office.OfficeName, row.EmployeeId,
            row.Employee.EmployeeCode, row.Employee.FullName, row.Employee.OfficialEmail,
            row.Employee.Department.DepartmentName, row.PayYear, row.PayMonth,
            row.BasicSalary, row.Allowances, row.Bonus, row.Deductions,
            row.BasicSalary + row.Allowances + row.Bonus - row.Deductions,
            row.ScheduleScope, row.SlipGenerated, row.SlipGeneratedAtUtc, row.SlipNumber,
            row.EmailGenerated, row.EmailGeneratedAtUtc, row.EmailStatus, row.PaymentStatus);
    }

    public async Task<GeneratedSlipDto> GenerateSlipAsync(int id, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can generate salary slips.");

        var row = await db.MonthlyPayrollSchedules
            .Include(p => p.Office)
            .Include(p => p.Employee).ThenInclude(e => e.Department)
            .Include(p => p.Employee).ThenInclude(e => e.Designation)
            .FirstOrDefaultAsync(p => p.PayrollScheduleId == id, ct)
            ?? throw new NotFoundException($"Payroll schedule {id} not found.");

        var now = DateTime.UtcNow;
        if (!row.SlipGenerated)
        {
            row.SlipGenerated = true;
            row.SlipGeneratedAtUtc = now;
            row.SlipNumber = $"SLP-{row.PayYear}{row.PayMonth:D2}-{row.PayrollScheduleId:D4}";
            if (row.PaymentStatus == "Scheduled") row.PaymentStatus = "Processed";
            await db.SaveChangesAsync(ct);
            await auditLogService.WriteAsync(
                row.OfficeId, officeContext.CurrentUserId, officeContext.CurrentUserEmail,
                "GenerateSlip", nameof(MonthlyPayrollSchedule), row.PayrollScheduleId.ToString(),
                null, $"{{\"SlipNumber\":\"{row.SlipNumber}\",\"Employee\":\"{row.Employee.EmployeeCode}\"}}",
                officeContext.ClientIp, ct);
        }

        return new GeneratedSlipDto(
            row.PayrollScheduleId,
            row.SlipNumber!,
            row.Office.OfficeName,
            row.Employee.EmployeeCode,
            row.Employee.FullName,
            row.Employee.Department.DepartmentName,
            row.Employee.Designation.DesignationName,
            row.PayYear,
            row.PayMonth,
            row.BasicSalary,
            row.Allowances,
            row.Bonus,
            row.Deductions,
            row.BasicSalary + row.Allowances + row.Bonus - row.Deductions,
            row.Employee.BankName,
            FieldMaskingHelper.MaskBankAccount(row.Employee.BankAccountNumber, unmasked: true),
            row.SlipGeneratedAtUtc ?? now);
    }

    public async Task<GeneratedEmailPreviewDto> GenerateEmailAsync(int id, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can generate payroll emails.");

        var row = await db.MonthlyPayrollSchedules
            .Include(p => p.Office)
            .Include(p => p.Employee)
            .FirstOrDefaultAsync(p => p.PayrollScheduleId == id, ct)
            ?? throw new NotFoundException($"Payroll schedule {id} not found.");

        var now = DateTime.UtcNow;
        if (!row.EmailGenerated)
        {
            row.EmailGenerated = true;
            row.EmailGeneratedAtUtc = now;
            row.EmailStatus = "Generated";
            await db.SaveChangesAsync(ct);
            await auditLogService.WriteAsync(
                row.OfficeId, officeContext.CurrentUserId, officeContext.CurrentUserEmail,
                "GenerateEmail", nameof(MonthlyPayrollSchedule), row.PayrollScheduleId.ToString(),
                null, $"{{\"To\":\"{row.Employee.OfficialEmail}\",\"Period\":\"{row.PayYear}-{row.PayMonth:D2}\"}}",
                officeContext.ClientIp, ct);
        }

        var attachmentName = $"Salary-Statement-{row.PayYear}-{row.PayMonth:D2}-{row.Employee.EmployeeCode}.pdf";
        var (subject, body) = BuildPayrollEmail(row, attachmentName);
        return new GeneratedEmailPreviewDto(
            row.PayrollScheduleId,
            row.Employee.OfficialEmail,
            subject,
            body,
            row.EmailGeneratedAtUtc ?? now,
            attachmentName);
    }

    private static (string Subject, string Body) BuildPayrollEmail(MonthlyPayrollSchedule row, string attachmentName)
    {
        var net = row.BasicSalary + row.Allowances + row.Bonus - row.Deductions;
        var subject = $"Payslip & Monthly Schedule — {row.PayYear}-{row.PayMonth:D2} ({row.Employee.EmployeeCode})";
        var body = $"""
            Dear {row.Employee.FullName},

            Your monthly payroll schedule for {row.PayYear}-{row.PayMonth:D2} ({row.Office.OfficeName}) has been generated:
            - Basic Salary: {row.BasicSalary:N2}
            - Allowances:   {row.Allowances:N2}
            - Bonus:        {row.Bonus:N2}
            - Deductions:   {row.Deductions:N2}
            - Net Payable:  {net:N2}
            - Slip Number:  {row.SlipNumber ?? "Pending"}

            Attached PDF: {attachmentName}

            Regards,
            PPRA Payroll Administration
            """;
        return (subject, body);
    }

    public async Task<int> BulkGenerateSlipsAsync(BulkPayrollActionRequest request, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can bulk-generate salary slips.");

        var rows = await db.MonthlyPayrollSchedules
            .Where(p => p.PayYear == request.PayYear && p.PayMonth == request.PayMonth && !p.SlipGenerated)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var row in rows)
        {
            row.SlipGenerated = true;
            row.SlipGeneratedAtUtc = now;
            row.SlipNumber = $"SLP-{row.PayYear}{row.PayMonth:D2}-{row.PayrollScheduleId:D4}";
            if (row.PaymentStatus == "Scheduled") row.PaymentStatus = "Processed";
        }

        await db.SaveChangesAsync(ct);
        return rows.Count;
    }

    public async Task<int> BulkGenerateEmailsAsync(BulkPayrollActionRequest request, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can bulk-generate payroll emails.");

        var rows = await db.MonthlyPayrollSchedules
            .Where(p => p.PayYear == request.PayYear && p.PayMonth == request.PayMonth && !p.EmailGenerated)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var row in rows)
        {
            row.EmailGenerated = true;
            row.EmailGeneratedAtUtc = now;
            row.EmailStatus = "Generated";
        }

        await db.SaveChangesAsync(ct);
        return rows.Count;
    }

    public async Task<byte[]> ExportSlipExcelAsync(int year, int month, int? employeeId, int? scheduleId, CancellationToken ct)
    {
        var query = db.MonthlyPayrollSchedules
            .AsNoTracking()
            .Include(p => p.Office)
            .Include(p => p.Employee)
                .ThenInclude(e => e.Designation)
            .AsQueryable();

        if (officeContext.IsEmployee)
        {
            var ownEmpId = await TryResolveOwnEmployeeIdAsync(ct)
                ?? throw new NotFoundException("No employee profile is linked to your account yet.");
            query = query.Where(p => p.EmployeeId == ownEmpId && p.SlipGenerated);
            if (scheduleId.HasValue)
                query = query.Where(p => p.PayrollScheduleId == scheduleId.Value);
        }
        else if (scheduleId.HasValue)
        {
            query = query.Where(p => p.PayrollScheduleId == scheduleId.Value);
        }
        else
        {
            query = query.Where(p => p.PayYear == year && p.PayMonth == month);
            if (employeeId.HasValue)
                query = query.Where(p => p.EmployeeId == employeeId.Value);
        }

        var rows = await query
            .OrderBy(p => p.Office.OfficeName)
            .ThenBy(p => p.Employee.EmployeeCode)
            .ToListAsync(ct);

        if (rows.Count == 0)
            throw new NotFoundException("No payroll schedule records found to export.");

        var logoPath = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "Assets", "ppra-logo.png"),
            Path.Combine(Directory.GetCurrentDirectory(), "Assets", "ppra-logo.png"),
            Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "ppra-logo.png")
        }.FirstOrDefault(File.Exists);

        using var wb = new XLWorkbook();
        var usedSheetNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            var rawName = $"{row.Employee.EmployeeCode}_{row.Employee.FullName}".Replace("/", "-").Replace("\\", "-");
            var baseName = rawName.Length > 28 ? rawName[..28] : rawName;
            var sheetName = baseName;
            var suffix = 2;
            while (!usedSheetNames.Add(sheetName))
            {
                sheetName = $"{baseName[..Math.Min(baseName.Length, 25)]}_{suffix++}";
            }

            var ws = wb.Worksheets.Add(sheetName);
            ws.Column(1).Width = 10;
            ws.Column(2).Width = 38;
            ws.Column(3).Width = 22;
            ws.Column(4).Width = 22;

            if (logoPath is not null)
            {
                var pic = ws.AddPicture(logoPath).MoveTo(ws.Cell("A1"), 4, 4);
                pic.WithSize(68, 68);
            }

            var monthName = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(row.PayMonth);

            void HeaderRow(int r, string text, int fontSize = 11, bool bold = true, string? colorHex = null)
            {
                ws.Range(r, 1, r, 4).Merge();
                var cell = ws.Cell(r, 1);
                cell.Value = text;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Font.Bold = bold;
                cell.Style.Font.FontSize = fontSize;
                if (colorHex is not null) cell.Style.Font.FontColor = XLColor.FromHtml(colorHex);
            }

            HeaderRow(1, "GOVERNMENT OF PAKISTAN", 12, true, "#0F172A");
            HeaderRow(2, "PUBLIC PROCUREMENT REGULATORY AUTHORITY", 12, true, "#0F172A");
            HeaderRow(3, "(E-Pak Acquisition & Disposal System - EPADS)", 10, true, "#334155");
            HeaderRow(4, "ISLAMABAD", 10, true, "#334155");
            HeaderRow(5, $"Salary Statement ({monthName} {row.PayYear})", 12, true, "#166534");

            var cnic = row.Employee.CNIC;
            var bankAcct = FieldMaskingHelper.MaskBankAccount(row.Employee.BankAccountNumber, officeContext.IsSuperAdmin);

            ws.Cell(7, 1).Value = "Name:"; ws.Cell(7, 1).Style.Font.Bold = true;
            ws.Cell(7, 2).Value = row.Employee.FullName;
            ws.Cell(7, 3).Value = "Slip #:"; ws.Cell(7, 3).Style.Font.Bold = true;
            ws.Cell(7, 4).Value = row.SlipNumber ?? "Pending";

            ws.Cell(8, 1).Value = "Designation:"; ws.Cell(8, 1).Style.Font.Bold = true;
            ws.Cell(8, 2).Value = row.Employee.Designation?.DesignationName ?? "-";
            ws.Cell(8, 3).Value = "Code:"; ws.Cell(8, 3).Style.Font.Bold = true;
            ws.Cell(8, 4).Value = row.Employee.EmployeeCode;

            ws.Cell(9, 1).Value = "Status:"; ws.Cell(9, 1).Style.Font.Bold = true;
            ws.Cell(9, 2).Value = row.Employee.EmploymentStatus;
            ws.Cell(9, 3).Value = "CNIC:"; ws.Cell(9, 3).Style.Font.Bold = true;
            ws.Cell(9, 4).Value = cnic;

            ws.Cell(10, 1).Value = "D.O.B:"; ws.Cell(10, 1).Style.Font.Bold = true;
            ws.Cell(10, 2).Value = row.Employee.DateOfBirth.ToString("dd-MM-yyyy");
            ws.Cell(10, 3).Value = "D.O. Joining:"; ws.Cell(10, 3).Style.Font.Bold = true;
            ws.Cell(10, 4).Value = row.Employee.JoiningDate.ToString("dd-MM-yyyy");

            var rIdx = 12;
            ws.Cell(rIdx, 1).Value = "Pay and Allowances";
            ws.Cell(rIdx, 1).Style.Font.Bold = true;
            ws.Cell(rIdx, 1).Style.Font.FontSize = 11;
            rIdx++;

            void WriteSlipRow(string sr, string label, decimal? amount, bool bold = false, string? bgHex = null)
            {
                ws.Range(rIdx, 2, rIdx, 3).Merge();
                ws.Cell(rIdx, 1).Value = sr;
                ws.Cell(rIdx, 2).Value = label;
                if (amount.HasValue)
                {
                    ws.Cell(rIdx, 4).Value = amount.Value;
                    ws.Cell(rIdx, 4).Style.NumberFormat.Format = "#,##0.00";
                }
                else
                {
                    ws.Cell(rIdx, 4).Value = "Amount Rs.";
                }
                ws.Cell(rIdx, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                var rng = ws.Range(rIdx, 1, rIdx, 4);
                rng.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                rng.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
                rng.Style.Font.Bold = bold;
                if (bgHex is not null) rng.Style.Fill.BackgroundColor = XLColor.FromHtml(bgHex);
                rIdx++;
            }

            var gross = row.BasicSalary + row.Allowances + row.Bonus;
            var net = gross - row.Deductions;

            WriteSlipRow("Sr.#", "Wage Type", null, true, "#ECFDF5");
            WriteSlipRow("", "Lump Sump / Basic", row.BasicSalary, true);
            WriteSlipRow("1.", "Allowances", row.Allowances);
            WriteSlipRow("2.", "Bonus / Others", row.Bonus);
            WriteSlipRow("", "Total Gross Salary", gross, true, "#F8FAFC");

            rIdx++;
            ws.Cell(rIdx, 1).Value = "Deductions";
            ws.Cell(rIdx, 1).Style.Font.Bold = true;
            ws.Cell(rIdx, 1).Style.Font.FontSize = 11;
            rIdx++;

            WriteSlipRow("Sr.#", "Wage Type", null, true, "#FEF2F2");
            WriteSlipRow("1.", "Deductions / Tax", row.Deductions);
            WriteSlipRow("", "Total Deductions", row.Deductions, true, "#F8FAFC");

            rIdx++;
            WriteSlipRow("", "Net Salary Payable", net, true, "#DCFCE7");

            rIdx++;
            ws.Cell(rIdx, 1).Value = "Bank Account:"; ws.Cell(rIdx, 1).Style.Font.Bold = true;
            ws.Range(rIdx, 2, rIdx, 4).Merge();
            ws.Cell(rIdx, 2).Value = bankAcct;

            rIdx += 2;
            ws.Range(rIdx, 1, rIdx, 4).Merge();
            ws.Cell(rIdx, 1).Value = "Note: Computer generated statement, does not require any signature.";
            ws.Cell(rIdx, 1).Style.Font.Italic = true;
            ws.Cell(rIdx, 1).Style.Font.FontSize = 9;
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<PagedResult<PayrollScheduleDto>> GetMySlipsPagedAsync(int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var userId = officeContext.CurrentUserId;
        var userEmail = officeContext.CurrentUserEmail?.Trim().ToLowerInvariant();

        var emp = await db.Employees
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(e => !e.IsDeleted && (e.UserId == userId || (userEmail != null && e.OfficialEmail.ToLower() == userEmail)), ct)
            ?? throw new NotFoundException("No employee profile is linked to your account yet.");

        var query = db.MonthlyPayrollSchedules
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(p => p.Office)
            .Include(p => p.Employee).ThenInclude(e => e.Department)
            .Where(p => !p.IsDeleted && p.EmployeeId == emp.EmployeeId && p.SlipGenerated);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.PayYear)
            .ThenByDescending(p => p.PayMonth)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new PayrollScheduleDto(
                p.PayrollScheduleId, p.OfficeId, p.Office.OfficeName, p.EmployeeId,
                p.Employee.EmployeeCode, p.Employee.FullName, p.Employee.OfficialEmail,
                p.Employee.Department.DepartmentName, p.PayYear, p.PayMonth,
                p.BasicSalary, p.Allowances, p.Bonus, p.Deductions,
                p.BasicSalary + p.Allowances + p.Bonus - p.Deductions,
                p.ScheduleScope, p.SlipGenerated, p.SlipGeneratedAtUtc, p.SlipNumber,
                p.EmailGenerated, p.EmailGeneratedAtUtc, p.EmailStatus, p.PaymentStatus, p.Employee.CNIC))
            .ToListAsync(ct);

        return new PagedResult<PayrollScheduleDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<byte[]> ExportMySlipExcelAsync(int scheduleId, CancellationToken ct)
    {
        var userId = officeContext.CurrentUserId;
        var userEmail = officeContext.CurrentUserEmail?.Trim().ToLowerInvariant();

        var emp = await db.Employees
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(e => !e.IsDeleted && (e.UserId == userId || (userEmail != null && e.OfficialEmail.ToLower() == userEmail)), ct)
            ?? throw new NotFoundException("No employee profile is linked to your account yet.");

        var row = await db.MonthlyPayrollSchedules
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(p => !p.IsDeleted && p.PayrollScheduleId == scheduleId && p.EmployeeId == emp.EmployeeId && p.SlipGenerated, ct)
            ?? throw new NotFoundException("Pay slip not found for your account.");

        return await ExportSlipExcelAsync(row.PayYear, row.PayMonth, emp.EmployeeId, scheduleId, ct);
    }

    public async Task<GeneratedEmailPreviewDto> GetMySlipEmailPreviewAsync(int scheduleId, CancellationToken ct)
    {
        var ownEmpId = await TryResolveOwnEmployeeIdAsync(ct)
            ?? throw new NotFoundException("No employee profile is linked to your account yet.");

        var row = await db.MonthlyPayrollSchedules
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(p => p.Office)
            .Include(p => p.Employee)
            .FirstOrDefaultAsync(p => !p.IsDeleted && p.PayrollScheduleId == scheduleId && p.EmployeeId == ownEmpId && p.SlipGenerated, ct)
            ?? throw new NotFoundException("Generated salary slip not found for your account.");

        var attachmentName = $"Salary-Statement-{row.PayYear}-{row.PayMonth:D2}-{row.Employee.EmployeeCode}.pdf";
        var (subject, body) = BuildPayrollEmail(row, attachmentName);

        return new GeneratedEmailPreviewDto(
            row.PayrollScheduleId,
            row.Employee.OfficialEmail,
            subject,
            body,
            row.EmailGeneratedAtUtc ?? row.SlipGeneratedAtUtc ?? DateTime.UtcNow,
            attachmentName);
    }
}
