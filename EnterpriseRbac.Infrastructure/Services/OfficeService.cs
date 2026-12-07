using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Offices;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Domain.Exceptions;
using EnterpriseRbac.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseRbac.Infrastructure.Services;

public sealed class OfficeService(AppDbContext db, IOfficeContext officeContext) : IOfficeService
{
    public async Task<IReadOnlyList<OfficeDto>> GetAllAsync(CancellationToken ct)
    {
        var query = db.Offices.AsNoTracking();
        if (!officeContext.IsSuperAdmin)
            query = query.Where(o => o.OfficeId == officeContext.UserOfficeId);

        return await query
            .OrderByDescending(o => o.IsHeadOffice)
            .ThenBy(o => o.OfficeName)
            .Select(o => new OfficeDto(
                o.OfficeId, o.OfficeCode, o.OfficeName, o.City, o.Country,
                o.Address, o.Phone, o.Email, o.TimeZone, o.CurrencyCode,
                o.IsHeadOffice, o.IsActive, o.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<PagedResult<OfficeDto>> GetPagedAsync(int page, int pageSize, string? search, bool? isActive, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Offices.AsNoTracking();
        if (!officeContext.IsSuperAdmin)
            query = query.Where(o => o.OfficeId == officeContext.UserOfficeId);

        if (isActive.HasValue)
            query = query.Where(o => o.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(o =>
                o.OfficeCode.ToLower().Contains(term) ||
                o.OfficeName.ToLower().Contains(term) ||
                o.City.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(o => o.IsHeadOffice)
            .ThenBy(o => o.OfficeName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OfficeDto(
                o.OfficeId, o.OfficeCode, o.OfficeName, o.City, o.Country,
                o.Address, o.Phone, o.Email, o.TimeZone, o.CurrencyCode,
                o.IsHeadOffice, o.IsActive, o.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<OfficeDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<OfficeDto> GetByIdAsync(int officeId, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin && officeId != officeContext.UserOfficeId)
            throw new ForbiddenException("You cannot access another office.");

        var o = await db.Offices.AsNoTracking().FirstOrDefaultAsync(x => x.OfficeId == officeId, ct)
            ?? throw new NotFoundException($"Office {officeId} not found.");

        return new OfficeDto(
            o.OfficeId, o.OfficeCode, o.OfficeName, o.City, o.Country,
            o.Address, o.Phone, o.Email, o.TimeZone, o.CurrencyCode,
            o.IsHeadOffice, o.IsActive, o.CreatedAt);
    }

    public async Task<OfficeDto> CreateAsync(CreateOfficeRequest request, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can create offices.");

        var code = request.OfficeCode.Trim().ToUpperInvariant();
        if (await db.Offices.IgnoreQueryFilters().AnyAsync(o => o.OfficeCode == code, ct))
            throw new ConflictException($"Office code '{code}' already exists.");

        var office = new Office
        {
            OfficeCode = code,
            OfficeName = request.OfficeName.Trim(),
            City = request.City.Trim(),
            Country = request.Country.Trim(),
            Address = request.Address.Trim(),
            Phone = request.Phone?.Trim(),
            Email = request.Email?.Trim(),
            TimeZone = request.TimeZone.Trim(),
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            IsHeadOffice = request.IsHeadOffice,
            IsActive = true
        };

        db.Offices.Add(office);
        await db.SaveChangesAsync(ct);

        // Initialize default Departments, Designations, and RolePagePermissions for the new office
        await InitializeOfficeDefaultsAsync(office.OfficeId, ct);

        return new OfficeDto(
            office.OfficeId, office.OfficeCode, office.OfficeName, office.City, office.Country,
            office.Address, office.Phone, office.Email, office.TimeZone, office.CurrencyCode,
            office.IsHeadOffice, office.IsActive, office.CreatedAt);
    }

    public async Task<OfficeDto> UpdateAsync(int officeId, UpdateOfficeRequest request, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can update offices.");

        var office = await db.Offices.FirstOrDefaultAsync(x => x.OfficeId == officeId, ct)
            ?? throw new NotFoundException($"Office {officeId} not found.");

        office.OfficeName = request.OfficeName.Trim();
        office.City = request.City.Trim();
        office.Country = request.Country.Trim();
        office.Address = request.Address.Trim();
        office.Phone = request.Phone?.Trim();
        office.Email = request.Email?.Trim();
        office.TimeZone = request.TimeZone.Trim();
        office.CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
        office.IsHeadOffice = request.IsHeadOffice;
        office.IsActive = request.IsActive;

        await db.SaveChangesAsync(ct);

        return new OfficeDto(
            office.OfficeId, office.OfficeCode, office.OfficeName, office.City, office.Country,
            office.Address, office.Phone, office.Email, office.TimeZone, office.CurrencyCode,
            office.IsHeadOffice, office.IsActive, office.CreatedAt);
    }

    public async Task<OfficeDto> SetActiveStatusAsync(int officeId, bool isActive, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can change office active status.");

        var office = await db.Offices.FirstOrDefaultAsync(x => x.OfficeId == officeId, ct)
            ?? throw new NotFoundException($"Office {officeId} not found.");

        if (office.IsHeadOffice && !isActive)
            throw new DomainValidationException("The Head Office cannot be deactivated.");

        office.IsActive = isActive;
        await db.SaveChangesAsync(ct);

        return new OfficeDto(
            office.OfficeId, office.OfficeCode, office.OfficeName, office.City, office.Country,
            office.Address, office.Phone, office.Email, office.TimeZone, office.CurrencyCode,
            office.IsHeadOffice, office.IsActive, office.CreatedAt);
    }

    public async Task DeleteAsync(int officeId, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can delete offices.");

        var office = await db.Offices.FirstOrDefaultAsync(x => x.OfficeId == officeId, ct)
            ?? throw new NotFoundException($"Office {officeId} not found.");

        if (office.IsHeadOffice)
            throw new DomainValidationException("The Head Office cannot be deleted.");

        var hasEmployees = await db.Employees.IgnoreQueryFilters().AnyAsync(e => !e.IsDeleted && e.OfficeId == officeId, ct);
        if (hasEmployees)
            throw new ConflictException("Cannot delete an office that has active employees.");

        var hasUsers = await db.Users.IgnoreQueryFilters().AnyAsync(u => !u.IsDeleted && u.OfficeId == officeId, ct);
        if (hasUsers)
            throw new ConflictException("Cannot delete an office that has active users.");

        office.IsDeleted = true;
        office.IsActive = false;
        await db.SaveChangesAsync(ct);
    }

    private async Task InitializeOfficeDefaultsAsync(int officeId, CancellationToken ct)
    {
        db.Departments.AddRange(
            new Department { OfficeId = officeId, DepartmentCode = "HR", DepartmentName = "Human Resources", Description = "People operations and talent management" },
            new Department { OfficeId = officeId, DepartmentCode = "ENG", DepartmentName = "Engineering", Description = "Software architecture and product engineering" },
            new Department { OfficeId = officeId, DepartmentCode = "FIN", DepartmentName = "Finance & Accounts", Description = "Payroll and compliance" }
        );

        db.Designations.AddRange(
            new Designation { OfficeId = officeId, DesignationCode = "DIR", DesignationName = "Director", LevelRank = 5 },
            new Designation { OfficeId = officeId, DesignationCode = "HRM", DesignationName = "HR Manager", LevelRank = 4 },
            new Designation { OfficeId = officeId, DesignationCode = "SSE", DesignationName = "Senior Software Engineer", LevelRank = 3 },
            new Designation { OfficeId = officeId, DesignationCode = "SE", DesignationName = "Software Engineer", LevelRank = 2 }
        );

        var pages = await db.Pages.AsNoTracking().Where(p => p.IsActive).ToListAsync(ct);
        var adminKeys = new HashSet<string>
        {
            "dashboard", "hr", "hr.employees", "hr.employees.onboarding", "hr.employees.salary",
            "hr.departments", "hr.designations", "self_service", "admin", "admin.users", "admin.audit"
        };

        foreach (var page in pages)
        {
            db.RolePagePermissions.Add(new RolePagePermission
            {
                OfficeId = officeId,
                RoleId = 2,
                PageId = page.PageId,
                CanView = adminKeys.Contains(page.PageKey),
                CanCreate = page.PageKey is "hr.employees" or "hr.employees.onboarding" or "hr.departments" or "hr.designations" or "admin.users",
                CanEdit = page.PageKey is "hr.employees" or "hr.employees.salary" or "hr.departments" or "hr.designations" or "self_service" or "admin.users",
                CanDelete = page.PageKey is "hr.employees" or "hr.departments" or "hr.designations",
                CanExport = page.PageKey is "hr.employees" or "hr.employees.salary" or "admin.audit"
            });

            db.RolePagePermissions.Add(new RolePagePermission
            {
                OfficeId = officeId,
                RoleId = 3,
                PageId = page.PageId,
                CanView = page.PageKey is "dashboard" or "self_service",
                CanCreate = false,
                CanEdit = page.PageKey == "self_service",
                CanDelete = false,
                CanExport = false
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
