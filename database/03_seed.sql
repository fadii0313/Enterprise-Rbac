-- ============================================================================
-- Enterprise Multi-Office Employee & N-Level RBAC Management System
-- 03_seed.sql - Idempotent Seed Script
-- ============================================================================

USE EnterpriseRbacDb;
GO

SET NOCOUNT ON;

-- ============================================================================
-- 1. Seed Fixed 3 Roles (SuperAdmin=1, Admin=2, Employee=3)
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleId = 1)
    INSERT INTO dbo.Roles (RoleId, RoleName, Description, IsSystemRole)
    VALUES (1, N'SuperAdmin', N'Global unrestricted administrator across all offices with unmasked PII access.', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleId = 2)
    INSERT INTO dbo.Roles (RoleId, RoleName, Description, IsSystemRole)
    VALUES (2, N'Admin', N'Office-scoped HR and operational administrator with masked sensitive PII.', 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleId = 3)
    INSERT INTO dbo.Roles (RoleId, RoleName, Description, IsSystemRole)
    VALUES (3, N'Employee', N'Office-scoped self-service employee role.', 1);
GO

-- ============================================================================
-- 2. Seed Offices (Islamabad Head Office & Lahore Regional Office)
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Offices WHERE OfficeCode = N'OFF-ISB-01')
BEGIN
    INSERT INTO dbo.Offices (OfficeCode, OfficeName, City, Country, Address, Phone, Email, TimeZone, CurrencyCode, IsHeadOffice, IsActive)
    VALUES (N'OFF-ISB-01', N'Islamabad Head Office', N'Islamabad', N'Pakistan', N'Plot 14, Sector G-6/3, Constitution Avenue', N'+92-51-111-000-101', N'isb@enterprise-rbac.local', N'Asia/Karachi', N'PKR', 1, 1);
END

IF NOT EXISTS (SELECT 1 FROM dbo.Offices WHERE OfficeCode = N'OFF-LHR-01')
BEGIN
    INSERT INTO dbo.Offices (OfficeCode, OfficeName, City, Country, Address, Phone, Email, TimeZone, CurrencyCode, IsHeadOffice, IsActive)
    VALUES (N'OFF-LHR-01', N'Lahore Regional Office', N'Lahore', N'Pakistan', N'45-A, Gulberg III, Main Boulevard', N'+92-42-111-000-202', N'lhr@enterprise-rbac.local', N'Asia/Karachi', N'PKR', 0, 1);
END
GO

DECLARE @IsbOfficeId INT = (SELECT OfficeId FROM dbo.Offices WHERE OfficeCode = N'OFF-ISB-01');
DECLARE @LhrOfficeId INT = (SELECT OfficeId FROM dbo.Offices WHERE OfficeCode = N'OFF-LHR-01');

-- ============================================================================
-- 3. Seed Departments & Designations per Office
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE OfficeId = @IsbOfficeId AND DepartmentCode = N'HR')
    INSERT INTO dbo.Departments (OfficeId, DepartmentCode, DepartmentName, Description) VALUES
    (@IsbOfficeId, N'HR',  N'Human Resources', N'People operations and talent management'),
    (@IsbOfficeId, N'ENG', N'Engineering', N'Software architecture and platform engineering'),
    (@IsbOfficeId, N'FIN', N'Finance & Accounts', N'Payroll, tax compliance, and treasury');

IF NOT EXISTS (SELECT 1 FROM dbo.Departments WHERE OfficeId = @LhrOfficeId AND DepartmentCode = N'HR')
    INSERT INTO dbo.Departments (OfficeId, DepartmentCode, DepartmentName, Description) VALUES
    (@LhrOfficeId, N'HR',  N'Human Resources', N'Regional HR operations'),
    (@LhrOfficeId, N'ENG', N'Engineering', N'Regional product engineering'),
    (@LhrOfficeId, N'OPS', N'Operations', N'Regional business operations');

IF NOT EXISTS (SELECT 1 FROM dbo.Designations WHERE OfficeId = @IsbOfficeId AND DesignationCode = N'DIR')
    INSERT INTO dbo.Designations (OfficeId, DesignationCode, DesignationName, LevelRank) VALUES
    (@IsbOfficeId, N'DIR', N'Director', 5),
    (@IsbOfficeId, N'HRM', N'HR Manager', 4),
    (@IsbOfficeId, N'SSE', N'Senior Software Engineer', 3),
    (@IsbOfficeId, N'SE',  N'Software Engineer', 2);

