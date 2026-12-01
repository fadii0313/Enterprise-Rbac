-- ============================================================================
-- Enterprise Multi-Office Employee & N-Level RBAC Management System
-- 02_stored_procedures.sql - Recursive CTE Stored Procedures
-- ============================================================================

USE EnterpriseRbacDb;
GO

-- ============================================================================
-- usp_GetAuthorizedPageTree
-- Returns flat hierarchical rows with Level and HierarchyPath using a
-- recursive CTE, filtered by RoleId and OfficeId (with fallback to global
-- SuperAdmin permissions where OfficeId IS NULL).
-- ============================================================================
CREATE OR ALTER PROCEDURE dbo.usp_GetAuthorizedPageTree
    @RoleId   INT,
    @OfficeId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH EffectivePermissions AS (
        SELECT
            p.PageId,
            p.ParentPageId,
            p.PageKey,
            p.PageTitle,
            p.RoutePath,
            p.IconName,
            p.DisplayOrder,
            p.IsMenuVisible,
            CAST(COALESCE(rppOffice.CanView,   rppGlobal.CanView,   CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanView,
            CAST(COALESCE(rppOffice.CanCreate, rppGlobal.CanCreate, CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanCreate,
            CAST(COALESCE(rppOffice.CanEdit,   rppGlobal.CanEdit,   CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanEdit,
            CAST(COALESCE(rppOffice.CanDelete, rppGlobal.CanDelete, CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanDelete,
            CAST(COALESCE(rppOffice.CanExport, rppGlobal.CanExport, CASE WHEN @RoleId = 1 THEN 1 ELSE 0 END) AS BIT) AS CanExport
        FROM dbo.Pages p
        LEFT JOIN dbo.RolePagePermissions rppOffice
            ON rppOffice.PageId = p.PageId
           AND rppOffice.RoleId = @RoleId
           AND rppOffice.OfficeId = @OfficeId
        LEFT JOIN dbo.RolePagePermissions rppGlobal
            ON rppGlobal.PageId = p.PageId
           AND rppGlobal.RoleId = @RoleId
           AND rppGlobal.OfficeId IS NULL
        WHERE p.IsDeleted = 0
          AND p.IsActive = 1
    ),
    PageTreeCTE AS (
        -- Anchor: Root pages (ParentPageId IS NULL)
        SELECT
            ep.PageId,
            ep.ParentPageId,
            ep.PageKey,
            ep.PageTitle,
            ep.RoutePath,
            ep.IconName,
            ep.DisplayOrder,
            ep.IsMenuVisible,
            ep.CanView,
            ep.CanCreate,
            ep.CanEdit,
            ep.CanDelete,
            ep.CanExport,
            0 AS TreeLevel,
            CAST(RIGHT('00000' + CAST(ep.DisplayOrder AS VARCHAR(10)), 5) + '_' + CAST(ep.PageId AS VARCHAR(10)) AS NVARCHAR(500)) AS SortPath
        FROM EffectivePermissions ep
        WHERE ep.ParentPageId IS NULL

        UNION ALL

        -- Recursive member: Child pages at unlimited depth
        SELECT
            child.PageId,
            child.ParentPageId,
            child.PageKey,
            child.PageTitle,
            child.RoutePath,
            child.IconName,
            child.DisplayOrder,
            child.IsMenuVisible,
            child.CanView,
            child.CanCreate,
            child.CanEdit,
            child.CanDelete,
            child.CanExport,
            parent.TreeLevel + 1 AS TreeLevel,
            CAST(parent.SortPath + N'/' + RIGHT('00000' + CAST(child.DisplayOrder AS VARCHAR(10)), 5) + '_' + CAST(child.PageId AS VARCHAR(10)) AS NVARCHAR(500)) AS SortPath
        FROM EffectivePermissions child
        INNER JOIN PageTreeCTE parent
            ON child.ParentPageId = parent.PageId
    )
    SELECT
        PageId,
        ParentPageId,
        PageKey,
        PageTitle,
        RoutePath,
        IconName,
        DisplayOrder,
        IsMenuVisible,
        CanView,
        CanCreate,
        CanEdit,
        CanDelete,
        CanExport,
        TreeLevel,
        SortPath
    FROM PageTreeCTE
    WHERE CanView = 1
    ORDER BY SortPath
    OPTION (MAXRECURSION 100);
END
GO
