namespace EnterpriseRbac.Application.DTOs.Organization;

public sealed record DepartmentDto(
    int DepartmentId,
    int OfficeId,
    string OfficeName,
    string DepartmentCode,
    string DepartmentName,
    string? Description,
    bool IsActive
);

public sealed record CreateDepartmentRequest(
    int? OfficeId,
    string DepartmentCode,
    string DepartmentName,
    string? Description
);

public sealed record UpdateDepartmentRequest(
    string DepartmentName,
    string? Description,
    bool IsActive
);

public sealed record DesignationDto(
    int DesignationId,
    int OfficeId,
    string OfficeName,
    string DesignationCode,
    string DesignationName,
    int LevelRank,
    bool IsActive
);

public sealed record CreateDesignationRequest(
    int? OfficeId,
    string DesignationCode,
    string DesignationName,
    int LevelRank
);

public sealed record UpdateDesignationRequest(
    string DesignationName,
    int LevelRank,
    bool IsActive
);
