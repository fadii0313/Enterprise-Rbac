using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Organization;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Domain.Exceptions;
using EnterpriseRbac.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseRbac.Infrastructure.Services;

public sealed class DepartmentService(AppDbContext db, IOfficeContext officeContext) : IDepartmentService
{
    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct)
    {
        return await db.Departments
            .AsNoTracking()
            .Include(d => d.Office)
            .OrderBy(d => d.Office.OfficeName)
            .ThenBy(d => d.DepartmentName)
            .Select(d => new DepartmentDto(d.DepartmentId, d.OfficeId, d.Office.OfficeName, d.DepartmentCode, d.DepartmentName, d.Description, d.IsActive))
            .ToListAsync(ct);
    }

    public async Task<PagedResult<DepartmentDto>> GetPagedAsync(int page, int pageSize, string? search, bool? isActive, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Departments.AsNoTracking().Include(d => d.Office).AsQueryable();
        if (isActive.HasValue)
            query = query.Where(d => d.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(d =>
                d.DepartmentCode.ToLower().Contains(term) ||
                d.DepartmentName.ToLower().Contains(term) ||
                d.Office.OfficeName.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(d => d.Office.OfficeName)
            .ThenBy(d => d.DepartmentName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new DepartmentDto(d.DepartmentId, d.OfficeId, d.Office.OfficeName, d.DepartmentCode, d.DepartmentName, d.Description, d.IsActive))
            .ToListAsync(ct);

        return new PagedResult<DepartmentDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<DepartmentDto> GetByIdAsync(int id, CancellationToken ct)
    {
        var d = await db.Departments.AsNoTracking().Include(x => x.Office)
            .FirstOrDefaultAsync(x => x.DepartmentId == id, ct)
            ?? throw new NotFoundException($"Department {id} not found.");

        return new DepartmentDto(d.DepartmentId, d.OfficeId, d.Office.OfficeName, d.DepartmentCode, d.DepartmentName, d.Description, d.IsActive);
    }

    public async Task<DepartmentDto> CreateAsync(CreateDepartmentRequest request, CancellationToken ct)
    {
        var targetOfficeId = ResolveTargetOfficeId(request.OfficeId);
        var code = request.DepartmentCode.Trim().ToUpperInvariant();

        if (await db.Departments.IgnoreQueryFilters().AnyAsync(d => !d.IsDeleted && d.OfficeId == targetOfficeId && d.DepartmentCode == code, ct))
            throw new ConflictException($"Department code '{code}' already exists in this office.");

        var entity = new Department
        {
            OfficeId = targetOfficeId,
            DepartmentCode = code,
            DepartmentName = request.DepartmentName.Trim(),
            Description = request.Description?.Trim(),
            IsActive = true
        };

        db.Departments.Add(entity);
        await db.SaveChangesAsync(ct);

        var office = await db.Offices.AsNoTracking().FirstAsync(o => o.OfficeId == targetOfficeId, ct);
        return new DepartmentDto(entity.DepartmentId, entity.OfficeId, office.OfficeName, entity.DepartmentCode, entity.DepartmentName, entity.Description, entity.IsActive);
    }

    public async Task<DepartmentDto> UpdateAsync(int id, UpdateDepartmentRequest request, CancellationToken ct)
    {
        var entity = await db.Departments.Include(d => d.Office).FirstOrDefaultAsync(d => d.DepartmentId == id, ct)
            ?? throw new NotFoundException($"Department {id} not found.");

        entity.DepartmentName = request.DepartmentName.Trim();
        entity.Description = request.Description?.Trim();
        entity.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);

        return new DepartmentDto(entity.DepartmentId, entity.OfficeId, entity.Office.OfficeName, entity.DepartmentCode, entity.DepartmentName, entity.Description, entity.IsActive);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var entity = await db.Departments.FirstOrDefaultAsync(d => d.DepartmentId == id, ct)
            ?? throw new NotFoundException($"Department {id} not found.");

        if (await db.Employees.AnyAsync(e => e.DepartmentId == id, ct))
            throw new ConflictException("Cannot delete department with active employees.");

        entity.IsDeleted = true;
        await db.SaveChangesAsync(ct);
    }

    private int ResolveTargetOfficeId(int? requestedOfficeId)
    {
        if (officeContext.IsSuperAdmin)
            return requestedOfficeId ?? officeContext.CurrentOfficeId ?? officeContext.UserOfficeId;
        return officeContext.UserOfficeId;
    }
}

public sealed class DesignationService(AppDbContext db, IOfficeContext officeContext) : IDesignationService
{
    public async Task<IReadOnlyList<DesignationDto>> GetAllAsync(CancellationToken ct)
    {
        return await db.Designations
            .AsNoTracking()
            .Include(d => d.Office)
            .OrderBy(d => d.Office.OfficeName)
            .ThenByDescending(d => d.LevelRank)
            .Select(d => new DesignationDto(d.DesignationId, d.OfficeId, d.Office.OfficeName, d.DesignationCode, d.DesignationName, d.LevelRank, d.IsActive))
            .ToListAsync(ct);
    }

    public async Task<PagedResult<DesignationDto>> GetPagedAsync(int page, int pageSize, string? search, bool? isActive, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Designations.AsNoTracking().Include(d => d.Office).AsQueryable();
        if (isActive.HasValue)
            query = query.Where(d => d.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(d =>
                d.DesignationCode.ToLower().Contains(term) ||
                d.DesignationName.ToLower().Contains(term) ||
                d.Office.OfficeName.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(d => d.Office.OfficeName)
            .ThenByDescending(d => d.LevelRank)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new DesignationDto(d.DesignationId, d.OfficeId, d.Office.OfficeName, d.DesignationCode, d.DesignationName, d.LevelRank, d.IsActive))
            .ToListAsync(ct);

        return new PagedResult<DesignationDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<DesignationDto> GetByIdAsync(int id, CancellationToken ct)
    {
        var d = await db.Designations.AsNoTracking().Include(x => x.Office)
            .FirstOrDefaultAsync(x => x.DesignationId == id, ct)
            ?? throw new NotFoundException($"Designation {id} not found.");

        return new DesignationDto(d.DesignationId, d.OfficeId, d.Office.OfficeName, d.DesignationCode, d.DesignationName, d.LevelRank, d.IsActive);
    }

    public async Task<DesignationDto> CreateAsync(CreateDesignationRequest request, CancellationToken ct)
    {
        var targetOfficeId = officeContext.IsSuperAdmin
            ? (request.OfficeId ?? officeContext.CurrentOfficeId ?? officeContext.UserOfficeId)
            : officeContext.UserOfficeId;

        var code = request.DesignationCode.Trim().ToUpperInvariant();
        if (await db.Designations.IgnoreQueryFilters().AnyAsync(d => !d.IsDeleted && d.OfficeId == targetOfficeId && d.DesignationCode == code, ct))
            throw new ConflictException($"Designation code '{code}' already exists in this office.");

        var entity = new Designation
        {
            OfficeId = targetOfficeId,
            DesignationCode = code,
            DesignationName = request.DesignationName.Trim(),
            LevelRank = request.LevelRank,
            IsActive = true
        };

        db.Designations.Add(entity);
        await db.SaveChangesAsync(ct);

        var office = await db.Offices.AsNoTracking().FirstAsync(o => o.OfficeId == targetOfficeId, ct);
        return new DesignationDto(entity.DesignationId, entity.OfficeId, office.OfficeName, entity.DesignationCode, entity.DesignationName, entity.LevelRank, entity.IsActive);
    }

    public async Task<DesignationDto> UpdateAsync(int id, UpdateDesignationRequest request, CancellationToken ct)
    {
        var entity = await db.Designations.Include(d => d.Office).FirstOrDefaultAsync(d => d.DesignationId == id, ct)
            ?? throw new NotFoundException($"Designation {id} not found.");

        entity.DesignationName = request.DesignationName.Trim();
        entity.LevelRank = request.LevelRank;
        entity.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);

        return new DesignationDto(entity.DesignationId, entity.OfficeId, entity.Office.OfficeName, entity.DesignationCode, entity.DesignationName, entity.LevelRank, entity.IsActive);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var entity = await db.Designations.FirstOrDefaultAsync(d => d.DesignationId == id, ct)
            ?? throw new NotFoundException($"Designation {id} not found.");

        if (await db.Employees.AnyAsync(e => e.DesignationId == id, ct))
            throw new ConflictException("Cannot delete designation assigned to active employees.");

        entity.IsDeleted = true;
        await db.SaveChangesAsync(ct);
    }
}
