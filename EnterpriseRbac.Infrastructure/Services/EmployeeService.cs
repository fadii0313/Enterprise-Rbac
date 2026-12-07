using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Employees;
using EnterpriseRbac.Application.Helpers;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Domain.Enums;
using EnterpriseRbac.Domain.Exceptions;
using EnterpriseRbac.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EnterpriseRbac.Infrastructure.Services;

public sealed class EmployeeService(
    AppDbContext db,
    IOfficeContext officeContext,
    IEmailNotificationService? emailNotificationService = null,
    IConfiguration? configuration = null) : IEmployeeService
{
    private static string GenerateTempPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";
        var suffix = RandomNumberGenerator.GetString(chars, 6);
        return $"PPRA@{suffix}!";
    }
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
        var email = officeContext.CurrentUserEmail?.Trim().ToLowerInvariant();
        var e = await db.Employees
            .AsNoTracking()
            .Include(x => x.Office)
            .Include(x => x.Department)
            .Include(x => x.Designation)
            .Include(x => x.ReportingManager)
            .FirstOrDefaultAsync(x => x.UserId == officeContext.CurrentUserId || (email != null && x.OfficialEmail.ToLower() == email), ct)
            ?? throw new NotFoundException("No employee profile is linked to your user account.");

        return MapDetail(e, unmasked: true);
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
        string? generatedTempPassword = null;
        if (request.CreateUserAccount)
        {
            if (await db.Users.IgnoreQueryFilters().AnyAsync(u => !u.IsDeleted && u.Email.ToLower() == officialEmail, ct))
                throw new ConflictException($"A user account with email '{officialEmail}' already exists.");

            generatedTempPassword = string.IsNullOrWhiteSpace(request.InitialPassword)
                ? GenerateTempPassword()
                : request.InitialPassword.Trim();

            var autoActivate = !bool.TryParse(configuration?["OnboardingSettings:AutoActivateUserAccount"], out var act) || act;

            var user = new User
            {
                OfficeId = targetOfficeId,
                RoleId = (int)RoleType.Employee,
                Email = officialEmail,
                FullName = request.FullName.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(generatedTempPassword),
                SecurityStamp = Guid.NewGuid(),
                IsActive = autoActivate,
                MustChangePassword = true,
                CreationType = "Employee Onboarding"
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

        string? emailStatus = null;
        if (linkedUserId.HasValue && generatedTempPassword is not null && emailNotificationService is not null)
        {
            var emailLog = await emailNotificationService.SendOnboardingCredentialsAsync(
                targetOfficeId, linkedUserId.Value, entity.EmployeeId, entity.FullName,
                officialEmail, generatedTempPassword, entity.PersonalEmail, ct);
            emailStatus = emailLog.Status;
        }

        var detail = await GetByIdAsync(entity.EmployeeId, ct);
        return detail with
        {
            GeneratedTempPassword = generatedTempPassword,
            EmailDeliveryStatus = emailStatus
        };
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

    public Task<byte[]> GenerateExcelTemplateAsync(CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can download the employee import template.");

        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Employees");

        var headers = new[]
        {
            "OfficeCode", "EmployeeCode", "FullName", "FatherOrSpouseName", "CNIC",
            "DateOfBirth", "Gender", "MaritalStatus", "OfficialEmail", "PhoneNumber",
            "EmergencyContactName", "EmergencyContactPhone", "CurrentAddress", "PermanentAddress",
            "City", "Country", "DepartmentCode", "DesignationCode", "EmploymentType",
            "JoiningDate", "EmploymentStatus", "BankName", "BankBranchCode",
            "BankAccountTitle", "BankAccountNumber", "BasicSalary", "Allowances", "TaxStatus", "NTN"
        };

        var requiredCols = new HashSet<string>
        {
            "EmployeeCode", "FullName", "CNIC", "OfficialEmail", "PhoneNumber", "BankAccountNumber"
        };

        for (int i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            var isReq = requiredCols.Contains(headers[i]);
            cell.Value = isReq ? $"{headers[i]} *" : headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = isReq
                ? XLColor.FromHtml("#B45309")   // Amber/Gold for Compulsory
                : XLColor.FromHtml("#01411C");  // PPRA Green for Auto-Default/Optional
            cell.Style.Font.FontColor = XLColor.White;
        }

        // Example Row 1
        var ex1 = new object[]
        {
            "PPRA-PMU-01", "EMP-PMU-101", "Usman Tariq", "Tariq Javed", "61101-5544332-1",
            "1994-05-15", "Male", "Married", "usman.tariq@ppra.gov.pk", "+92-300-5544332",
            "Tariq Javed", "+92-300-5544339", "House 21, Sector G-10/4, Islamabad", "House 21, Sector G-10/4, Islamabad",
            "Islamabad", "Pakistan", "IT", "SSE", "Full-Time",
            "2025-01-10", "Active", "Meezan Bank", "0301",
            "Usman Tariq", "PK36MEZN0003010109988776", 185000m, 35000m, "Filer", "5544332-1"
        };
        for (int i = 0; i < ex1.Length; i++)
        {
            var c = ws.Cell(2, i + 1);
            c.Value = XLCellValue.FromObject(ex1[i]);
            if (requiredCols.Contains(headers[i]))
                c.Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF3C7");
        }

        // Example Row 2
        var ex2 = new object[]
        {
            "PPRA-PMU-01", "EMP-PMU-102", "Sanaullah Malik", "Malik Aslam", "35202-8877665-3",
            "1996-11-20", "Male", "Single", "sanaullah.malik@ppra.gov.pk", "+92-321-8877665",
            "Malik Aslam", "+92-321-8877669", "Flat 7, Sector F-11/2, Islamabad", "Model Town, Lahore",
            "Islamabad", "Pakistan", "HR", "HRM", "Full-Time",
            "2025-02-01", "Active", "HBL (Habib Bank Limited)", "1142",
            "Sanaullah Malik", "PK88HABB0011427900998877", 150000m, 25000m, "Filer", "8877665-3"
        };
        for (int i = 0; i < ex2.Length; i++)
        {
            var c = ws.Cell(3, i + 1);
            c.Value = XLCellValue.FromObject(ex2[i]);
            if (requiredCols.Contains(headers[i]))
                c.Style.Fill.BackgroundColor = XLColor.FromHtml("#FEF3C7");
        }

        ws.Columns().AdjustToContents();

        var legendWs = wb.Worksheets.Add("Instructions");
        legendWs.Cell(1, 1).Value = "Color / Field Legend";
        legendWs.Cell(1, 1).Style.Font.Bold = true;
        legendWs.Cell(2, 1).Value = "Amber / Gold Header (*) + Yellow Highlight";
        legendWs.Cell(2, 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#B45309");
        legendWs.Cell(2, 1).Style.Font.FontColor = XLColor.White;
        legendWs.Cell(2, 2).Value = "Compulsory Required Fields (EmployeeCode, FullName, CNIC 00000-0000000-0, OfficialEmail, PhoneNumber, BankAccountNumber)";
        legendWs.Cell(3, 1).Value = "PPRA Green Header";
        legendWs.Cell(3, 1).Style.Fill.BackgroundColor = XLColor.FromHtml("#01411C");
        legendWs.Cell(3, 1).Style.Font.FontColor = XLColor.White;
        legendWs.Cell(3, 2).Value = "Auto-Defaulted or Optional Fields (if blank, sensible defaults are applied)";
        legendWs.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return Task.FromResult(ms.ToArray());
    }

    public async Task<EmployeeExcelImportResultDto> ImportFromExcelAsync(Stream fileStream, CancellationToken ct)
    {
        if (!officeContext.IsSuperAdmin)
            throw new ForbiddenException("Only SuperAdmin can bulk-import employees from Excel.");

        using var wb = new XLWorkbook(fileStream);
        var ws = wb.Worksheets.FirstOrDefault()
            ?? throw new DomainValidationException("Excel workbook contains no worksheets.");

        var offices = await db.Offices.IgnoreQueryFilters().AsNoTracking().Where(o => !o.IsDeleted && o.IsActive).ToListAsync(ct);
        var departments = await db.Departments.IgnoreQueryFilters().AsNoTracking().Where(d => !d.IsDeleted).ToListAsync(ct);
        var designations = await db.Designations.IgnoreQueryFilters().AsNoTracking().Where(d => !d.IsDeleted).ToListAsync(ct);

        var existingCodes = (await db.Employees.IgnoreQueryFilters().Where(e => !e.IsDeleted)
            .Select(e => new { e.OfficeId, e.EmployeeCode }).ToListAsync(ct))
            .Select(x => $"{x.OfficeId}:{x.EmployeeCode.ToUpperInvariant()}")
            .ToHashSet();
        var existingCnics = (await db.Employees.IgnoreQueryFilters().Where(e => !e.IsDeleted)
            .Select(e => e.CNIC).ToListAsync(ct)).ToHashSet();
        var existingEmails = (await db.Employees.IgnoreQueryFilters().Where(e => !e.IsDeleted)
            .Select(e => e.OfficialEmail.ToLower()).ToListAsync(ct)).ToHashSet();

        var emailAttr = new EmailAddressAttribute();
        var cnicRegex = new Regex("^[0-9]{5}-[0-9]{7}-[0-9]{1}$");
        var phoneRegex = new Regex(@"^[0-9+\-\s()]{7,20}$");

        var errors = new List<string>();
        var toInsert = new List<Employee>();
        int skipped = 0;

        foreach (var row in ws.RowsUsed().Skip(1))
        {
            int rowNum = row.RowNumber();
            string Cell(int col) => row.Cell(col).GetString().Trim();

            var officeCode = Cell(1).ToUpperInvariant();
            var empCode = Cell(2).ToUpperInvariant();
            var fullName = Cell(3);
            var fatherName = Cell(4);
            var cnic = Cell(5);
            var dobRaw = Cell(6);
            var gender = string.IsNullOrWhiteSpace(Cell(7)) ? "Male" : Cell(7);
            var marital = string.IsNullOrWhiteSpace(Cell(8)) ? "Single" : Cell(8);
            var email = Cell(9).ToLowerInvariant();
            var phone = Cell(10);
            var ecName = string.IsNullOrWhiteSpace(Cell(11)) ? fatherName : Cell(11);
            var ecPhone = string.IsNullOrWhiteSpace(Cell(12)) ? phone : Cell(12);
            var currAddr = string.IsNullOrWhiteSpace(Cell(13)) ? "Islamabad" : Cell(13);
            var permAddr = string.IsNullOrWhiteSpace(Cell(14)) ? currAddr : Cell(14);
            var city = string.IsNullOrWhiteSpace(Cell(15)) ? "Islamabad" : Cell(15);
            var country = string.IsNullOrWhiteSpace(Cell(16)) ? "Pakistan" : Cell(16);
            var deptCode = Cell(17).ToUpperInvariant();
            var desigCode = Cell(18).ToUpperInvariant();
            var empType = string.IsNullOrWhiteSpace(Cell(19)) ? "Full-Time" : Cell(19);
            var joinRaw = Cell(20);
            var status = string.IsNullOrWhiteSpace(Cell(21)) ? "Active" : Cell(21);
            var bankName = string.IsNullOrWhiteSpace(Cell(22)) ? "Meezan Bank" : Cell(22);
            var branchCode = Cell(23);
            var acctTitle = string.IsNullOrWhiteSpace(Cell(24)) ? fullName : Cell(24);
            var acctNo = Cell(25);
            decimal.TryParse(Cell(26), out var basic);
            decimal.TryParse(Cell(27), out var allowances);
            var taxStatus = string.IsNullOrWhiteSpace(Cell(28)) ? "Filer" : Cell(28);
            var ntn = Cell(29);

            if (string.IsNullOrWhiteSpace(empCode) || string.IsNullOrWhiteSpace(fullName))
            {
                skipped++;
                errors.Add($"Row {rowNum}: EmployeeCode and FullName are required.");
                continue;
            }

            if (!cnicRegex.IsMatch(cnic))
            {
                skipped++;
                errors.Add($"Row {rowNum} ({empCode}): Invalid CNIC '{cnic}' (expected 00000-0000000-0).");
                continue;
            }

            if (string.IsNullOrWhiteSpace(email) || !emailAttr.IsValid(email))
            {
                skipped++;
                errors.Add($"Row {rowNum} ({empCode}): Invalid OfficialEmail '{email}'.");
                continue;
            }

            if (!phoneRegex.IsMatch(phone))
            {
                skipped++;
                errors.Add($"Row {rowNum} ({empCode}): Invalid PhoneNumber '{phone}' (expected 7-20 chars).");
                continue;
            }

            if (string.IsNullOrWhiteSpace(acctNo) || acctNo.Length < 8)
            {
                skipped++;
                errors.Add($"Row {rowNum} ({empCode}): BankAccountNumber must be at least 8 characters.");
                continue;
            }

            if (basic < 0 || allowances < 0)
            {
                skipped++;
                errors.Add($"Row {rowNum} ({empCode}): BasicSalary and Allowances must be >= 0.");
                continue;
            }

            var office = (!string.IsNullOrWhiteSpace(officeCode) ? offices.FirstOrDefault(o => o.OfficeCode.Equals(officeCode, StringComparison.OrdinalIgnoreCase)) : null)
                ?? offices.FirstOrDefault(o => officeContext.CurrentOfficeId.HasValue && o.OfficeId == officeContext.CurrentOfficeId.Value)
                ?? offices.FirstOrDefault(o => o.IsHeadOffice)
                ?? offices.FirstOrDefault();

            if (office is null)
            {
                skipped++;
                errors.Add($"Row {rowNum} ({empCode}): No active office found.");
                continue;
            }

            var dept = departments.FirstOrDefault(d => d.OfficeId == office.OfficeId && d.DepartmentCode.Equals(deptCode, StringComparison.OrdinalIgnoreCase))
                ?? departments.FirstOrDefault(d => d.OfficeId == office.OfficeId);
            var desig = designations.FirstOrDefault(d => d.OfficeId == office.OfficeId && d.DesignationCode.Equals(desigCode, StringComparison.OrdinalIgnoreCase))
                ?? designations.FirstOrDefault(d => d.OfficeId == office.OfficeId);

            if (dept is null || desig is null)
            {
                skipped++;
                errors.Add($"Row {rowNum} ({empCode}): Office '{office.OfficeCode}' is missing departments or designations.");
                continue;
            }

            var codeKey = $"{office.OfficeId}:{empCode}";
            if (existingCodes.Contains(codeKey) || existingCnics.Contains(cnic) || existingEmails.Contains(email))
            {
                skipped++;
                errors.Add($"Row {rowNum} ({empCode}): Duplicate EmployeeCode, CNIC, or OfficialEmail.");
                continue;
            }

            DateOnly dob = DateOnly.TryParse(dobRaw, out var parsedDob) ? parsedDob : new DateOnly(1995, 1, 1);
            DateOnly joinDate = DateOnly.TryParse(joinRaw, out var parsedJoin) ? parsedJoin : DateOnly.FromDateTime(DateTime.UtcNow);

            existingCodes.Add(codeKey);
            existingCnics.Add(cnic);
            existingEmails.Add(email);

            toInsert.Add(new Employee
            {
                OfficeId = office.OfficeId,
                EmployeeCode = empCode,
                FullName = fullName,
                FatherOrSpouseName = string.IsNullOrWhiteSpace(fatherName) ? "N/A" : fatherName,
                CNIC = cnic,
                DateOfBirth = dob,
                Gender = gender,
                MaritalStatus = marital,
                OfficialEmail = email,
                PhoneNumber = phone,
                EmergencyContactName = string.IsNullOrWhiteSpace(ecName) ? fullName : ecName,
                EmergencyContactPhone = ecPhone,
                CurrentAddress = currAddr,
                PermanentAddress = permAddr,
                City = city,
                Country = country,
                DepartmentId = dept.DepartmentId,
                DesignationId = desig.DesignationId,
                EmploymentType = empType,
                JoiningDate = joinDate,
                EmploymentStatus = status,
                BankName = bankName,
                BankBranchCode = string.IsNullOrWhiteSpace(branchCode) ? null : branchCode,
                BankAccountTitle = acctTitle,
                BankAccountNumber = acctNo,
                BasicSalary = basic,
                Allowances = allowances,
                TaxStatus = taxStatus,
                NTN = string.IsNullOrWhiteSpace(ntn) ? null : ntn
            });
        }

        if (toInsert.Count > 0)
        {
            var autoActivate = !bool.TryParse(configuration?["OnboardingSettings:AutoActivateUserAccount"], out var act) || act;
            var existingUserEmails = (await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => !u.IsDeleted)
                .Select(u => u.Email.ToLower())
                .ToListAsync(ct)).ToHashSet();

            var createdUsers = new List<(Employee Emp, User User, string TempPassword)>();
            foreach (var emp in toInsert)
            {
                if (existingUserEmails.Contains(emp.OfficialEmail)) continue;
                existingUserEmails.Add(emp.OfficialEmail);
                var tempPass = GenerateTempPassword();
                var user = new User
                {
                    OfficeId = emp.OfficeId,
                    RoleId = (int)RoleType.Employee,
                    Email = emp.OfficialEmail,
                    FullName = emp.FullName,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(tempPass),
                    SecurityStamp = Guid.NewGuid(),
                    IsActive = autoActivate,
                    MustChangePassword = true,
                    CreationType = "Employee Onboarding"
                };
                db.Users.Add(user);
                createdUsers.Add((emp, user, tempPass));
            }

            if (createdUsers.Count > 0)
            {
                await db.SaveChangesAsync(ct);
                foreach (var (emp, user, _) in createdUsers)
                    emp.UserId = user.UserId;
            }

            db.Employees.AddRange(toInsert);
            await db.SaveChangesAsync(ct);

            if (emailNotificationService is not null)
            {
                foreach (var (emp, user, tempPass) in createdUsers)
                {
                    await emailNotificationService.SendOnboardingCredentialsAsync(
                        emp.OfficeId, user.UserId, emp.EmployeeId, emp.FullName,
                        emp.OfficialEmail, tempPass, emp.PersonalEmail, ct);
                }
            }
        }

        var officeMap = offices.ToDictionary(o => o.OfficeId, o => o.OfficeName);
        var deptMap = departments.ToDictionary(d => d.DepartmentId, d => d.DepartmentName);
        var desigMap = designations.ToDictionary(d => d.DesignationId, d => d.DesignationName);

        var importedDtos = toInsert.Select(e => new EmployeeListItemDto(
            e.EmployeeId,
            e.OfficeId,
            officeMap.GetValueOrDefault(e.OfficeId, ""),
            e.EmployeeCode,
            e.FullName,
            e.CNIC,
            e.OfficialEmail,
            e.PhoneNumber,
            deptMap.GetValueOrDefault(e.DepartmentId, ""),
            desigMap.GetValueOrDefault(e.DesignationId, ""),
            e.EmploymentType,
            e.EmploymentStatus,
            e.JoiningDate,
            e.BasicSalary + e.Allowances
        )).ToList();

        return new EmployeeExcelImportResultDto(importedDtos.Count, skipped, errors, importedDtos);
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
