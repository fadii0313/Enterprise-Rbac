using EnterpriseRbac.Application.DTOs.Attendance;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Domain.Exceptions;
using EnterpriseRbac.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseRbac.Infrastructure.Services;

public sealed class AttendanceService(AppDbContext db, IOfficeContext officeContext) : IAttendanceService
{
    private static readonly string[] ValidStatuses = ["Present", "Absent", "Late", "Leave", "Half-Day"];

    private async Task<Employee> ResolveCurrentEmployeeAsync(CancellationToken ct)
    {
        var userId = officeContext.CurrentUserId;
        var emp = await db.Employees
            .IgnoreQueryFilters()
            .Include(e => e.Office)
            .Include(e => e.Department)
            .FirstOrDefaultAsync(e => !e.IsDeleted && e.UserId == userId, ct);

        if (emp is not null) return emp;

        if (!string.IsNullOrWhiteSpace(officeContext.CurrentUserEmail))
        {
            var email = officeContext.CurrentUserEmail.Trim().ToLowerInvariant();
            emp = await db.Employees
                .IgnoreQueryFilters()
                .Include(e => e.Office)
                .Include(e => e.Department)
                .FirstOrDefaultAsync(e => !e.IsDeleted && e.OfficialEmail.ToLower() == email, ct);
        }

        return emp ?? throw new NotFoundException("No employee profile is linked to your account yet.");
    }

    public async Task<PagedResult<AttendanceDto>> GetMyAttendancePagedAsync(int year, int month, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var emp = await ResolveCurrentEmployeeAsync(ct);
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);

