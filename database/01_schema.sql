-- ============================================================================
-- Enterprise Multi-Office Employee & N-Level RBAC Management System
-- 01_schema.sql - Microsoft SQL Server (T-SQL) DDL
-- ============================================================================

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF DB_ID(N'EnterpriseRbacDb') IS NULL
BEGIN
    CREATE DATABASE EnterpriseRbacDb;
END
GO

USE EnterpriseRbacDb;
GO

-- ============================================================================
-- 1. dbo.Offices
-- ============================================================================
IF OBJECT_ID(N'dbo.Offices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Offices (
        OfficeId        INT IDENTITY(1,1) NOT NULL,
        OfficeCode      NVARCHAR(32)      NOT NULL,
        OfficeName      NVARCHAR(150)     NOT NULL,
        City            NVARCHAR(100)     NOT NULL,
        Country         NVARCHAR(100)     NOT NULL,
        Address         NVARCHAR(300)     NOT NULL,
        Phone           NVARCHAR(30)      NULL,
        Email           NVARCHAR(150)     NULL,
        TimeZone        NVARCHAR(80)      NOT NULL CONSTRAINT DF_Offices_TimeZone DEFAULT (N'Asia/Karachi'),
        CurrencyCode    NVARCHAR(10)      NOT NULL CONSTRAINT DF_Offices_CurrencyCode DEFAULT (N'PKR'),
        IsHeadOffice    BIT               NOT NULL CONSTRAINT DF_Offices_IsHeadOffice DEFAULT (0),
        IsActive        BIT               NOT NULL CONSTRAINT DF_Offices_IsActive DEFAULT (1),
        CreatedAt       DATETIME2(3)      NOT NULL CONSTRAINT DF_Offices_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy       INT               NULL,
        UpdatedAt       DATETIME2(3)      NULL,
        UpdatedBy       INT               NULL,
        IsDeleted       BIT               NOT NULL CONSTRAINT DF_Offices_IsDeleted DEFAULT (0),
        CONSTRAINT PK_Offices PRIMARY KEY CLUSTERED (OfficeId),
        CONSTRAINT UQ_Offices_OfficeCode UNIQUE (OfficeCode)
    );
END
GO

-- ============================================================================
-- 2. dbo.Roles (Strictly 3 Roles: SuperAdmin=1, Admin=2, Employee=3)
-- ============================================================================
IF OBJECT_ID(N'dbo.Roles', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Roles (
        RoleId          INT               NOT NULL,
        RoleName        NVARCHAR(50)      NOT NULL,
        Description     NVARCHAR(250)     NOT NULL,
        IsSystemRole    BIT               NOT NULL CONSTRAINT DF_Roles_IsSystemRole DEFAULT (1),
        CONSTRAINT PK_Roles PRIMARY KEY CLUSTERED (RoleId),
        CONSTRAINT UQ_Roles_RoleName UNIQUE (RoleName),
        CONSTRAINT CK_Roles_FixedThree CHECK (RoleId IN (1, 2, 3) AND RoleName IN (N'SuperAdmin', N'Admin', N'Employee'))
    );
END
GO

-- ============================================================================
-- 3. dbo.Users
-- ============================================================================
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        UserId              INT IDENTITY(1,1) NOT NULL,
        OfficeId            INT               NOT NULL,
        RoleId              INT               NOT NULL,
        Email               NVARCHAR(150)     NOT NULL,
        FullName            NVARCHAR(150)     NOT NULL,
        PasswordHash        NVARCHAR(256)     NOT NULL,
        SecurityStamp       UNIQUEIDENTIFIER  NOT NULL CONSTRAINT DF_Users_SecurityStamp DEFAULT (NEWID()),
        IsActive            BIT               NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
        LastLoginAt         DATETIME2(3)      NULL,
        FailedLoginCount    INT               NOT NULL CONSTRAINT DF_Users_FailedLoginCount DEFAULT (0),
        LockoutEndUtc       DATETIME2(3)      NULL,
        CreatedAt           DATETIME2(3)      NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy           INT               NULL,
        UpdatedAt           DATETIME2(3)      NULL,
        UpdatedBy           INT               NULL,
        IsDeleted           BIT               NOT NULL CONSTRAINT DF_Users_IsDeleted DEFAULT (0),
        CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (UserId),
        CONSTRAINT UQ_Users_Email UNIQUE (Email),
        CONSTRAINT FK_Users_Offices FOREIGN KEY (OfficeId) REFERENCES dbo.Offices(OfficeId),
        CONSTRAINT FK_Users_Roles   FOREIGN KEY (RoleId)   REFERENCES dbo.Roles(RoleId)
    );
    CREATE NONCLUSTERED INDEX IX_Users_OfficeId_RoleId ON dbo.Users (OfficeId, RoleId) WHERE IsDeleted = 0;
