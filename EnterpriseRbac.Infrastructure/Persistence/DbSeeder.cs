using EnterpriseRbac.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EnterpriseRbac.Infrastructure.Persistence;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.EnsureCreatedAsync();
        await EnsureStoredProcedureAsync(db);
        await EnsureAttendanceTableAsync(db);
        await EnsureUserCreationAndEmailLogsAsync(db);

        // 1. Fixed 3 Roles
        if (!await db.Roles.AnyAsync())
        {
            db.Roles.AddRange(
                new Role { RoleId = 1, RoleName = "SuperAdmin", Description = "Global unrestricted administrator across all offices with unmasked PII access.", IsSystemRole = true },
                new Role { RoleId = 2, RoleName = "Admin", Description = "Office-scoped HR and operational administrator with masked sensitive PII.", IsSystemRole = true },
                new Role { RoleId = 3, RoleName = "Employee", Description = "Office-scoped self-service employee role.", IsSystemRole = true }
            );
            await db.SaveChangesAsync();
        }

        // 2. Offices
        if (!await db.Offices.IgnoreQueryFilters().AnyAsync())
        {
            db.Offices.AddRange(
                new Office
                {
                    OfficeCode = "OFF-ISB-01",
                    OfficeName = "Islamabad Head Office",
                    City = "Islamabad",
                    Country = "Pakistan",
                    Address = "Plot 14, Sector G-6/3, Constitution Avenue",
                    Phone = "+92-51-111-000-101",
                    Email = "isb@enterprise-rbac.local",
                    TimeZone = "Asia/Karachi",
                    CurrencyCode = "PKR",
                    IsHeadOffice = true,
                    IsActive = true
                },
                new Office
                {
                    OfficeCode = "OFF-LHR-01",
                    OfficeName = "Lahore Regional Office",
                    City = "Lahore",
                    Country = "Pakistan",
                    Address = "45-A, Gulberg III, Main Boulevard",
                    Phone = "+92-42-111-000-202",
                    Email = "lhr@enterprise-rbac.local",
                    TimeZone = "Asia/Karachi",
                    CurrencyCode = "PKR",
                    IsHeadOffice = false,
                    IsActive = true
                }
            );
            await db.SaveChangesAsync();
        }

        var isb = await db.Offices.IgnoreQueryFilters().FirstAsync(o => o.OfficeCode == "OFF-ISB-01");
        var lhr = await db.Offices.IgnoreQueryFilters().FirstAsync(o => o.OfficeCode == "OFF-LHR-01");

        // 3. Departments & Designations
        if (!await db.Departments.IgnoreQueryFilters().AnyAsync())
        {
            db.Departments.AddRange(
                new Department { OfficeId = isb.OfficeId, DepartmentCode = "HR", DepartmentName = "Human Resources", Description = "People operations and talent management" },
                new Department { OfficeId = isb.OfficeId, DepartmentCode = "ENG", DepartmentName = "Engineering", Description = "Software architecture and platform engineering" },
                new Department { OfficeId = isb.OfficeId, DepartmentCode = "FIN", DepartmentName = "Finance & Accounts", Description = "Payroll, tax compliance, and treasury" },
                new Department { OfficeId = lhr.OfficeId, DepartmentCode = "HR", DepartmentName = "Human Resources", Description = "Regional HR operations" },
                new Department { OfficeId = lhr.OfficeId, DepartmentCode = "ENG", DepartmentName = "Engineering", Description = "Regional product engineering" },
                new Department { OfficeId = lhr.OfficeId, DepartmentCode = "OPS", DepartmentName = "Operations", Description = "Regional business operations" }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.Designations.IgnoreQueryFilters().AnyAsync())
        {
            db.Designations.AddRange(
                new Designation { OfficeId = isb.OfficeId, DesignationCode = "DIR", DesignationName = "Director", LevelRank = 5 },
                new Designation { OfficeId = isb.OfficeId, DesignationCode = "HRM", DesignationName = "HR Manager", LevelRank = 4 },
                new Designation { OfficeId = isb.OfficeId, DesignationCode = "SSE", DesignationName = "Senior Software Engineer", LevelRank = 3 },
                new Designation { OfficeId = isb.OfficeId, DesignationCode = "SE", DesignationName = "Software Engineer", LevelRank = 2 },
                new Designation { OfficeId = lhr.OfficeId, DesignationCode = "HRM", DesignationName = "HR Manager", LevelRank = 4 },
                new Designation { OfficeId = lhr.OfficeId, DesignationCode = "SSE", DesignationName = "Senior Software Engineer", LevelRank = 3 },
                new Designation { OfficeId = lhr.OfficeId, DesignationCode = "SE", DesignationName = "Software Engineer", LevelRank = 2 }
            );
            await db.SaveChangesAsync();
        }

        // 4. N-Level Pages
        if (!await db.Pages.IgnoreQueryFilters().AnyAsync())
        {
            var dash = new Page { PageKey = "dashboard", PageTitle = "Dashboard", RoutePath = "/dashboard", IconName = "LayoutDashboard", DisplayOrder = 1, IsMenuVisible = true };
            var hr = new Page { PageKey = "hr", PageTitle = "Human Resources", RoutePath = null, IconName = "Users", DisplayOrder = 2, IsMenuVisible = true };
            var self = new Page { PageKey = "self_service", PageTitle = "My Profile", RoutePath = "/my-profile", IconName = "UserCircle", DisplayOrder = 3, IsMenuVisible = true };
            var users = new Page { PageKey = "admin.users", PageTitle = "User Management", RoutePath = "/admin/users", IconName = "KeyRound", DisplayOrder = 4, IsMenuVisible = true };
            var admin = new Page { PageKey = "admin", PageTitle = "Administration", RoutePath = null, IconName = "ShieldCheck", DisplayOrder = 5, IsMenuVisible = true };
            db.Pages.AddRange(dash, hr, self, users, admin);
            await db.SaveChangesAsync();

            var emp = new Page { ParentPageId = hr.PageId, PageKey = "hr.employees", PageTitle = "Employees", RoutePath = "/employees", IconName = "UserCheck", DisplayOrder = 1, IsMenuVisible = true };
            var dept = new Page { ParentPageId = hr.PageId, PageKey = "hr.departments", PageTitle = "Departments", RoutePath = "/departments", IconName = "Building2", DisplayOrder = 2, IsMenuVisible = true };
            var desig = new Page { ParentPageId = hr.PageId, PageKey = "hr.designations", PageTitle = "Designations", RoutePath = "/designations", IconName = "Award", DisplayOrder = 3, IsMenuVisible = true };
            var payroll = new Page { ParentPageId = hr.PageId, PageKey = "hr.payroll", PageTitle = "Monthly Payroll", RoutePath = "/payroll", IconName = "Landmark", DisplayOrder = 4, IsMenuVisible = true };

            var offices = new Page { ParentPageId = admin.PageId, PageKey = "admin.offices", PageTitle = "Offices", RoutePath = "/admin/offices", IconName = "Building", DisplayOrder = 1, IsMenuVisible = true };
            var pages = new Page { ParentPageId = admin.PageId, PageKey = "admin.pages", PageTitle = "Page Tree", RoutePath = "/admin/pages", IconName = "FolderTree", DisplayOrder = 2, IsMenuVisible = true };
            var perms = new Page { ParentPageId = admin.PageId, PageKey = "admin.permissions", PageTitle = "Role Permissions", RoutePath = "/admin/permissions", IconName = "Lock", DisplayOrder = 3, IsMenuVisible = true };
            var audit = new Page { ParentPageId = admin.PageId, PageKey = "admin.audit", PageTitle = "Audit Logs", RoutePath = "/admin/audit-logs", IconName = "FileSearch", DisplayOrder = 4, IsMenuVisible = true };

            db.Pages.AddRange(emp, dept, desig, payroll, offices, pages, perms, audit);
            await db.SaveChangesAsync();

            db.Pages.AddRange(
                new Page { ParentPageId = emp.PageId, PageKey = "hr.employees.onboarding", PageTitle = "Onboarding", RoutePath = "/employees/new", IconName = "UserPlus", DisplayOrder = 1, IsMenuVisible = true },
                new Page { ParentPageId = emp.PageId, PageKey = "hr.employees.salary", PageTitle = "Salary & Banking", RoutePath = "/employees/salary", IconName = "Landmark", DisplayOrder = 2, IsMenuVisible = true }
            );
            await db.SaveChangesAsync();
        }

        // 5. RolePagePermissions
        if (!await db.RolePagePermissions.AnyAsync())
        {
            var allPages = await db.Pages.IgnoreQueryFilters().ToListAsync();
            foreach (var p in allPages)
            {
                db.RolePagePermissions.Add(new RolePagePermission
                {
                    OfficeId = null, RoleId = 1, PageId = p.PageId,
                    CanView = true, CanCreate = true, CanEdit = true, CanDelete = true, CanExport = true
                });

                foreach (var oid in new[] { isb.OfficeId, lhr.OfficeId })
                {
                    db.RolePagePermissions.Add(new RolePagePermission
                    {
                        OfficeId = oid, RoleId = 2, PageId = p.PageId,
                        CanView = p.PageKey is "dashboard" or "hr" or "hr.employees" or "hr.employees.onboarding" or "hr.employees.salary" or "hr.departments" or "hr.designations" or "self_service" or "admin" or "admin.users" or "admin.audit",
                        CanCreate = p.PageKey is "hr.employees" or "hr.employees.onboarding" or "hr.departments" or "hr.designations" or "admin.users",
                        CanEdit = p.PageKey is "hr.employees" or "hr.employees.salary" or "hr.departments" or "hr.designations" or "self_service" or "admin.users",
                        CanDelete = p.PageKey is "hr.employees" or "hr.departments" or "hr.designations",
                        CanExport = p.PageKey is "hr.employees" or "hr.employees.salary" or "admin.audit"
                    });

                    db.RolePagePermissions.Add(new RolePagePermission
                    {
                        OfficeId = oid, RoleId = 3, PageId = p.PageId,
                        CanView = p.PageKey is "dashboard" or "self_service",
                        CanCreate = false,
                        CanEdit = p.PageKey == "self_service",
                        CanDelete = false,
                        CanExport = false
                    });
                }
            }
            await db.SaveChangesAsync();
        }

        // 6. Users
        var passwordHash = BCrypt.Net.BCrypt.HashPassword("Admin@12345!");
        if (!await db.Users.IgnoreQueryFilters().AnyAsync())
        {
            db.Users.AddRange(
                new User { OfficeId = isb.OfficeId, RoleId = 1, Email = "superadmin@enterprise.local", FullName = "Tariq Mahmood (SuperAdmin)", PasswordHash = passwordHash, IsActive = true },
                new User { OfficeId = isb.OfficeId, RoleId = 2, Email = "admin.isb@enterprise.local", FullName = "Ayesha Khan (ISB Admin)", PasswordHash = passwordHash, IsActive = true },
                new User { OfficeId = lhr.OfficeId, RoleId = 2, Email = "admin.lhr@enterprise.local", FullName = "Bilal Ahmed (LHR Admin)", PasswordHash = passwordHash, IsActive = true },
                new User { OfficeId = isb.OfficeId, RoleId = 3, Email = "employee.isb@enterprise.local", FullName = "Zainab Fatima", PasswordHash = passwordHash, IsActive = true },
                new User { OfficeId = lhr.OfficeId, RoleId = 3, Email = "employee.lhr@enterprise.local", FullName = "Hamza Raza", PasswordHash = passwordHash, IsActive = true }
            );
            await db.SaveChangesAsync();
        }

        // 7. Sample Employees
        if (!await db.Employees.IgnoreQueryFilters().AnyAsync())
        {
            var isbEng = await db.Departments.IgnoreQueryFilters().FirstAsync(d => d.OfficeId == isb.OfficeId && d.DepartmentCode == "ENG");
            var lhrEng = await db.Departments.IgnoreQueryFilters().FirstAsync(d => d.OfficeId == lhr.OfficeId && d.DepartmentCode == "ENG");
            var isbSse = await db.Designations.IgnoreQueryFilters().FirstAsync(d => d.OfficeId == isb.OfficeId && d.DesignationCode == "SSE");
            var lhrSe = await db.Designations.IgnoreQueryFilters().FirstAsync(d => d.OfficeId == lhr.OfficeId && d.DesignationCode == "SE");
            var isbEmpUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "employee.isb@enterprise.local");
            var lhrEmpUser = await db.Users.IgnoreQueryFilters().FirstAsync(u => u.Email == "employee.lhr@enterprise.local");

            db.Employees.AddRange(
                new Employee
                {
                    OfficeId = isb.OfficeId, EmployeeCode = "EMP-ISB-001", FullName = "Zainab Fatima", FatherOrSpouseName = "Muhammad Farooq",
                    CNIC = "61101-4829103-2", DateOfBirth = new DateOnly(1995, 4, 12), Gender = "Female", MaritalStatus = "Single", BloodGroup = "O+",
                    PersonalEmail = "zainab.personal@example.com", OfficialEmail = "employee.isb@enterprise.local", PhoneNumber = "+92-300-5550101",
                    EmergencyContactName = "Muhammad Farooq", EmergencyContactPhone = "+92-300-5550199",
                    CurrentAddress = "House 12, Street 5, F-8/3, Islamabad", PermanentAddress = "House 12, Street 5, F-8/3, Islamabad",
                    City = "Islamabad", Country = "Pakistan", DepartmentId = isbEng.DepartmentId, DesignationId = isbSse.DesignationId,
                    EmploymentType = "Full-Time", JoiningDate = new DateOnly(2023, 2, 1), EmploymentStatus = "Active",
                    BankName = "Meezan Bank", BankBranchCode = "0301", BankAccountTitle = "Zainab Fatima", BankAccountNumber = "PK36MEZN0003010104567890",
                    BasicSalary = 240000m, Allowances = 45000m, TaxStatus = "Filer", NTN = "4829103-1", UserId = isbEmpUser.UserId
                },
                new Employee
                {
                    OfficeId = lhr.OfficeId, EmployeeCode = "EMP-LHR-001", FullName = "Hamza Raza", FatherOrSpouseName = "Raza Ullah",
                    CNIC = "35202-7712345-1", DateOfBirth = new DateOnly(1997, 9, 22), Gender = "Male", MaritalStatus = "Married", BloodGroup = "B+",
                    PersonalEmail = "hamza.personal@example.com", OfficialEmail = "employee.lhr@enterprise.local", PhoneNumber = "+92-321-5550202",
                    EmergencyContactName = "Sana Raza", EmergencyContactPhone = "+92-321-5550299",
                    CurrentAddress = "Apartment 4B, Askari XI, Lahore", PermanentAddress = "Apartment 4B, Askari XI, Lahore",
                    City = "Lahore", Country = "Pakistan", DepartmentId = lhrEng.DepartmentId, DesignationId = lhrSe.DesignationId,
                    EmploymentType = "Full-Time", JoiningDate = new DateOnly(2024, 1, 15), EmploymentStatus = "Active",
                    BankName = "HBL", BankBranchCode = "1142", BankAccountTitle = "Hamza Raza", BankAccountNumber = "PK88HABB0011427900123456",
                    BasicSalary = 180000m, Allowances = 30000m, TaxStatus = "Filer", NTN = "7712345-4", UserId = lhrEmpUser.UserId
                }
            );
            await db.SaveChangesAsync();
        }

        await EnsureEmployeeSelfServicePagesAsync(db);
    }

    private static async Task EnsureEmployeeSelfServicePagesAsync(AppDbContext db)
    {
        var selfParent = await db.Pages.IgnoreQueryFilters().FirstOrDefaultAsync(p => !p.IsDeleted && p.PageKey == "self_service");
        var parentId = selfParent?.PageId;

        var desiredPages = new[]
        {
            new { Key = "self_service.payslips", Title = "My Pay Slips", Route = "/my-payslips", Icon = "Receipt", Order = 1 },
            new { Key = "self_service.attendance", Title = "Attendance", Route = "/attendance", Icon = "CalendarCheck", Order = 2 },
        };

        var addedPages = new List<Page>();
        foreach (var item in desiredPages)
        {
            var exists = await db.Pages.IgnoreQueryFilters().AnyAsync(p => !p.IsDeleted && p.PageKey == item.Key);
            if (!exists)
            {
                var p = new Page
                {
                    ParentPageId = parentId,
                    PageKey = item.Key,
                    PageTitle = item.Title,
                    RoutePath = item.Route,
                    IconName = item.Icon,
                    DisplayOrder = item.Order,
                    IsActive = true,
                    IsMenuVisible = true
                };
                db.Pages.Add(p);
                addedPages.Add(p);
            }
        }

        if (addedPages.Count > 0)
        {
            await db.SaveChangesAsync();
            var officeIds = await db.Offices.IgnoreQueryFilters().Where(o => !o.IsDeleted).Select(o => o.OfficeId).ToListAsync();
            foreach (var p in addedPages)
            {
                db.RolePagePermissions.Add(new RolePagePermission
                {
                    OfficeId = null, RoleId = 1, PageId = p.PageId,
                    CanView = true, CanCreate = true, CanEdit = true, CanDelete = true, CanExport = true
                });

                foreach (var oid in officeIds)
                {
                    db.RolePagePermissions.Add(new RolePagePermission
                    {
                        OfficeId = oid, RoleId = 2, PageId = p.PageId,
                        CanView = true, CanCreate = true, CanEdit = true, CanDelete = false, CanExport = true
                    });
                    db.RolePagePermissions.Add(new RolePagePermission
                    {
                        OfficeId = oid, RoleId = 3, PageId = p.PageId,
                        CanView = true, CanCreate = p.PageKey == "self_service.attendance", CanEdit = false, CanDelete = false, CanExport = p.PageKey == "self_service.payslips"
                    });
                }
            }
            await db.SaveChangesAsync();
        }
    }

    private static async Task EnsureAttendanceTableAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlServer()) return;
        const string sql = """
            IF OBJECT_ID(N'dbo.AttendanceRecords', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.AttendanceRecords (
                    AttendanceId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AttendanceRecords PRIMARY KEY,
                    OfficeId INT NOT NULL CONSTRAINT FK_AttendanceRecords_Offices FOREIGN KEY REFERENCES dbo.Offices(OfficeId),
                    EmployeeId INT NOT NULL CONSTRAINT FK_AttendanceRecords_Employees FOREIGN KEY REFERENCES dbo.Employees(EmployeeId),
                    AttendanceDate DATE NOT NULL,
                    CheckInUtc DATETIME2 NULL,
                    CheckOutUtc DATETIME2 NULL,
                    Status NVARCHAR(30) NOT NULL,
                    Remarks NVARCHAR(300) NULL,
                    CreatedAt DATETIME2 NOT NULL CONSTRAINT DF_AttendanceRecords_CreatedAt DEFAULT SYSUTCDATETIME(),
                    CreatedBy INT NULL,
                    UpdatedAt DATETIME2 NULL,
                    UpdatedBy INT NULL,
                    IsDeleted BIT NOT NULL CONSTRAINT DF_AttendanceRecords_IsDeleted DEFAULT 0
                );
                CREATE UNIQUE INDEX IX_AttendanceRecords_EmployeeId_AttendanceDate ON dbo.AttendanceRecords(EmployeeId, AttendanceDate);
            END
            """;
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureUserCreationAndEmailLogsAsync(AppDbContext db)
    {
        if (!db.Database.IsSqlServer()) return;
        const string sql = """
            IF COL_LENGTH(N'dbo.Users', N'CreationType') IS NULL
            BEGIN
                ALTER TABLE dbo.Users
                ADD CreationType NVARCHAR(50) NOT NULL
                CONSTRAINT DF_Users_CreationType DEFAULT N'Super Admin Created';
            END

            IF OBJECT_ID(N'dbo.EmailDeliveryLogs', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.EmailDeliveryLogs (
                    EmailLogId BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_EmailDeliveryLogs PRIMARY KEY,
                    OfficeId INT NULL,
                    UserId INT NULL,
                    EmployeeId INT NULL,
                    RecipientEmail NVARCHAR(150) NOT NULL,
                    Subject NVARCHAR(250) NOT NULL,
                    Status NVARCHAR(30) NOT NULL,
                    ProviderMessageId NVARCHAR(120) NULL,
                    ErrorMessage NVARCHAR(1000) NULL,
                    CreatedAtUtc DATETIME2 NOT NULL CONSTRAINT DF_EmailDeliveryLogs_CreatedAtUtc DEFAULT SYSUTCDATETIME(),
                    CreatedBy INT NULL
                );
                CREATE INDEX IX_EmailDeliveryLogs_CreatedAtUtc ON dbo.EmailDeliveryLogs(CreatedAtUtc DESC);
            END
            """;
        await db.Database.ExecuteSqlRawAsync(sql);
    }

    private static async Task EnsureStoredProcedureAsync(AppDbContext db)
    {
        const string sql = """
            IF OBJECT_ID(N'dbo.usp_GetAuthorizedPageTree', N'P') IS NULL
            BEGIN
                EXEC(N'
                CREATE PROCEDURE dbo.usp_GetAuthorizedPageTree
                    @RoleId   INT,
                    @OfficeId INT = NULL
                AS
                BEGIN
                    SET NOCOUNT ON;
                    ;WITH EffectivePermissions AS (
                        SELECT
                            p.PageId, p.ParentPageId, p.PageKey, p.PageTitle, p.RoutePath, p.IconName,
                            p.DisplayOrder, p.IsMenuVisible,
                            CAST(COALESCE(rppOffice.CanView,   rppGlobal.CanView,   CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanView,
                            CAST(COALESCE(rppOffice.CanCreate, rppGlobal.CanCreate, CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanCreate,
                            CAST(COALESCE(rppOffice.CanEdit,   rppGlobal.CanEdit,   CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanEdit,
                            CAST(COALESCE(rppOffice.CanDelete, rppGlobal.CanDelete, CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanDelete,
                            CAST(COALESCE(rppOffice.CanExport, rppGlobal.CanExport, CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanExport
                        FROM dbo.Pages p
                        LEFT JOIN dbo.RolePagePermissions rppOffice ON rppOffice.PageId = p.PageId AND rppOffice.RoleId = @RoleId AND rppOffice.OfficeId = @OfficeId
                        LEFT JOIN dbo.RolePagePermissions rppGlobal ON rppGlobal.PageId = p.PageId AND rppGlobal.RoleId = @RoleId AND rppGlobal.OfficeId IS NULL
                        WHERE p.IsDeleted = 0 AND p.IsActive = 1
                    ),
                    PageTreeCTE AS (
                        SELECT ep.*, 0 AS TreeLevel,
                            CAST(RIGHT(''00000'' + CAST(ep.DisplayOrder AS VARCHAR(10)), 5) + ''_'' + CAST(ep.PageId AS VARCHAR(10)) AS NVARCHAR(500)) AS SortPath
                        FROM EffectivePermissions ep WHERE ep.ParentPageId IS NULL
                        UNION ALL
                        SELECT child.*, parent.TreeLevel + 1 AS TreeLevel,
                            CAST(parent.SortPath + N''/'' + RIGHT(''00000'' + CAST(child.DisplayOrder AS VARCHAR(10)), 5) + ''_'' + CAST(child.PageId AS VARCHAR(10)) AS NVARCHAR(500)) AS SortPath
                        FROM EffectivePermissions child
                        INNER JOIN PageTreeCTE parent ON child.ParentPageId = parent.PageId
                    )
                    SELECT PageId, ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible,
                           CanView, CanCreate, CanEdit, CanDelete, CanExport, TreeLevel, SortPath
                    FROM PageTreeCTE WHERE CanView = 1 ORDER BY SortPath OPTION (MAXRECURSION 100);
                END
                ');
            END
            """;
        await db.Database.ExecuteSqlRawAsync(sql);
    }
}
