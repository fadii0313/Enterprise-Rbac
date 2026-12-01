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
    public async Task<IReadOnlyList<PayrollScheduleDto>> GetSchedulesAsync(
        int year, int month, int? employeeId, bool? slipGenerated, bool? emailGenerated, CancellationToken ct)
    {
        var query = db.MonthlyPayrollSchedules
            .AsNoTracking()
            .Include(p => p.Office)
            .Include(p => p.Employee)
            .ThenInclude(e => e.Department)
            .Where(p => p.PayYear == year && p.PayMonth == month);

        if (employeeId.HasValue)
            query = query.Where(p => p.EmployeeId == employeeId.Value);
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
                p.PaymentStatus))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PayrollScheduleDto>> GetHistoryAsync(int? employeeId, CancellationToken ct)
    {
        var query = db.MonthlyPayrollSchedules
            .AsNoTracking()
            .Include(p => p.Office)
            .Include(p => p.Employee).ThenInclude(e => e.Department)
            .AsQueryable();

        if (employeeId.HasValue)
            query = query.Where(p => p.EmployeeId == employeeId.Value);

        return await query
            .OrderByDescending(p => p.PayYear)
            .ThenByDescending(p => p.PayMonth)
            .ThenBy(p => p.Employee.EmployeeCode)
            .Take(200)
            .Select(p => new PayrollScheduleDto(
                p.PayrollScheduleId, p.OfficeId, p.Office.OfficeName, p.EmployeeId,
                p.Employee.EmployeeCode, p.Employee.FullName, p.Employee.OfficialEmail,
                p.Employee.Department.DepartmentName, p.PayYear, p.PayMonth,
                p.BasicSalary, p.Allowances, p.Bonus, p.Deductions,
                p.BasicSalary + p.Allowances + p.Bonus - p.Deductions,
                p.ScheduleScope, p.SlipGenerated, p.SlipGeneratedAtUtc, p.SlipNumber,
                p.EmailGenerated, p.EmailGeneratedAtUtc, p.EmailStatus, p.PaymentStatus))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetPayrollLogsAsync(CancellationToken ct)
    {
        var query = db.AuditLogs
            .AsNoTracking()
            .Where(a => a.EntityName == nameof(MonthlyPayrollSchedule));

        if (!officeContext.IsSuperAdmin)
            query = query.Where(a => a.OfficeId == officeContext.UserOfficeId);
        else if (officeContext.CurrentOfficeId.HasValue)
            query = query.Where(a => a.OfficeId == officeContext.CurrentOfficeId.Value);

        return await query
            .OrderByDescending(a => a.TimestampUtc)
            .Take(150)
            .Select(a => new AuditLogDto(
                a.AuditLogId, a.OfficeId, a.UserId, a.UserEmail, a.Action,
                a.EntityName, a.EntityId, a.OldValues, a.NewValues, a.IpAddress, a.TimestampUtc))
            .ToListAsync(ct);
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

        var existingEmpIds = await db.MonthlyPayrollSchedules
            .Where(p => p.PayYear == request.PayYear && p.PayMonth == request.PayMonth)
            .Select(p => p.EmployeeId)
            .ToListAsync(ct);
        var existingSet = existingEmpIds.ToHashSet();

        foreach (var emp in employees)
        {
            if (emp.BasicSalary + emp.Allowances + request.Bonus < request.Deductions)
                throw new DomainValidationException($"Deductions exceed gross pay for {emp.FullName} ({emp.EmployeeCode}).");

            if (existingSet.Contains(emp.EmployeeId))
                continue;

            db.MonthlyPayrollSchedules.Add(new MonthlyPayrollSchedule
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
            });
        }

        await db.SaveChangesAsync(ct);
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

            Regards,
            Payroll Administration
            """;

        return new GeneratedEmailPreviewDto(
            row.PayrollScheduleId,
            row.Employee.OfficialEmail,
            subject,
            body,
            row.EmailGeneratedAtUtc ?? now);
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
}