END
GO

-- ============================================================================
-- 4. dbo.RefreshTokens (Rotating tokens + Reuse/Theft Detection)
-- ============================================================================
IF OBJECT_ID(N'dbo.RefreshTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RefreshTokens (
        RefreshTokenId      INT IDENTITY(1,1) NOT NULL,
        UserId              INT               NOT NULL,
        TokenHash           NVARCHAR(128)     NOT NULL,
        TokenFamilyId       UNIQUEIDENTIFIER  NOT NULL,
        ExpiresAtUtc        DATETIME2(3)      NOT NULL,
        CreatedAtUtc        DATETIME2(3)      NOT NULL CONSTRAINT DF_RefreshTokens_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        CreatedByIp         NVARCHAR(64)      NULL,
        RevokedAtUtc        DATETIME2(3)      NULL,
        ReplacedByTokenHash NVARCHAR(128)     NULL,
        RevocationReason    NVARCHAR(200)     NULL,
        CONSTRAINT PK_RefreshTokens PRIMARY KEY CLUSTERED (RefreshTokenId),
        CONSTRAINT UQ_RefreshTokens_TokenHash UNIQUE (TokenHash),
        CONSTRAINT FK_RefreshTokens_Users FOREIGN KEY (UserId) REFERENCES dbo.Users(UserId)
    );
    CREATE NONCLUSTERED INDEX IX_RefreshTokens_UserId_Family ON dbo.RefreshTokens (UserId, TokenFamilyId);
END
GO

