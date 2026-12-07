using EnterpriseRbac.Application.DTOs.Auth;
using EnterpriseRbac.Application.DTOs.Employees;
using EnterpriseRbac.Application.DTOs.Offices;
using EnterpriseRbac.Application.DTOs.Payroll;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Domain.Exceptions;
using EnterpriseRbac.Infrastructure.Persistence;
using EnterpriseRbac.Infrastructure.Security;
using EnterpriseRbac.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EnterpriseRbac.Tests;

public sealed class MultiOfficeAndRbacServiceTests
{
    private sealed class TestOfficeContext(int userId, int roleId, int userOfficeId, int? currentOfficeId) : IOfficeContext
    {
        public int? CurrentOfficeId => currentOfficeId;
        public int UserOfficeId => userOfficeId;
        public int CurrentUserId => userId;
        public string CurrentUserEmail => "test@enterprise.local";
        public int CurrentRoleId => roleId;
        public bool IsSuperAdmin => roleId == 1;
        public bool IsAdmin => roleId == 2;
        public bool IsEmployee => roleId == 3;
        public string? ClientIp => "127.0.0.1";
    }

    private sealed class StubPageService : IPageService
    {
        public Task<IReadOnlyList<PageTreeNodeDto>> GetAuthorizedPageTreeAsync(int roleId, int? officeId, CancellationToken ct)
            => Task.FromResult<IReadOnlyList<PageTreeNodeDto>>([]);
        public Task<IReadOnlyList<Application.DTOs.Rbac.PageDto>> GetAllFlatAsync(CancellationToken ct)
            => Task.FromResult<IReadOnlyList<Application.DTOs.Rbac.PageDto>>([]);
        public Task<Application.DTOs.Common.PagedResult<Application.DTOs.Rbac.PageDto>> GetPagedAsync(int page, int pageSize, string? search, bool? isActive, CancellationToken ct)
            => Task.FromResult(new Application.DTOs.Common.PagedResult<Application.DTOs.Rbac.PageDto>());
        public Task<Application.DTOs.Rbac.PageDto> CreateAsync(Application.DTOs.Rbac.CreatePageRequest request, CancellationToken ct)
            => throw new NotImplementedException();
        public Task<Application.DTOs.Rbac.PageDto> UpdateAsync(int pageId, Application.DTOs.Rbac.UpdatePageRequest request, CancellationToken ct)
            => throw new NotImplementedException();
        public Task DeleteAsync(int pageId, CancellationToken ct)
            => throw new NotImplementedException();
    }

