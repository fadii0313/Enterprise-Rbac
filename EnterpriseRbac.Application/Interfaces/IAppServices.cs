using EnterpriseRbac.Application.DTOs.Auth;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Employees;
using EnterpriseRbac.Application.DTOs.Offices;
using EnterpriseRbac.Application.DTOs.Organization;
using EnterpriseRbac.Application.DTOs.Payroll;
using EnterpriseRbac.Application.DTOs.Rbac;
using EnterpriseRbac.Domain.Entities;

namespace EnterpriseRbac.Application.Interfaces;

public interface IOfficeContext
{
    /// <summary>
    /// Effective OfficeId for query filtering. Null means Global / All Offices (only valid for SuperAdmin with X-Office-Id: 0 or omitted).
    /// </summary>
    int? CurrentOfficeId { get; }
    int UserOfficeId { get; }
    int CurrentUserId { get; }
    string CurrentUserEmail { get; }
    int CurrentRoleId { get; }
    bool IsSuperAdmin { get; }
    bool IsAdmin { get; }
    bool IsEmployee { get; }
    string? ClientIp { get; }
}

public interface IJwtTokenService
{
    (string Token, string Jti, DateTime ExpiresAtUtc) GenerateAccessToken(User user, string roleName);
    string GenerateRefreshTokenRaw();
    string HashToken(string rawToken);
}

public interface IAuthService
{
    Task<(LoginResponse Response, string RefreshToken, DateTime RefreshExpiresAtUtc)> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<(LoginResponse Response, string NewRefreshToken, DateTime RefreshExpiresAtUtc)> RefreshAsync(string refreshToken, CancellationToken ct);
    Task LogoutAsync(string? accessTokenJti, DateTime? accessTokenExpUtc, string? refreshToken, CancellationToken ct);
    Task<AuthUserDto> GetMeAsync(CancellationToken ct);
}

public interface IOfficeService
{
    Task<IReadOnlyList<OfficeDto>> GetAllAsync(CancellationToken ct);
    Task<OfficeDto> GetByIdAsync(int officeId, CancellationToken ct);
    Task<OfficeDto> CreateAsync(CreateOfficeRequest request, CancellationToken ct);
    Task<OfficeDto> UpdateAsync(int officeId, UpdateOfficeRequest request, CancellationToken ct);
    Task<OfficeDto> SetActiveStatusAsync(int officeId, bool isActive, CancellationToken ct);
    Task DeleteAsync(int officeId, CancellationToken ct);
}

public interface IDepartmentService
{
    Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct);
    Task<DepartmentDto> GetByIdAsync(int id, CancellationToken ct);
    Task<DepartmentDto> CreateAsync(CreateDepartmentRequest request, CancellationToken ct);
    Task<DepartmentDto> UpdateAsync(int id, UpdateDepartmentRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}

public interface IDesignationService
{
    Task<IReadOnlyList<DesignationDto>> GetAllAsync(CancellationToken ct);
    Task<DesignationDto> GetByIdAsync(int id, CancellationToken ct);
    Task<DesignationDto> CreateAsync(CreateDesignationRequest request, CancellationToken ct);
    Task<DesignationDto> UpdateAsync(int id, UpdateDesignationRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}

public interface IEmployeeService
{
    Task<PagedResult<EmployeeListItemDto>> GetPagedAsync(int page, int pageSize, string? search, int? departmentId, string? status, CancellationToken ct);
    Task<EmployeeDetailDto> GetByIdAsync(int id, CancellationToken ct);
    Task<EmployeeDetailDto> GetMyProfileAsync(CancellationToken ct);
    Task<EmployeeDetailDto> CreateAsync(CreateEmployeeRequest request, CancellationToken ct);
    Task<EmployeeDetailDto> UpdateAsync(int id, UpdateEmployeeRequest request, CancellationToken ct);
    Task<EmployeeDetailDto> UpdateOwnProfileAsync(UpdateOwnProfileRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
    Task<byte[]> ExportCsvAsync(string? search, int? departmentId, string? status, CancellationToken ct);
}

public interface IPageService
{
    Task<IReadOnlyList<PageTreeNodeDto>> GetAuthorizedPageTreeAsync(int roleId, int? officeId, CancellationToken ct);
    Task<IReadOnlyList<PageDto>> GetAllFlatAsync(CancellationToken ct);
    Task<PageDto> CreateAsync(CreatePageRequest request, CancellationToken ct);
    Task<PageDto> UpdateAsync(int pageId, UpdatePageRequest request, CancellationToken ct);
    Task DeleteAsync(int pageId, CancellationToken ct);
}

public interface IPermissionService
{
    Task<IReadOnlyList<RoleDto>> GetRolesAsync(CancellationToken ct);
    Task<IReadOnlyList<RolePagePermissionDto>> GetMatrixAsync(int roleId, int? officeId, CancellationToken ct);
    Task UpdateMatrixAsync(UpdateRolePermissionsRequest request, CancellationToken ct);
    Task<bool> HasPermissionAsync(int roleId, int? officeId, string pageKey, string action, CancellationToken ct);
}

public interface IUserService
{
    Task<PagedResult<UserDto>> GetPagedAsync(int page, int pageSize, string? search, CancellationToken ct);
    Task<UserDto> GetByIdAsync(int id, CancellationToken ct);
    Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct);
    Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}

public interface IAuditLogService
{
    Task<PagedResult<AuditLogDto>> GetPagedAsync(int page, int pageSize, string? entityName, CancellationToken ct);
    Task WriteAsync(int? officeId, int? userId, string? userEmail, string action, string entityName, string? entityId, string? oldValues, string? newValues, string? ipAddress, CancellationToken ct);
}

public interface IPayrollService
{
    Task<IReadOnlyList<PayrollScheduleDto>> GetSchedulesAsync(int year, int month, int? employeeId, bool? slipGenerated, bool? emailGenerated, CancellationToken ct);
    Task<IReadOnlyList<PayrollScheduleDto>> GetHistoryAsync(int? employeeId, CancellationToken ct);
    Task<IReadOnlyList<AuditLogDto>> GetPayrollLogsAsync(CancellationToken ct);
    Task<IReadOnlyList<PayrollScheduleDto>> GenerateAsync(GeneratePayrollScheduleRequest request, CancellationToken ct);
    Task<PayrollScheduleDto> UpdateAdjustmentsAsync(int id, UpdatePayrollAdjustmentsRequest request, CancellationToken ct);
    Task<GeneratedSlipDto> GenerateSlipAsync(int id, CancellationToken ct);
    Task<GeneratedEmailPreviewDto> GenerateEmailAsync(int id, CancellationToken ct);
    Task<int> BulkGenerateSlipsAsync(BulkPayrollActionRequest request, CancellationToken ct);
    Task<int> BulkGenerateEmailsAsync(BulkPayrollActionRequest request, CancellationToken ct);
}