-- ============================================================================
-- 5. dbo.RevokedTokens (Immediate JWT Access Token JTI Blacklist)
-- ============================================================================
IF OBJECT_ID(N'dbo.RevokedTokens', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RevokedTokens (
        RevokedTokenId  INT IDENTITY(1,1) NOT NULL,
        Jti             NVARCHAR(64)      NOT NULL,
        UserId          INT               NOT NULL,
        ExpiresAtUtc    DATETIME2(3)      NOT NULL,
        RevokedAtUtc    DATETIME2(3)      NOT NULL CONSTRAINT DF_RevokedTokens_RevokedAtUtc DEFAULT (SYSUTCDATETIME()),
        Reason          NVARCHAR(200)     NULL,
        CONSTRAINT PK_RevokedTokens PRIMARY KEY CLUSTERED (RevokedTokenId),
        CONSTRAINT UQ_RevokedTokens_Jti UNIQUE (Jti)
    );
    CREATE NONCLUSTERED INDEX IX_RevokedTokens_ExpiresAtUtc ON dbo.RevokedTokens (ExpiresAtUtc);
END
GO

-- ============================================================================
-- 6. dbo.Departments (Office-Scoped)
-- ============================================================================
IF OBJECT_ID(N'dbo.Departments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Departments (
        DepartmentId    INT IDENTITY(1,1) NOT NULL,
        OfficeId        INT               NOT NULL,
        DepartmentCode  NVARCHAR(32)      NOT NULL,
        DepartmentName  NVARCHAR(120)     NOT NULL,
        Description     NVARCHAR(300)     NULL,
        IsActive        BIT               NOT NULL CONSTRAINT DF_Departments_IsActive DEFAULT (1),
        CreatedAt       DATETIME2(3)      NOT NULL CONSTRAINT DF_Departments_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy       INT               NULL,
        UpdatedAt       DATETIME2(3)      NULL,
        UpdatedBy       INT               NULL,
        IsDeleted       BIT               NOT NULL CONSTRAINT DF_Departments_IsDeleted DEFAULT (0),
        CONSTRAINT PK_Departments PRIMARY KEY CLUSTERED (DepartmentId),
        CONSTRAINT UQ_Departments_Office_Code UNIQUE (OfficeId, DepartmentCode),
        CONSTRAINT FK_Departments_Offices FOREIGN KEY (OfficeId) REFERENCES dbo.Offices(OfficeId)
    );
END
GO

-- ============================================================================
-- 7. dbo.Designations (Office-Scoped)
-- ============================================================================
IF OBJECT_ID(N'dbo.Designations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Designations (
        DesignationId   INT IDENTITY(1,1) NOT NULL,
        OfficeId        INT               NOT NULL,
        DesignationCode NVARCHAR(32)      NOT NULL,
        DesignationName NVARCHAR(120)     NOT NULL,
        LevelRank       INT               NOT NULL CONSTRAINT DF_Designations_LevelRank DEFAULT (1),
        IsActive        BIT               NOT NULL CONSTRAINT DF_Designations_IsActive DEFAULT (1),
        CreatedAt       DATETIME2(3)      NOT NULL CONSTRAINT DF_Designations_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy       INT               NULL,
        UpdatedAt       DATETIME2(3)      NULL,
        UpdatedBy       INT               NULL,
        IsDeleted       BIT               NOT NULL CONSTRAINT DF_Designations_IsDeleted DEFAULT (0),
        CONSTRAINT PK_Designations PRIMARY KEY CLUSTERED (DesignationId),
        CONSTRAINT UQ_Designations_Office_Code UNIQUE (OfficeId, DesignationCode),
        CONSTRAINT FK_Designations_Offices FOREIGN KEY (OfficeId) REFERENCES dbo.Offices(OfficeId)
    );
END
GO

-- ============================================================================
-- 8. dbo.Pages (N-Level Self-Referencing Page Tree)
-- ============================================================================
IF OBJECT_ID(N'dbo.Pages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Pages (
        PageId          INT IDENTITY(1,1) NOT NULL,
        ParentPageId    INT               NULL,
        PageKey         NVARCHAR(80)      NOT NULL,
        PageTitle       NVARCHAR(120)     NOT NULL,
        RoutePath       NVARCHAR(200)     NULL,
        IconName        NVARCHAR(60)      NULL,
        DisplayOrder    INT               NOT NULL CONSTRAINT DF_Pages_DisplayOrder DEFAULT (0),
        IsActive        BIT               NOT NULL CONSTRAINT DF_Pages_IsActive DEFAULT (1),
        IsMenuVisible   BIT               NOT NULL CONSTRAINT DF_Pages_IsMenuVisible DEFAULT (1),
        CreatedAt       DATETIME2(3)      NOT NULL CONSTRAINT DF_Pages_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy       INT               NULL,
        UpdatedAt       DATETIME2(3)      NULL,
        UpdatedBy       INT               NULL,
        IsDeleted       BIT               NOT NULL CONSTRAINT DF_Pages_IsDeleted DEFAULT (0),
        CONSTRAINT PK_Pages PRIMARY KEY CLUSTERED (PageId),
        CONSTRAINT UQ_Pages_PageKey UNIQUE (PageKey),
        CONSTRAINT FK_Pages_ParentPage FOREIGN KEY (ParentPageId) REFERENCES dbo.Pages(PageId)
    );
    CREATE NONCLUSTERED INDEX IX_Pages_ParentPageId ON dbo.Pages (ParentPageId, DisplayOrder) WHERE IsDeleted = 0;
END
GO

-- ============================================================================
-- 9. dbo.RolePagePermissions (Office-Aware Permissions)
--    OfficeId IS NULL represents global/SuperAdmin or template permissions.
-- ============================================================================
IF OBJECT_ID(N'dbo.RolePagePermissions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.RolePagePermissions (
        PermissionId    INT IDENTITY(1,1) NOT NULL,
        OfficeId        INT               NULL,
        RoleId          INT               NOT NULL,
        PageId          INT               NOT NULL,
        CanView         BIT               NOT NULL CONSTRAINT DF_RPP_CanView DEFAULT (0),
        CanCreate       BIT               NOT NULL CONSTRAINT DF_RPP_CanCreate DEFAULT (0),
        CanEdit         BIT               NOT NULL CONSTRAINT DF_RPP_CanEdit DEFAULT (0),
        CanDelete       BIT               NOT NULL CONSTRAINT DF_RPP_CanDelete DEFAULT (0),
        CanExport       BIT               NOT NULL CONSTRAINT DF_RPP_CanExport DEFAULT (0),
        CreatedAt       DATETIME2(3)      NOT NULL CONSTRAINT DF_RPP_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy       INT               NULL,
        UpdatedAt       DATETIME2(3)      NULL,
        UpdatedBy       INT               NULL,
        CONSTRAINT PK_RolePagePermissions PRIMARY KEY CLUSTERED (PermissionId),
        CONSTRAINT UQ_RolePagePermissions_Office_Role_Page UNIQUE (OfficeId, RoleId, PageId),
        CONSTRAINT FK_RPP_Offices FOREIGN KEY (OfficeId) REFERENCES dbo.Offices(OfficeId),
        CONSTRAINT FK_RPP_Roles   FOREIGN KEY (RoleId)   REFERENCES dbo.Roles(RoleId),
        CONSTRAINT FK_RPP_Pages   FOREIGN KEY (PageId)   REFERENCES dbo.Pages(PageId)
    );
    -- Filtered unique index for NULL OfficeId (Global SuperAdmin/Template)
    CREATE UNIQUE NONCLUSTERED INDEX UX_RPP_Global_Role_Page
        ON dbo.RolePagePermissions (RoleId, PageId)
        WHERE OfficeId IS NULL;
END
GO

-- ============================================================================
-- 10. dbo.Employees (Complete Employee Master Data)
-- ============================================================================
IF OBJECT_ID(N'dbo.Employees', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Employees (
        EmployeeId              INT IDENTITY(1,1) NOT NULL,
        OfficeId                INT               NOT NULL,
        EmployeeCode            NVARCHAR(32)      NOT NULL,
        FullName                NVARCHAR(150)     NOT NULL,
        FatherOrSpouseName      NVARCHAR(150)     NOT NULL,
        CNIC                    NVARCHAR(20)      NOT NULL,
        DateOfBirth             DATE              NOT NULL,
        Gender                  NVARCHAR(20)      NOT NULL,
        MaritalStatus           NVARCHAR(20)      NOT NULL,
        BloodGroup              NVARCHAR(10)      NULL,
        ProfilePhotoUrl         NVARCHAR(500)     NULL,
        PersonalEmail           NVARCHAR(150)     NULL,
        OfficialEmail           NVARCHAR(150)     NOT NULL,
        PhoneNumber             NVARCHAR(30)      NOT NULL,
        EmergencyContactName    NVARCHAR(150)     NOT NULL,
        EmergencyContactPhone   NVARCHAR(30)      NOT NULL,
        CurrentAddress          NVARCHAR(400)     NOT NULL,
        PermanentAddress        NVARCHAR(400)     NOT NULL,
        City                    NVARCHAR(100)     NOT NULL,
        Country                 NVARCHAR(100)     NOT NULL,
        DepartmentId            INT               NOT NULL,
        DesignationId           INT               NOT NULL,
        ReportingManagerId      INT               NULL,
        EmploymentType          NVARCHAR(30)      NOT NULL,
        JoiningDate             DATE              NOT NULL,
        ProbationEndDate        DATE              NULL,
        EmploymentStatus        NVARCHAR(30)      NOT NULL CONSTRAINT DF_Employees_Status DEFAULT (N'Active'),
        BankName                NVARCHAR(120)     NOT NULL,
        BankBranchCode          NVARCHAR(30)      NULL,
        BankAccountTitle        NVARCHAR(150)     NOT NULL,
        BankAccountNumber       NVARCHAR(60)      NOT NULL,
        BasicSalary             DECIMAL(18,2)     NOT NULL CONSTRAINT DF_Employees_BasicSalary DEFAULT (0),
        Allowances              DECIMAL(18,2)     NOT NULL CONSTRAINT DF_Employees_Allowances DEFAULT (0),
        GrossSalary             AS (CAST(BasicSalary + Allowances AS DECIMAL(18,2))) PERSISTED,
        TaxStatus               NVARCHAR(30)      NOT NULL CONSTRAINT DF_Employees_TaxStatus DEFAULT (N'Filer'),
        NTN                     NVARCHAR(30)      NULL,
        UserId                  INT               NULL,
        CreatedAt               DATETIME2(3)      NOT NULL CONSTRAINT DF_Employees_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CreatedBy               INT               NULL,
        UpdatedAt               DATETIME2(3)      NULL,
        UpdatedBy               INT               NULL,
        IsDeleted               BIT               NOT NULL CONSTRAINT DF_Employees_IsDeleted DEFAULT (0),
        CONSTRAINT PK_Employees PRIMARY KEY CLUSTERED (EmployeeId),
        CONSTRAINT UQ_Employees_Office_Code UNIQUE (OfficeId, EmployeeCode),
        CONSTRAINT UQ_Employees_CNIC UNIQUE (CNIC),
        CONSTRAINT UQ_Employees_OfficialEmail UNIQUE (OfficialEmail),
        CONSTRAINT CK_Employees_CNIC_Format CHECK (CNIC LIKE '[0-9][0-9][0-9][0-9][0-9]-[0-9][0-9][0-9][0-9][0-9][0-9][0-9]-[0-9]'),
        CONSTRAINT CK_Employees_Salary_NonNegative CHECK (BasicSalary >= 0 AND Allowances >= 0),
        CONSTRAINT FK_Employees_Offices      FOREIGN KEY (OfficeId)           REFERENCES dbo.Offices(OfficeId),
        CONSTRAINT FK_Employees_Departments  FOREIGN KEY (DepartmentId)       REFERENCES dbo.Departments(DepartmentId),
        CONSTRAINT FK_Employees_Designations FOREIGN KEY (DesignationId)      REFERENCES dbo.Designations(DesignationId),
        CONSTRAINT FK_Employees_Manager      FOREIGN KEY (ReportingManagerId) REFERENCES dbo.Employees(EmployeeId),
        CONSTRAINT FK_Employees_Users        FOREIGN KEY (UserId)             REFERENCES dbo.Users(UserId)
    );
    CREATE NONCLUSTERED INDEX IX_Employees_OfficeId_Status ON dbo.Employees (OfficeId, EmploymentStatus) WHERE IsDeleted = 0;
    CREATE NONCLUSTERED INDEX IX_Employees_UserId ON dbo.Employees (UserId) WHERE UserId IS NOT NULL AND IsDeleted = 0;
END
GO

-- ============================================================================
-- 11. dbo.AuditLogs
-- ============================================================================
IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs (
        AuditLogId      BIGINT IDENTITY(1,1) NOT NULL,
        OfficeId        INT                  NULL,
        UserId          INT                  NULL,
        UserEmail       NVARCHAR(150)        NULL,
        Action          NVARCHAR(50)         NOT NULL,
        EntityName      NVARCHAR(100)        NOT NULL,
        EntityId        NVARCHAR(100)        NULL,
        OldValues       NVARCHAR(MAX)        NULL,
        NewValues       NVARCHAR(MAX)        NULL,
        IpAddress       NVARCHAR(64)         NULL,
        TimestampUtc    DATETIME2(3)         NOT NULL CONSTRAINT DF_AuditLogs_TimestampUtc DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT PK_AuditLogs PRIMARY KEY CLUSTERED (AuditLogId)
    );
    CREATE NONCLUSTERED INDEX IX_AuditLogs_Office_Time ON dbo.AuditLogs (OfficeId, TimestampUtc DESC);
END
GO