        var query = db.AttendanceRecords
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(a => a.Office)
            .Include(a => a.Employee).ThenInclude(e => e.Department)
            .Where(a => !a.IsDeleted && a.EmployeeId == emp.EmployeeId && a.AttendanceDate >= start && a.AttendanceDate <= end);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.AttendanceDate)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => ToDto(a))
            .ToListAsync(ct);

        return new PagedResult<AttendanceDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<PagedResult<AttendanceDto>> GetOfficeAttendancePagedAsync(
        DateOnly? date, int? employeeId, string? status, int page, int pageSize, CancellationToken ct)
    {
        if (officeContext.IsEmployee)
            throw new ForbiddenException("Employees can only view their own attendance.");

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.AttendanceRecords
            .AsNoTracking()
            .Include(a => a.Office)
            .Include(a => a.Employee).ThenInclude(e => e.Department)
            .AsQueryable();

        if (date.HasValue)
            query = query.Where(a => a.AttendanceDate == date.Value);
        if (employeeId.HasValue)
            query = query.Where(a => a.EmployeeId == employeeId.Value);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(a => a.Status == status.Trim());

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.AttendanceDate)
            .ThenBy(a => a.Employee.EmployeeCode)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => ToDto(a))
            .ToListAsync(ct);

        return new PagedResult<AttendanceDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<AttendanceDto> CheckInAsync(CheckInOutRequest request, CancellationToken ct)
    {
        var emp = await ResolveCurrentEmployeeAsync(ct);
        var nowUtc = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(nowUtc.AddHours(5)); // PKT (UTC+5)

        var existing = await db.AttendanceRecords
            .IgnoreQueryFilters()
            .Include(a => a.Office)
            .Include(a => a.Employee).ThenInclude(e => e.Department)
            .FirstOrDefaultAsync(a => !a.IsDeleted && a.EmployeeId == emp.EmployeeId && a.AttendanceDate == today, ct);

        if (existing is not null)
        {
            if (existing.CheckInUtc.HasValue)
                throw new ConflictException("You have already checked in for today.");
            existing.CheckInUtc = nowUtc;
            existing.Status = "Present";
            if (!string.IsNullOrWhiteSpace(request.Remarks)) existing.Remarks = request.Remarks.Trim();
            await db.SaveChangesAsync(ct);
            return ToDto(existing);
        }

        var localHour = nowUtc.AddHours(5).Hour;
        var status = localHour >= 10 ? "Late" : "Present";

        var record = new AttendanceRecord
        {
            OfficeId = emp.OfficeId,
            EmployeeId = emp.EmployeeId,
            AttendanceDate = today,
            CheckInUtc = nowUtc,
            Status = status,
            Remarks = request.Remarks?.Trim()
        };
        db.AttendanceRecords.Add(record);
        await db.SaveChangesAsync(ct);

        return new AttendanceDto(
            record.AttendanceId, emp.OfficeId, emp.Office.OfficeName, emp.EmployeeId,
            emp.EmployeeCode, emp.FullName, emp.Department.DepartmentName,
            record.AttendanceDate, record.CheckInUtc, record.CheckOutUtc, record.Status, record.Remarks);
    }

    public async Task<AttendanceDto> CheckOutAsync(CheckInOutRequest request, CancellationToken ct)
    {
        var emp = await ResolveCurrentEmployeeAsync(ct);
        var nowUtc = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(nowUtc.AddHours(5));

        var existing = await db.AttendanceRecords
            .IgnoreQueryFilters()
            .Include(a => a.Office)
            .Include(a => a.Employee).ThenInclude(e => e.Department)
            .FirstOrDefaultAsync(a => !a.IsDeleted && a.EmployeeId == emp.EmployeeId && a.AttendanceDate == today, ct)
            ?? throw new NotFoundException("Please check in first before checking out.");

        if (existing.CheckOutUtc.HasValue)
            throw new ConflictException("You have already checked out for today.");

        existing.CheckOutUtc = nowUtc;
        if (!string.IsNullOrWhiteSpace(request.Remarks))
            existing.Remarks = string.IsNullOrWhiteSpace(existing.Remarks)
                ? request.Remarks.Trim()
                : $"{existing.Remarks} | {request.Remarks.Trim()}";

        await db.SaveChangesAsync(ct);
        return ToDto(existing);
    }

    public async Task<AttendanceDto> MarkAttendanceAsync(MarkAttendanceRequest request, CancellationToken ct)
    {
        if (officeContext.IsEmployee)
            throw new ForbiddenException("Only Admin or SuperAdmin can mark attendance for other employees.");

        if (!ValidStatuses.Contains(request.Status))
            throw new DomainValidationException($"Invalid attendance status '{request.Status}'.");

        var emp = await db.Employees
            .Include(e => e.Office)
            .Include(e => e.Department)
            .FirstOrDefaultAsync(e => e.EmployeeId == request.EmployeeId, ct)
            ?? throw new NotFoundException($"Employee {request.EmployeeId} not found.");

        var existing = await db.AttendanceRecords
            .IgnoreQueryFilters()
            .Include(a => a.Office)
            .Include(a => a.Employee).ThenInclude(e => e.Department)
            .FirstOrDefaultAsync(a => !a.IsDeleted && a.EmployeeId == emp.EmployeeId && a.AttendanceDate == request.AttendanceDate, ct);

        if (existing is null)
        {
            existing = new AttendanceRecord
            {
                OfficeId = emp.OfficeId,
                EmployeeId = emp.EmployeeId,
                AttendanceDate = request.AttendanceDate,
                Status = request.Status,
                Remarks = request.Remarks?.Trim()
            };
            db.AttendanceRecords.Add(existing);
            await db.SaveChangesAsync(ct);
            return new AttendanceDto(
                existing.AttendanceId, emp.OfficeId, emp.Office.OfficeName, emp.EmployeeId,
                emp.EmployeeCode, emp.FullName, emp.Department.DepartmentName,
                existing.AttendanceDate, existing.CheckInUtc, existing.CheckOutUtc, existing.Status, existing.Remarks);
        }

        existing.Status = request.Status;
        existing.Remarks = request.Remarks?.Trim();
        await db.SaveChangesAsync(ct);
        return ToDto(existing);
    }

    private static AttendanceDto ToDto(AttendanceRecord a) => new(
        a.AttendanceId,
        a.OfficeId,
        a.Office.OfficeName,
        a.EmployeeId,
        a.Employee.EmployeeCode,
        a.Employee.FullName,
        a.Employee.Department.DepartmentName,
        a.AttendanceDate,
        a.CheckInUtc,
        a.CheckOutUtc,
        a.Status,
        a.Remarks);
}