IF NOT EXISTS (SELECT 1 FROM dbo.Designations WHERE OfficeId = @LhrOfficeId AND DesignationCode = N'HRM')
    INSERT INTO dbo.Designations (OfficeId, DesignationCode, DesignationName, LevelRank) VALUES
    (@LhrOfficeId, N'HRM', N'HR Manager', 4),
    (@LhrOfficeId, N'SSE', N'Senior Software Engineer', 3),
    (@LhrOfficeId, N'SE',  N'Software Engineer', 2);

-- ============================================================================
-- 4. Seed N-Level Pages Hierarchy (Up to 3+ Levels)
-- ============================================================================
IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'dashboard')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (NULL, N'dashboard', N'Dashboard', N'/dashboard', N'LayoutDashboard', 1, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'hr')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (NULL, N'hr', N'Human Resources', NULL, N'Users', 2, 1);

DECLARE @HrPageId INT = (SELECT PageId FROM dbo.Pages WHERE PageKey = N'hr');

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'hr.employees')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@HrPageId, N'hr.employees', N'Employees', N'/employees', N'UserCheck', 1, 1);

DECLARE @EmpPageId INT = (SELECT PageId FROM dbo.Pages WHERE PageKey = N'hr.employees');

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'hr.employees.onboarding')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@EmpPageId, N'hr.employees.onboarding', N'Onboarding', N'/employees/new', N'UserPlus', 1, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'hr.employees.salary')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@EmpPageId, N'hr.employees.salary', N'Salary & Banking', N'/employees/salary', N'Landmark', 2, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'hr.departments')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@HrPageId, N'hr.departments', N'Departments', N'/departments', N'Building2', 2, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'hr.designations')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@HrPageId, N'hr.designations', N'Designations', N'/designations', N'Award', 3, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'self_service')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (NULL, N'self_service', N'My Profile', N'/my-profile', N'UserCircle', 3, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'admin')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (NULL, N'admin', N'Administration', NULL, N'ShieldCheck', 4, 1);

DECLARE @AdminPageId INT = (SELECT PageId FROM dbo.Pages WHERE PageKey = N'admin');

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'admin.offices')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@AdminPageId, N'admin.offices', N'Offices', N'/admin/offices', N'Building', 1, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'admin.users')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@AdminPageId, N'admin.users', N'Users', N'/admin/users', N'KeyRound', 2, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'admin.pages')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@AdminPageId, N'admin.pages', N'Page Tree', N'/admin/pages', N'FolderTree', 3, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'admin.permissions')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@AdminPageId, N'admin.permissions', N'Role Permissions', N'/admin/permissions', N'Lock', 4, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Pages WHERE PageKey = N'admin.audit')
    INSERT INTO dbo.Pages (ParentPageId, PageKey, PageTitle, RoutePath, IconName, DisplayOrder, IsMenuVisible)
    VALUES (@AdminPageId, N'admin.audit', N'Audit Logs', N'/admin/audit-logs', N'FileSearch', 5, 1);

-- ============================================================================
-- 5. Seed Default RolePagePermissions
--    SuperAdmin (RoleId=1, OfficeId=NULL): Full access to all pages
--    Admin (RoleId=2, per Office): Full HR & Dashboard, no Admin.Offices/Pages/Permissions
--    Employee (RoleId=3, per Office): Dashboard & My Profile only
-- ============================================================================
INSERT INTO dbo.RolePagePermissions (OfficeId, RoleId, PageId, CanView, CanCreate, CanEdit, CanDelete, CanExport)
SELECT NULL, 1, p.PageId, 1, 1, 1, 1, 1
FROM dbo.Pages p
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.RolePagePermissions r
    WHERE r.OfficeId IS NULL AND r.RoleId = 1 AND r.PageId = p.PageId
);

-- Seed Admin & Employee permissions for ISB and LHR
DECLARE @OfficeCursor TABLE (OfficeId INT);
INSERT INTO @OfficeCursor VALUES (@IsbOfficeId), (@LhrOfficeId);