    private static AppDbContext CreateDb(string dbName, IOfficeContext officeContext)
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new AppDbContext(opts, officeContext);
    }

    [Fact]
    public async Task OfficeService_CreateUpdateToggleDelete_WorksForSuperAdmin()
    {
        var dbName = Guid.NewGuid().ToString();
        var saCtx = new TestOfficeContext(1, 1, 1, null);
        await using var db = CreateDb(dbName, saCtx);

        db.Roles.AddRange(
            new Role { RoleId = 1, RoleName = "SuperAdmin", Description = "SA" },
            new Role { RoleId = 2, RoleName = "Admin", Description = "Admin" },
            new Role { RoleId = 3, RoleName = "Employee", Description = "Emp" });
        db.Pages.Add(new Page { PageKey = "dashboard", PageTitle = "Dashboard", DisplayOrder = 1, IsActive = true });
        await db.SaveChangesAsync();

        var svc = new OfficeService(db, saCtx);

        var hq = await svc.CreateAsync(new CreateOfficeRequest { OfficeCode = "OFF-HQ", OfficeName = "Head Office", City = "Islamabad", Country = "Pakistan", Address = "G-6", IsHeadOffice = true }, CancellationToken.None);
        var branch = await svc.CreateAsync(new CreateOfficeRequest { OfficeCode = "OFF-KHI", OfficeName = "Karachi Branch", City = "Karachi", Country = "Pakistan", Address = "Clifton", IsHeadOffice = false }, CancellationToken.None);

        Assert.True(await db.Departments.IgnoreQueryFilters().CountAsync(d => d.OfficeId == branch.OfficeId) >= 3);
        Assert.True(await db.Designations.IgnoreQueryFilters().CountAsync(d => d.OfficeId == branch.OfficeId) >= 4);

        // Cannot deactivate or delete Head Office
        await Assert.ThrowsAsync<DomainValidationException>(() => svc.SetActiveStatusAsync(hq.OfficeId, false, CancellationToken.None));
        await Assert.ThrowsAsync<DomainValidationException>(() => svc.DeleteAsync(hq.OfficeId, CancellationToken.None));

        // Can toggle active and delete branch
        var deactivated = await svc.SetActiveStatusAsync(branch.OfficeId, false, CancellationToken.None);
        Assert.False(deactivated.IsActive);

        await svc.DeleteAsync(branch.OfficeId, CancellationToken.None);
        var remaining = await svc.GetAllAsync(CancellationToken.None);
        Assert.Single(remaining);
    }

    [Fact]
    public async Task EmployeeService_EnforcesOfficeIsolationAndFieldMasking()
    {
        var dbName = Guid.NewGuid().ToString();
        var saCtx = new TestOfficeContext(1, 1, 1, null);
        await using (var seedDb = CreateDb(dbName, saCtx))
        {
            var o1 = new Office { OfficeCode = "OFF-1", OfficeName = "Office 1", City = "ISB", Country = "PK", Address = "Addr 1", IsHeadOffice = true, IsActive = true };
            var o2 = new Office { OfficeCode = "OFF-2", OfficeName = "Office 2", City = "LHR", Country = "PK", Address = "Addr 2", IsHeadOffice = false, IsActive = true };
            seedDb.Offices.AddRange(o1, o2);
            await seedDb.SaveChangesAsync();

            var d1 = new Department { OfficeId = o1.OfficeId, DepartmentCode = "ENG", DepartmentName = "Eng" };
            var d2 = new Department { OfficeId = o2.OfficeId, DepartmentCode = "ENG", DepartmentName = "Eng" };
            var g1 = new Designation { OfficeId = o1.OfficeId, DesignationCode = "SE", DesignationName = "SE" };
            var g2 = new Designation { OfficeId = o2.OfficeId, DesignationCode = "SE", DesignationName = "SE" };
            seedDb.Departments.AddRange(d1, d2);
            seedDb.Designations.AddRange(g1, g2);
            await seedDb.SaveChangesAsync();

            seedDb.Employees.AddRange(
                new Employee
                {
                    OfficeId = o1.OfficeId, EmployeeCode = "E1", FullName = "Ali", FatherOrSpouseName = "F1",
                    CNIC = "61101-1234567-1", DateOfBirth = new DateOnly(1995, 1, 1), Gender = "Male", MaritalStatus = "Single",
                    OfficialEmail = "ali@o1.local", PhoneNumber = "03001", EmergencyContactName = "EC", EmergencyContactPhone = "03002",
                    CurrentAddress = "A1", PermanentAddress = "A1", City = "ISB", Country = "PK",
                    DepartmentId = d1.DepartmentId, DesignationId = g1.DesignationId, EmploymentType = "Full-Time",
                    JoiningDate = new DateOnly(2024, 1, 1), BankName = "Meezan", BankAccountTitle = "Ali", BankAccountNumber = "PK36MEZN0003010104567890",
                    BasicSalary = 100000, Allowances = 10000
                },
                new Employee
                {
                    OfficeId = o2.OfficeId, EmployeeCode = "E2", FullName = "Sara", FatherOrSpouseName = "F2",
                    CNIC = "35202-7654321-2", DateOfBirth = new DateOnly(1996, 1, 1), Gender = "Female", MaritalStatus = "Single",
                    OfficialEmail = "sara@o2.local", PhoneNumber = "03211", EmergencyContactName = "EC", EmergencyContactPhone = "03212",
                    CurrentAddress = "A2", PermanentAddress = "A2", City = "LHR", Country = "PK",
                    DepartmentId = d2.DepartmentId, DesignationId = g2.DesignationId, EmploymentType = "Full-Time",
                    JoiningDate = new DateOnly(2024, 1, 1), BankName = "HBL", BankAccountTitle = "Sara", BankAccountNumber = "PK88HABB0011427900123456",
                    BasicSalary = 120000, Allowances = 15000
                });
            await seedDb.SaveChangesAsync();
        }

        // Office 1 Admin should only see Office 1 employee and masked PII
        var admin1Ctx = new TestOfficeContext(2, 2, 1, 1);
        await using var adminDb = CreateDb(dbName, admin1Ctx);
        var adminSvc = new EmployeeService(adminDb, admin1Ctx);

        var list = await adminSvc.GetPagedAsync(1, 20, null, null, null, CancellationToken.None);
        Assert.Single(list.Items);
        Assert.Equal("*****-****567-1", list.Items[0].MaskedCnic);

        // Cross-office access to Office 2 employee (EmployeeId=2) must be blocked
        await Assert.ThrowsAsync<NotFoundException>(() => adminSvc.GetByIdAsync(2, CancellationToken.None));

        // SuperAdmin sees unmasked PII
        await using var saDb = CreateDb(dbName, saCtx);
        var saSvc = new EmployeeService(saDb, saCtx);
        var detail = await saSvc.GetByIdAsync(2, CancellationToken.None);
        Assert.Equal("35202-7654321-2", detail.CNIC);
        Assert.False(detail.IsSensitiveDataMasked);
    }

    [Fact]
    public async Task AuthService_RefreshTokenReuse_ShouldRevokeEntireTokenFamily()
    {
        var dbName = Guid.NewGuid().ToString();
        var saCtx = new TestOfficeContext(1, 1, 1, null);
        await using var db = CreateDb(dbName, saCtx);

        var office = new Office { OfficeCode = "OFF-1", OfficeName = "HQ", City = "ISB", Country = "PK", Address = "Addr", IsActive = true };
        var role = new Role { RoleId = 1, RoleName = "SuperAdmin", Description = "SA" };
        db.Offices.Add(office);
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        db.Users.Add(new User
        {
            OfficeId = office.OfficeId,
            RoleId = role.RoleId,
            Email = "sa@enterprise.local",
            FullName = "Super Admin",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@12345!"),
            IsActive = true
        });
        await db.SaveChangesAsync();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "TEST_SECRET_KEY_THAT_IS_AT_LEAST_64_CHARACTERS_LONG_FOR_HMAC_SHA512_SIGNING!",
                ["Jwt:Issuer"] = "EnterpriseRbac.Api",
                ["Jwt:Audience"] = "EnterpriseRbac.Client",
                ["Jwt:AccessTokenMinutes"] = "15"
            })
            .Build();

        var authSvc = new AuthService(db, new JwtTokenService(config), new StubPageService(), saCtx, new AuditLogService(db, saCtx));

        var (_, refresh1, _) = await authSvc.LoginAsync(new LoginRequest { Email = "sa@enterprise.local", Password = "Admin@12345!" }, CancellationToken.None);
        var (_, refresh2, _) = await authSvc.RefreshAsync(refresh1, CancellationToken.None);

        // Replaying refresh1 (already rotated) must trigger theft detection and revoke refresh2 as well!
        await Assert.ThrowsAsync<UnauthorizedException>(() => authSvc.RefreshAsync(refresh1, CancellationToken.None));
        await Assert.ThrowsAsync<UnauthorizedException>(() => authSvc.RefreshAsync(refresh2, CancellationToken.None));
    }

    [Fact]
    public async Task PayrollService_MonthlyScheduleAndSlipEmailStatus_WorksForSuperAdmin()
    {
        var dbName = Guid.NewGuid().ToString();
        var saCtx = new TestOfficeContext(1, 1, 1, null);
        await using var db = CreateDb(dbName, saCtx);

        var office = new Office { OfficeCode = "OFF-1", OfficeName = "HQ", City = "ISB", Country = "PK", Address = "Addr", IsActive = true };
        db.Offices.Add(office);
        await db.SaveChangesAsync();

        var dept = new Department { OfficeId = office.OfficeId, DepartmentCode = "ENG", DepartmentName = "Engineering" };
        var desig = new Designation { OfficeId = office.OfficeId, DesignationCode = "SE", DesignationName = "Engineer" };
        db.Departments.Add(dept);
        db.Designations.Add(desig);
        await db.SaveChangesAsync();

        var emp = new Employee
        {
            OfficeId = office.OfficeId, EmployeeCode = "EMP-01", FullName = "Zainab", FatherOrSpouseName = "Farooq",
            CNIC = "61101-4829103-2", DateOfBirth = new DateOnly(1995, 1, 1), Gender = "Female", MaritalStatus = "Single",
            OfficialEmail = "zainab@enterprise.local", PhoneNumber = "+923005550101", EmergencyContactName = "EC", EmergencyContactPhone = "+923005550199",
            CurrentAddress = "ISB", PermanentAddress = "ISB", City = "ISB", Country = "PK",
            DepartmentId = dept.DepartmentId, DesignationId = desig.DesignationId, EmploymentType = "Full-Time",
            JoiningDate = new DateOnly(2024, 1, 1), EmploymentStatus = "Active", BankName = "Meezan", BankAccountTitle = "Zainab",
            BankAccountNumber = "PK36MEZN0003010104567890", BasicSalary = 100000m, Allowances = 20000m
        };
        db.Employees.Add(emp);
        await db.SaveChangesAsync();

        var payrollSvc = new PayrollService(db, saCtx, new AuditLogService(db, saCtx));

        // Pay-wise validation: deductions > earnings must fail
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            payrollSvc.GenerateAsync(new GeneratePayrollScheduleRequest { PayYear = 2026, PayMonth = 12, Scope = "Specific", EmployeeId = emp.EmployeeId, Bonus = 0m, Deductions = 200000m }, CancellationToken.None));

        var list = await payrollSvc.GenerateAsync(new GeneratePayrollScheduleRequest { PayYear = 2026, PayMonth = 12, Scope = "All", Bonus = 5000m, Deductions = 1000m }, CancellationToken.None);
        Assert.Single(list);
        Assert.False(list[0].SlipGenerated);
        Assert.False(list[0].EmailGenerated);
        Assert.Equal(124000m, list[0].NetSalary);

        var slip = await payrollSvc.GenerateSlipAsync(list[0].PayrollScheduleId, CancellationToken.None);
        Assert.StartsWith("SLP-202612-", slip.SlipNumber);

        var email = await payrollSvc.GenerateEmailAsync(list[0].PayrollScheduleId, CancellationToken.None);
        Assert.Equal("zainab@enterprise.local", email.ToEmail);

        var updated = await payrollSvc.GetSchedulesAsync(2026, 12, null, true, true, CancellationToken.None);
        Assert.Single(updated);
        Assert.True(updated[0].SlipGenerated);
        Assert.True(updated[0].EmailGenerated);

        var history = await payrollSvc.GetHistoryAsync(emp.EmployeeId, 1, 10, CancellationToken.None);
        Assert.Single(history.Items);

        var logs = await payrollSvc.GetPayrollLogsAsync(1, 10, CancellationToken.None);
        Assert.Contains(logs.Items, l => l.Action == "GenerateSlip");
        Assert.Contains(logs.Items, l => l.Action == "GenerateEmail");
    }

    [Fact]
    public async Task AdminPasswordReset_ShouldRequirePasswordChangeOnLogin_AndClearAfterUpdate()
    {
        var dbName = Guid.NewGuid().ToString();
        var saCtx = new TestOfficeContext(1, 1, 1, null);
        await using var db = CreateDb(dbName, saCtx);

        var office = new Office { OfficeCode = "OFF-1", OfficeName = "HQ", City = "ISB", Country = "PK", Address = "Addr", IsActive = true };
        var role = new Role { RoleId = 3, RoleName = "Employee", Description = "Emp" };
        db.Offices.Add(office);
        db.Roles.Add(role);
        await db.SaveChangesAsync();

        var userSvc = new UserService(db, saCtx);
        var created = await userSvc.CreateAsync(new Application.DTOs.Rbac.CreateUserRequest(office.OfficeId, 3, "reset@ppra.gov.pk", "Reset User", "TempPass@123!"), CancellationToken.None);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "TEST_SECRET_KEY_THAT_IS_AT_LEAST_64_CHARACTERS_LONG_FOR_HMAC_SHA512_SIGNING!",
                ["Jwt:Issuer"] = "EnterpriseRbac.Api",
                ["Jwt:Audience"] = "EnterpriseRbac.Client",
                ["Jwt:AccessTokenMinutes"] = "15"
            })
            .Build();

        var userCtx = new TestOfficeContext(created.UserId, 3, office.OfficeId, office.OfficeId);
        var authSvc = new AuthService(db, new JwtTokenService(config), new StubPageService(), userCtx, new AuditLogService(db, userCtx));

        var (loginRes, _, _) = await authSvc.LoginAsync(new LoginRequest { Email = "reset@ppra.gov.pk", Password = "TempPass@123!" }, CancellationToken.None);
        Assert.True(loginRes.User.MustChangePassword);

        // Wrong current password must fail
        await Assert.ThrowsAsync<DomainValidationException>(() =>
            authSvc.ChangePasswordAsync(new ChangePasswordRequest { CurrentPassword = "Wrong", NewPassword = "NewPass@123!" }, CancellationToken.None));

        await authSvc.ChangePasswordAsync(new ChangePasswordRequest { CurrentPassword = "TempPass@123!", NewPassword = "NewPass@123!" }, CancellationToken.None);

        var (afterLogin, _, _) = await authSvc.LoginAsync(new LoginRequest { Email = "reset@ppra.gov.pk", Password = "NewPass@123!" }, CancellationToken.None);
        Assert.False(afterLogin.User.MustChangePassword);
    }

    [Fact]
    public async Task EmployeeExcelImport_SuperAdminOnly_ShouldGenerateTemplateAndImportWithSalaries()
    {
        var dbName = Guid.NewGuid().ToString();
        var saCtx = new TestOfficeContext(1, 1, 1, null);
        await using var db = CreateDb(dbName, saCtx);

        var office = new Office { OfficeCode = "PPRA-PMU-01", OfficeName = "PPRA PMU", City = "Islamabad", Country = "Pakistan", Address = "G-5/2", IsHeadOffice = true, IsActive = true };
        db.Offices.Add(office);
        await db.SaveChangesAsync();

        db.Departments.AddRange(
            new Department { OfficeId = office.OfficeId, DepartmentCode = "IT", DepartmentName = "Information Technology" },
            new Department { OfficeId = office.OfficeId, DepartmentCode = "HR", DepartmentName = "Human Resources" });
        db.Designations.AddRange(
            new Designation { OfficeId = office.OfficeId, DesignationCode = "SSE", DesignationName = "Senior Software Engineer" },
            new Designation { OfficeId = office.OfficeId, DesignationCode = "HRM", DesignationName = "HR Manager" });
        await db.SaveChangesAsync();

        // Non-SuperAdmin must be blocked
        var adminCtx = new TestOfficeContext(2, 2, office.OfficeId, office.OfficeId);
        var adminEmpSvc = new EmployeeService(db, adminCtx);
        await Assert.ThrowsAsync<ForbiddenException>(() => adminEmpSvc.GenerateExcelTemplateAsync(CancellationToken.None));

        var saEmpSvc = new EmployeeService(db, saCtx);
        var templateBytes = await saEmpSvc.GenerateExcelTemplateAsync(CancellationToken.None);
        Assert.NotEmpty(templateBytes);

        using var ms1 = new MemoryStream(templateBytes);
        var import1 = await saEmpSvc.ImportFromExcelAsync(ms1, CancellationToken.None);
        Assert.Equal(2, import1.ImportedCount);
        Assert.Equal(0, import1.SkippedCount);
        Assert.Contains(import1.ImportedEmployees, e => e.EmployeeCode == "EMP-PMU-101" && e.GrossSalary == 220000m);

        // Re-importing same file should skip duplicates cleanly
        using var ms2 = new MemoryStream(templateBytes);
        var import2 = await saEmpSvc.ImportFromExcelAsync(ms2, CancellationToken.None);
        Assert.Equal(0, import2.ImportedCount);
        Assert.Equal(2, import2.SkippedCount);
    }

    [Fact]
    public async Task Payroll_GetSchedulesPaged_And_ExportSlipExcel_ShouldWork()
    {
        var dbName = Guid.NewGuid().ToString();
        var saCtx = new TestOfficeContext(1, 1, 1, null);
        await using var db = CreateDb(dbName, saCtx);

        var office = new Office { OfficeCode = "PPRA-PMU-01", OfficeName = "PPRA PMU", City = "Islamabad", Country = "Pakistan", Address = "Addr", IsActive = true };
        db.Offices.Add(office);
        await db.SaveChangesAsync();

        var dept = new Department { OfficeId = office.OfficeId, DepartmentCode = "IT", DepartmentName = "IT" };
        var desig = new Designation { OfficeId = office.OfficeId, DesignationCode = "SE", DesignationName = "Software Engineer" };
        db.Departments.Add(dept);
        db.Designations.Add(desig);
        await db.SaveChangesAsync();

        db.Employees.AddRange(
            new Employee
            {
                OfficeId = office.OfficeId, EmployeeCode = "EMP-1", FullName = "Ali Khan", FatherOrSpouseName = "Khan",
                CNIC = "61101-1111111-1", DateOfBirth = new DateOnly(1994, 1, 1), Gender = "Male", MaritalStatus = "Single",
                OfficialEmail = "ali@ppra.gov.pk", PhoneNumber = "0300-1111111", EmergencyContactName = "EC", EmergencyContactPhone = "0300",
                CurrentAddress = "ISB", PermanentAddress = "ISB", City = "Islamabad", Country = "Pakistan",
                DepartmentId = dept.DepartmentId, DesignationId = desig.DesignationId,
                EmploymentType = "Contract", JoiningDate = new DateOnly(2026, 2, 1), EmploymentStatus = "Active",
                BankName = "HBL", BankAccountTitle = "Ali Khan", BankAccountNumber = "PK00HABB00001",
                BasicSalary = 150000m, Allowances = 25000m, TaxStatus = "Filer"
            },
            new Employee
            {
                OfficeId = office.OfficeId, EmployeeCode = "EMP-2", FullName = "Sara Ahmed", FatherOrSpouseName = "Ahmed",
                CNIC = "61101-2222222-2", DateOfBirth = new DateOnly(1995, 2, 2), Gender = "Female", MaritalStatus = "Single",
                OfficialEmail = "sara@ppra.gov.pk", PhoneNumber = "0300-2222222", EmergencyContactName = "EC", EmergencyContactPhone = "0300",
                CurrentAddress = "ISB", PermanentAddress = "ISB", City = "Islamabad", Country = "Pakistan",
                DepartmentId = dept.DepartmentId, DesignationId = desig.DesignationId,
                EmploymentType = "Contract", JoiningDate = new DateOnly(2026, 2, 1), EmploymentStatus = "Active",
                BankName = "Meezan", BankAccountTitle = "Sara Ahmed", BankAccountNumber = "PK00MEZN00002",
                BasicSalary = 180000m, Allowances = 30000m, TaxStatus = "Filer"
            });
        await db.SaveChangesAsync();

        var payrollSvc = new PayrollService(db, saCtx, new AuditLogService(db, saCtx));
        await payrollSvc.GenerateAsync(new GeneratePayrollScheduleRequest { PayYear = 2026, PayMonth = 12, Scope = "All" }, CancellationToken.None);

        var page1 = await payrollSvc.GetSchedulesPagedAsync(2026, 12, null, null, null, 1, 1, CancellationToken.None);
        Assert.Equal(2, page1.TotalCount);
        Assert.Single(page1.Items);

        var excelBytes = await payrollSvc.ExportSlipExcelAsync(2026, 12, null, null, CancellationToken.None);
        Assert.NotEmpty(excelBytes);
        using var ms = new MemoryStream(excelBytes);
        using var wb = new ClosedXML.Excel.XLWorkbook(ms);
        Assert.Equal(2, wb.Worksheets.Count);
        Assert.Contains("PUBLIC PROCUREMENT REGULATORY AUTHORITY", wb.Worksheet(1).Cell(2, 1).GetString());
    }

    [Fact]
    public async Task EmployeeOnboarding_ShouldAutoCreateUser_SetCreationType_AndLogEmail()
    {
        var dbName = Guid.NewGuid().ToString();
        var saCtx = new TestOfficeContext(1, 1, 1, null);
        await using var db = CreateDb(dbName, saCtx);

        var office = new Office { OfficeCode = "PPRA-PMU-01", OfficeName = "PPRA PMU", City = "ISB", Country = "PK", Address = "Addr", IsActive = true };
        db.Offices.Add(office);
        db.Roles.Add(new Role { RoleId = 3, RoleName = "Employee", Description = "Employee" });
        await db.SaveChangesAsync();

        var dept = new Department { OfficeId = office.OfficeId, DepartmentCode = "IT", DepartmentName = "IT" };
        var desig = new Designation { OfficeId = office.OfficeId, DesignationCode = "SE", DesignationName = "Software Engineer" };
        db.Departments.Add(dept);
        db.Designations.Add(desig);
        await db.SaveChangesAsync();

        var emailSvc = new EmailNotificationService(db, saCtx);
        var empSvc = new EmployeeService(db, saCtx, emailSvc);

        var created = await empSvc.CreateAsync(new Application.DTOs.Employees.CreateEmployeeRequest
        {
            OfficeId = office.OfficeId,
            EmployeeCode = "EMP-ONB-1",
            FullName = "Onboarded User",
            FatherOrSpouseName = "Parent",
            CNIC = "61101-9999999-1",
            DateOfBirth = new DateOnly(1995, 1, 1),
            Gender = "Male",
            MaritalStatus = "Single",
            OfficialEmail = "onboard@ppra.gov.pk",
            PhoneNumber = "0300-9999999",
            EmergencyContactName = "EC",
            EmergencyContactPhone = "0300",
            CurrentAddress = "ISB",
            PermanentAddress = "ISB",
            City = "Islamabad",
            Country = "Pakistan",
            DepartmentId = dept.DepartmentId,
            DesignationId = desig.DesignationId,
            EmploymentType = "Contract",
            JoiningDate = new DateOnly(2026, 2, 1),
            EmploymentStatus = "Active",
            BankName = "HBL",
            BankAccountTitle = "Onboarded User",
            BankAccountNumber = "PK00HABB99999",
            BasicSalary = 150000m,
            Allowances = 20000m,
            TaxStatus = "Filer"
        }, CancellationToken.None);

        Assert.NotNull(created.UserId);
        Assert.False(string.IsNullOrWhiteSpace(created.GeneratedTempPassword));
        Assert.Equal("Skipped", created.EmailDeliveryStatus); // No EmailSettings in test

        var linkedUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.UserId == created.UserId);
        Assert.Equal(3, linkedUser.RoleId);
        Assert.True(linkedUser.MustChangePassword);
        Assert.True(linkedUser.IsActive);
        Assert.Equal("Employee Onboarding", linkedUser.CreationType);

        var logs = await emailSvc.GetLogsPagedAsync(1, 10, null, null, CancellationToken.None);
        Assert.Single(logs.Items);
        Assert.Equal("onboard@ppra.gov.pk", logs.Items[0].RecipientEmail);
    }
}
