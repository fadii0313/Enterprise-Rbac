using System.Text;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Employees;
using EnterpriseRbac.Application.Helpers;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Domain.Enums;
using EnterpriseRbac.Domain.Exceptions;
using EnterpriseRbac.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseRbac.Infrastructure.Services;

public sealed class EmployeeService(AppDbContext db, IOfficeContext officeContext) : IEmployeeService
{
    public async Task<PagedResult<EmployeeListItemDto>> GetPagedAsync(
        int page, int pageSize, string? search, int? departmentId, string? status, CancellationToken ct)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = db.Employees
            .AsNoTracking()
            .Include(e => e.Office)
            .Include(e => e.Department)
            .Include(e => e.Designation)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(e =>
                e.FullName.ToLower().Contains(term) ||
                e.EmployeeCode.ToLower().Contains(term) ||
                e.OfficialEmail.ToLower().Contains(term) ||
                e.PhoneNumber.Contains(term));
        }

        if (departmentId.HasValue)
            query = query.Where(e => e.DepartmentId == departmentId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(e => e.EmploymentStatus == status.Trim());

        var total = await query.CountAsync(ct);
        var unmasked = officeContext.IsSuperAdmin;

        var rows = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new
            {
                e.EmployeeId,
                e.OfficeId,
                OfficeName = e.Office.OfficeName,
                e.EmployeeCode,
                e.FullName,
                e.CNIC,
                e.OfficialEmail,
                e.PhoneNumber,
                DepartmentName = e.Department.DepartmentName,
                DesignationName = e.Designation.DesignationName,
                e.EmploymentType,
                e.EmploymentStatus,
                e.JoiningDate,
                e.GrossSalary
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new EmployeeListItemDto(
            r.EmployeeId, r.OfficeId, r.OfficeName, r.EmployeeCode, r.FullName,
            FieldMaskingHelper.MaskCnic(r.CNIC, unmasked),
            r.OfficialEmail, r.PhoneNumber, r.DepartmentName, r.DesignationName,
            r.EmploymentType, r.EmploymentStatus, r.JoiningDate, r.GrossSalary
        )).ToList();

        return new PagedResult<EmployeeListItemDto>
        {
            Items = items,
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<EmployeeDetailDto> GetByIdAsync(int id, CancellationToken ct)
    {
        var e = await db.Employees
            .AsNoTracking()
            .Include(x => x.Office)
            .Include(x => x.Department)
            .Include(x => x.Designation)
            .Include(x => x.ReportingManager)
            .FirstOrDefaultAsync(x => x.EmployeeId == id, ct)
            ?? throw new NotFoundException($"Employee {id} not found.");

        // Anti-IDOR explicit check
        if (!officeContext.IsSuperAdmin && e.OfficeId != officeContext.UserOfficeId)
            throw new ForbiddenException("Cross-office access is prohibited.");

        return MapDetail(e, unmasked: officeContext.IsSuperAdmin);
    }

    public async Task<EmployeeDetailDto> GetMyProfileAsync(CancellationToken ct)
    {
        var e = await db.Employees
            .AsNoTracking()
            .Include(x => x.Office)
            .Include(x => x.Department)
            .Include(x => x.Designation)
            .Include(x => x.ReportingManager)
            .FirstOrDefaultAsync(x => x.UserId == officeContext.CurrentUserId, ct)
            ?? throw new NotFoundException("No employee profile is linked to your user account.");

        return MapDetail(e, unmasked: officeContext.IsSuperAdmin);
    }

    public async Task<EmployeeDetailDto> CreateAsync(CreateEmployeeRequest request, CancellationToken ct)
    {
        var targetOfficeId = officeContext.IsSuperAdmin
            ? (request.OfficeId ?? officeContext.CurrentOfficeId ?? officeContext.UserOfficeId)
            : officeContext.UserOfficeId;

        var code = request.EmployeeCode.Trim().ToUpperInvariant();
        var officialEmail = request.OfficialEmail.Trim().ToLowerInvariant();

        if (await db.Employees.IgnoreQueryFilters().AnyAsync(x => !x.IsDeleted && x.OfficeId == targetOfficeId && x.EmployeeCode == code, ct))
            throw new ConflictException($"Employee code '{code}' already exists in this office.");

        if (await db.Employees.IgnoreQueryFilters().AnyAsync(x => !x.IsDeleted && x.CNIC == request.CNIC.Trim(), ct))
            throw new ConflictException($"CNIC '{request.CNIC}' is already registered.");

        if (await db.Employees.IgnoreQueryFilters().AnyAsync(x => !x.IsDeleted && x.OfficialEmail.ToLower() == officialEmail, ct))
            throw new ConflictException($"Official email '{officialEmail}' is already registered.");

        // Validate Department & Designation belong to targetOfficeId
        var deptValid = await db.Departments.IgnoreQueryFilters()
            .AnyAsync(d => !d.IsDeleted && d.DepartmentId == request.DepartmentId && d.OfficeId == targetOfficeId, ct);
        if (!deptValid)
            throw new DomainValidationException("Department does not belong to the selected office.");

        var desigValid = await db.Designations.IgnoreQueryFilters()
            .AnyAsync(d => !d.IsDeleted && d.DesignationId == request.DesignationId && d.OfficeId == targetOfficeId, ct);
        if (!desigValid)
            throw new DomainValidationException("Designation does not belong to the selected office.");

        int? linkedUserId = null;
        if (request.CreateUserAccount)
        {
            if (await db.Users.IgnoreQueryFilters().AnyAsync(u => !u.IsDeleted && u.Email.ToLower() == officialEmail, ct))
                throw new ConflictException($"A user account with email '{officialEmail}' already exists.");

            var user = new User
            {
                OfficeId = targetOfficeId,
                RoleId = (int)RoleType.Employee,
                Email = officialEmail,
                FullName = request.FullName.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(
                    string.IsNullOrWhiteSpace(request.InitialPassword) ? "Employee@123!" : request.InitialPassword),
                IsActive = true
            };
            db.Users.Add(user);
            await db.SaveChangesAsync(ct);
            linkedUserId = user.UserId;
        }

        var entity = new Employee
        {
            OfficeId = targetOfficeId,
            EmployeeCode = code,
            FullName = request.FullName.Trim(),
            FatherOrSpouseName = request.FatherOrSpouseName.Trim(),
            CNIC = request.CNIC.Trim(),
            DateOfBirth = request.DateOfBirth,
            Gender = request.Gender.Trim(),
            MaritalStatus = request.MaritalStatus.Trim(),
            BloodGroup = request.BloodGroup?.Trim(),
            ProfilePhotoUrl = request.ProfilePhotoUrl?.Trim(),
            PersonalEmail = request.PersonalEmail?.Trim(),
            OfficialEmail = officialEmail,
            PhoneNumber = request.PhoneNumber.Trim(),
            EmergencyContactName = request.EmergencyContactName.Trim(),
            EmergencyContactPhone = request.EmergencyContactPhone.Trim(),
            CurrentAddress = request.CurrentAddress.Trim(),
            PermanentAddress = request.PermanentAddress.Trim(),
            City = request.City.Trim(),
            Country = request.Country.Trim(),
            DepartmentId = request.DepartmentId,
            DesignationId = request.DesignationId,
            ReportingManagerId = request.ReportingManagerId,
            EmploymentType = request.EmploymentType.Trim(),
            JoiningDate = request.JoiningDate,
            ProbationEndDate = request.ProbationEndDate,
            EmploymentStatus = request.EmploymentStatus.Trim(),
            BankName = request.BankName.Trim(),
            BankBranchCode = request.BankBranchCode?.Trim(),
            BankAccountTitle = request.BankAccountTitle.Trim(),
            BankAccountNumber = request.BankAccountNumber.Trim(),
            BasicSalary = request.BasicSalary,
            Allowances = request.Allowances,
            TaxStatus = request.TaxStatus.Trim(),
            NTN = request.NTN?.Trim(),
            UserId = linkedUserId
        };

        db.Employees.Add(entity);
        await db.SaveChangesAsync(ct);

        return await GetByIdAsync(entity.EmployeeId, ct);
    }

    public async Task<EmployeeDetailDto> UpdateAsync(int id, UpdateEmployeeRequest request, CancellationToken ct)
    {
        var e = await db.Employees.FirstOrDefaultAsync(x => x.EmployeeId == id, ct)
            ?? throw new NotFoundException($"Employee {id} not found.");

        if (!officeContext.IsSuperAdmin && e.OfficeId != officeContext.UserOfficeId)
            throw new ForbiddenException("Cross-office access is prohibited.");

        var deptValid = await db.Departments.IgnoreQueryFilters()
            .AnyAsync(d => !d.IsDeleted && d.DepartmentId == request.DepartmentId && d.OfficeId == e.OfficeId, ct);
        if (!deptValid)
            throw new DomainValidationException("Department does not belong to the employee's office.");

        var desigValid = await db.Designations.IgnoreQueryFilters()
            .AnyAsync(d => !d.IsDeleted && d.DesignationId == request.DesignationId && d.OfficeId == e.OfficeId, ct);
        if (!desigValid)
            throw new DomainValidationException("Designation does not belong to the employee's office.");

        e.FullName = request.FullName.Trim();
        e.FatherOrSpouseName = request.FatherOrSpouseName.Trim();
        e.CNIC = request.CNIC.Trim();
        e.DateOfBirth = request.DateOfBirth;
        e.Gender = request.Gender.Trim();
        e.MaritalStatus = request.MaritalStatus.Trim();
        e.BloodGroup = request.BloodGroup?.Trim();
        e.ProfilePhotoUrl = request.ProfilePhotoUrl?.Trim();
        e.PersonalEmail = request.PersonalEmail?.Trim();
        e.OfficialEmail = request.OfficialEmail.Trim().ToLowerInvariant();
        e.PhoneNumber = request.PhoneNumber.Trim();
        e.EmergencyContactName = request.EmergencyContactName.Trim();
        e.EmergencyContactPhone = request.EmergencyContactPhone.Trim();
        e.CurrentAddress = request.CurrentAddress.Trim();
        e.PermanentAddress = request.PermanentAddress.Trim();
        e.City = request.City.Trim();
        e.Country = request.Country.Trim();
        e.DepartmentId = request.DepartmentId;
        e.DesignationId = request.DesignationId;
        e.ReportingManagerId = request.ReportingManagerId;
        e.EmploymentType = request.EmploymentType.Trim();
        e.JoiningDate = request.JoiningDate;
        e.ProbationEndDate = request.ProbationEndDate;
        e.EmploymentStatus = request.EmploymentStatus.Trim();
        e.BankName = request.BankName.Trim();
        e.BankBranchCode = request.BankBranchCode?.Trim();
        e.BankAccountTitle = request.BankAccountTitle.Trim();
        e.BankAccountNumber = request.BankAccountNumber.Trim();
        e.BasicSalary = request.BasicSalary;
        e.Allowances = request.Allowances;
        e.TaxStatus = request.TaxStatus.Trim();
        e.NTN = request.NTN?.Trim();

        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(e.EmployeeId, ct);
    }

    public async Task<EmployeeDetailDto> UpdateOwnProfileAsync(UpdateOwnProfileRequest request, CancellationToken ct)
    {
        var e = await db.Employees.FirstOrDefaultAsync(x => x.UserId == officeContext.CurrentUserId, ct)
            ?? throw new NotFoundException("No employee profile is linked to your user account.");

        e.PhoneNumber = request.PhoneNumber.Trim();
        e.CurrentAddress = request.CurrentAddress.Trim();
        await db.SaveChangesAsync(ct);

        return await GetMyProfileAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var e = await db.Employees.FirstOrDefaultAsync(x => x.EmployeeId == id, ct)
            ?? throw new NotFoundException($"Employee {id} not found.");

        if (!officeContext.IsSuperAdmin && e.OfficeId != officeContext.UserOfficeId)
            throw new ForbiddenException("Cross-office access is prohibited.");

        e.IsDeleted = true;
        e.EmploymentStatus = "Terminated";
        await db.SaveChangesAsync(ct);
    }

    public async Task<byte[]> ExportCsvAsync(string? search, int? departmentId, string? status, CancellationToken ct)
    {
        var paged = await GetPagedAsync(1, 5000, search, departmentId, status, ct);
        var sb = new StringBuilder();
        sb.AppendLine("EmployeeCode,FullName,Office,Department,Designation,OfficialEmail,PhoneNumber,CNIC,EmploymentType,Status,JoiningDate,GrossSalary");
        foreach (var row in paged.Items)
        {
            sb.AppendLine(string.Join(",",
                Csv(row.EmployeeCode), Csv(row.FullName), Csv(row.OfficeName), Csv(row.DepartmentName),
                Csv(row.DesignationName), Csv(row.OfficialEmail), Csv(row.PhoneNumber), Csv(row.MaskedCnic),
                Csv(row.EmploymentType), Csv(row.EmploymentStatus), row.JoiningDate.ToString("yyyy-MM-dd"), row.GrossSalary));
        }
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";

    private static EmployeeDetailDto MapDetail(Employee e, bool unmasked) => new(
        e.EmployeeId, e.OfficeId, e.Office.OfficeName, e.EmployeeCode, e.FullName, e.FatherOrSpouseName,
        FieldMaskingHelper.MaskCnic(e.CNIC, unmasked),
        e.DateOfBirth, e.Gender, e.MaritalStatus, e.BloodGroup, e.ProfilePhotoUrl,
        e.PersonalEmail, e.OfficialEmail, e.PhoneNumber, e.EmergencyContactName, e.EmergencyContactPhone,
        e.CurrentAddress, e.PermanentAddress, e.City, e.Country,
        e.DepartmentId, e.Department.DepartmentName, e.DesignationId, e.Designation.DesignationName,
        e.ReportingManagerId, e.ReportingManager?.FullName, e.EmploymentType, e.JoiningDate, e.ProbationEndDate,
        e.EmploymentStatus, e.BankName, e.BankBranchCode, e.BankAccountTitle,
        FieldMaskingHelper.MaskBankAccount(e.BankAccountNumber, unmasked),
        e.BasicSalary, e.Allowances, e.GrossSalary, e.TaxStatus, e.NTN, e.UserId, !unmasked, e.CreatedAt
    );
}