INSERT INTO dbo.RolePagePermissions (OfficeId, RoleId, PageId, CanView, CanCreate, CanEdit, CanDelete, CanExport)
SELECT o.OfficeId, 2, p.PageId,
    CASE WHEN p.PageKey IN (N'dashboard', N'hr', N'hr.employees', N'hr.employees.onboarding', N'hr.employees.salary', N'hr.departments', N'hr.designations', N'self_service', N'admin', N'admin.users', N'admin.audit') THEN 1 ELSE 0 END,
    CASE WHEN p.PageKey IN (N'hr.employees', N'hr.employees.onboarding', N'hr.departments', N'hr.designations', N'admin.users') THEN 1 ELSE 0 END,
    CASE WHEN p.PageKey IN (N'hr.employees', N'hr.employees.salary', N'hr.departments', N'hr.designations', N'self_service', N'admin.users') THEN 1 ELSE 0 END,
    CASE WHEN p.PageKey IN (N'hr.employees', N'hr.departments', N'hr.designations') THEN 1 ELSE 0 END,
    CASE WHEN p.PageKey IN (N'hr.employees', N'hr.employees.salary', N'admin.audit') THEN 1 ELSE 0 END
FROM @OfficeCursor o
CROSS JOIN dbo.Pages p
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.RolePagePermissions r
    WHERE r.OfficeId = o.OfficeId AND r.RoleId = 2 AND r.PageId = p.PageId
);

INSERT INTO dbo.RolePagePermissions (OfficeId, RoleId, PageId, CanView, CanCreate, CanEdit, CanDelete, CanExport)
SELECT o.OfficeId, 3, p.PageId,
    CASE WHEN p.PageKey IN (N'dashboard', N'self_service') THEN 1 ELSE 0 END,
    0,
    CASE WHEN p.PageKey = N'self_service' THEN 1 ELSE 0 END,
    0,
    0
FROM @OfficeCursor o
CROSS JOIN dbo.Pages p
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.RolePagePermissions r
    WHERE r.OfficeId = o.OfficeId AND r.RoleId = 3 AND r.PageId = p.PageId
);

-- ============================================================================
-- 6. Seed Default Users (BCrypt hashes for 'Admin@12345!')
--    Note: The .NET API Startup Seeder also ensures these hashes are valid BCrypt
--    if the database is initialized via EF Core or SQL scripts.
-- ============================================================================
DECLARE @DefaultHash NVARCHAR(256) = N'$2a$12$KIXQ1qJ8xR2nQ7Q/Z9k1ye4K0k5xM9vU8R5cW3b2V1a0s9d8f7g6h';

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'superadmin@enterprise.local')
    INSERT INTO dbo.Users (OfficeId, RoleId, Email, FullName, PasswordHash, IsActive)
    VALUES (@IsbOfficeId, 1, N'superadmin@enterprise.local', N'Tariq Mahmood (SuperAdmin)', @DefaultHash, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'admin.isb@enterprise.local')
    INSERT INTO dbo.Users (OfficeId, RoleId, Email, FullName, PasswordHash, IsActive)
    VALUES (@IsbOfficeId, 2, N'admin.isb@enterprise.local', N'Ayesha Khan (ISB Admin)', @DefaultHash, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'admin.lhr@enterprise.local')
    INSERT INTO dbo.Users (OfficeId, RoleId, Email, FullName, PasswordHash, IsActive)
    VALUES (@LhrOfficeId, 2, N'admin.lhr@enterprise.local', N'Bilal Ahmed (LHR Admin)', @DefaultHash, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'employee.isb@enterprise.local')
    INSERT INTO dbo.Users (OfficeId, RoleId, Email, FullName, PasswordHash, IsActive)
    VALUES (@IsbOfficeId, 3, N'employee.isb@enterprise.local', N'Zainab Fatima', @DefaultHash, 1);

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Email = N'employee.lhr@enterprise.local')
    INSERT INTO dbo.Users (OfficeId, RoleId, Email, FullName, PasswordHash, IsActive)
    VALUES (@LhrOfficeId, 3, N'employee.lhr@enterprise.local', N'Hamza Raza', @DefaultHash, 1);

-- ============================================================================
-- 7. Seed Sample Employees
-- ============================================================================
DECLARE @IsbEngDept INT = (SELECT DepartmentId FROM dbo.Departments WHERE OfficeId = @IsbOfficeId AND DepartmentCode = N'ENG');
DECLARE @IsbHrDept  INT = (SELECT DepartmentId FROM dbo.Departments WHERE OfficeId = @IsbOfficeId AND DepartmentCode = N'HR');
DECLARE @LhrEngDept INT = (SELECT DepartmentId FROM dbo.Departments WHERE OfficeId = @LhrOfficeId AND DepartmentCode = N'ENG');

DECLARE @IsbSseDesig INT = (SELECT DesignationId FROM dbo.Designations WHERE OfficeId = @IsbOfficeId AND DesignationCode = N'SSE');
DECLARE @IsbHrmDesig INT = (SELECT DesignationId FROM dbo.Designations WHERE OfficeId = @IsbOfficeId AND DesignationCode = N'HRM');
DECLARE @LhrSeDesig  INT = (SELECT DesignationId FROM dbo.Designations WHERE OfficeId = @LhrOfficeId AND DesignationCode = N'SE');

DECLARE @IsbEmpUserId INT = (SELECT UserId FROM dbo.Users WHERE Email = N'employee.isb@enterprise.local');
DECLARE @LhrEmpUserId INT = (SELECT UserId FROM dbo.Users WHERE Email = N'employee.lhr@enterprise.local');

IF NOT EXISTS (SELECT 1 FROM dbo.Employees WHERE EmployeeCode = N'EMP-ISB-001')
    INSERT INTO dbo.Employees (
        OfficeId, EmployeeCode, FullName, FatherOrSpouseName, CNIC, DateOfBirth, Gender, MaritalStatus, BloodGroup,
        PersonalEmail, OfficialEmail, PhoneNumber, EmergencyContactName, EmergencyContactPhone,
        CurrentAddress, PermanentAddress, City, Country, DepartmentId, DesignationId,
        EmploymentType, JoiningDate, EmploymentStatus, BankName, BankBranchCode, BankAccountTitle, BankAccountNumber,
        BasicSalary, Allowances, TaxStatus, NTN, UserId
    )
    VALUES (
        @IsbOfficeId, N'EMP-ISB-001', N'Zainab Fatima', N'Muhammad Farooq', N'61101-4829103-2', '1995-04-12', N'Female', N'Single', N'O+',
        N'zainab.personal@example.com', N'employee.isb@enterprise.local', N'+92-300-5550101', N'Muhammad Farooq', N'+92-300-5550199',
        N'House 12, Street 5, F-8/3, Islamabad', N'House 12, Street 5, F-8/3, Islamabad', N'Islamabad', N'Pakistan', @IsbEngDept, @IsbSseDesig,
        N'Full-Time', '2023-02-01', N'Active', N'Meezan Bank', N'0301', N'Zainab Fatima', N'PK36MEZN0003010104567890',
        240000.00, 45000.00, N'Filer', N'4829103-1', @IsbEmpUserId
    );

IF NOT EXISTS (SELECT 1 FROM dbo.Employees WHERE EmployeeCode = N'EMP-LHR-001')
    INSERT INTO dbo.Employees (
        OfficeId, EmployeeCode, FullName, FatherOrSpouseName, CNIC, DateOfBirth, Gender, MaritalStatus, BloodGroup,
        PersonalEmail, OfficialEmail, PhoneNumber, EmergencyContactName, EmergencyContactPhone,
        CurrentAddress, PermanentAddress, City, Country, DepartmentId, DesignationId,
        EmploymentType, JoiningDate, EmploymentStatus, BankName, BankBranchCode, BankAccountTitle, BankAccountNumber,
        BasicSalary, Allowances, TaxStatus, NTN, UserId
    )
    VALUES (
        @LhrOfficeId, N'EMP-LHR-001', N'Hamza Raza', N'Raza Ullah', N'35202-7712345-1', '1997-09-22', N'Male', N'Married', N'B+',
        N'hamza.personal@example.com', N'employee.lhr@enterprise.local', N'+92-321-5550202', N'Sana Raza', N'+92-321-5550299',
        N'Apartment 4B, Askari XI, Lahore', N'Apartment 4B, Askari XI, Lahore', N'Lahore', N'Pakistan', @LhrEngDept, @LhrSeDesig,
        N'Full-Time', '2024-01-15', N'Active', N'HBL', N'1142', N'Hamza Raza', N'PK88HABB0011427900123456',
        180000.00, 30000.00, N'Filer', N'7712345-4', @LhrEmpUserId
    );
GO
