using EnterpriseRbac.Application.DTOs.Attendance;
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
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct);
}

public interface IOfficeService
{
    Task<IReadOnlyList<OfficeDto>> GetAllAsync(CancellationToken ct);
    Task<PagedResult<OfficeDto>> GetPagedAsync(int page, int pageSize, string? search, bool? isActive, CancellationToken ct);
    Task<OfficeDto> GetByIdAsync(int officeId, CancellationToken ct);
    Task<OfficeDto> CreateAsync(CreateOfficeRequest request, CancellationToken ct);
    Task<OfficeDto> UpdateAsync(int officeId, UpdateOfficeRequest request, CancellationToken ct);
    Task<OfficeDto> SetActiveStatusAsync(int officeId, bool isActive, CancellationToken ct);
    Task DeleteAsync(int officeId, CancellationToken ct);
}

public interface IDepartmentService
{
    Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken ct);
    Task<PagedResult<DepartmentDto>> GetPagedAsync(int page, int pageSize, string? search, bool? isActive, CancellationToken ct);
    Task<DepartmentDto> GetByIdAsync(int id, CancellationToken ct);
    Task<DepartmentDto> CreateAsync(CreateDepartmentRequest request, CancellationToken ct);
    Task<DepartmentDto> UpdateAsync(int id, UpdateDepartmentRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}

public interface IDesignationService
{
    Task<IReadOnlyList<DesignationDto>> GetAllAsync(CancellationToken ct);
    Task<PagedResult<DesignationDto>> GetPagedAsync(int page, int pageSize, string? search, bool? isActive, CancellationToken ct);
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
    Task<byte[]> GenerateExcelTemplateAsync(CancellationToken ct);
    Task<EmployeeExcelImportResultDto> ImportFromExcelAsync(Stream fileStream, CancellationToken ct);
}

public interface IPageService
{
    Task<IReadOnlyList<PageTreeNodeDto>> GetAuthorizedPageTreeAsync(int roleId, int? officeId, CancellationToken ct);
    Task<IReadOnlyList<PageDto>> GetAllFlatAsync(CancellationToken ct);
    Task<PagedResult<PageDto>> GetPagedAsync(int page, int pageSize, string? search, bool? isActive, CancellationToken ct);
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
    Task<PagedResult<UserDto>> GetPagedAsync(int page, int pageSize, string? search, CancellationToken ct, bool? isActive = null, string? creationType = null);
    Task<UserDto> GetByIdAsync(int id, CancellationToken ct);
    Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken ct);
    Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct);
    Task DeleteAsync(int id, CancellationToken ct);
}

public sealed record AuditUserFacetDto(int UserId, string FullName, string Email);
public sealed record AuditLogFacetsDto(
    IReadOnlyList<string> Actions,
    IReadOnlyList<string> Entities,
    IReadOnlyList<AuditUserFacetDto> Users);

public interface IAuditLogService
{
    Task<PagedResult<AuditLogDto>> GetPagedAsync(
        int page, int pageSize, string? entityName, CancellationToken ct,
        string? action = null, string? search = null, int? userId = null, DateTime? fromUtc = null, DateTime? toUtc = null);
    Task<AuditLogFacetsDto> GetFacetsAsync(CancellationToken ct);
    Task<byte[]> ExportExcelAsync(
        string? entityName, string? action, string? search, int? userId, DateTime? fromUtc, DateTime? toUtc, CancellationToken ct);
    Task WriteAsync(int? officeId, int? userId, string? userEmail, string action, string entityName, string? entityId, string? oldValues, string? newValues, string? ipAddress, CancellationToken ct);
}

public interface IPayrollService
{
    Task<IReadOnlyList<PayrollScheduleDto>> GetSchedulesAsync(int year, int month, int? employeeId, bool? slipGenerated, bool? emailGenerated, CancellationToken ct);
    Task<PagedResult<PayrollScheduleDto>> GetSchedulesPagedAsync(int year, int month, int? employeeId, bool? slipGenerated, bool? emailGenerated, int page, int pageSize, CancellationToken ct);
    Task<PagedResult<PayrollScheduleDto>> GetHistoryAsync(int? employeeId, int page, int pageSize, CancellationToken ct);
    Task<PagedResult<AuditLogDto>> GetPayrollLogsAsync(int page, int pageSize, CancellationToken ct);
    Task<PayrollExistingCheckDto> CheckExistingAsync(int year, int month, string scope, int? employeeId, CancellationToken ct);
    Task<IReadOnlyList<PayrollScheduleDto>> GenerateAsync(GeneratePayrollScheduleRequest request, CancellationToken ct);
    Task<PayrollScheduleDto> UpdateAdjustmentsAsync(int id, UpdatePayrollAdjustmentsRequest request, CancellationToken ct);
    Task<GeneratedSlipDto> GenerateSlipAsync(int id, CancellationToken ct);
    Task<GeneratedEmailPreviewDto> GenerateEmailAsync(int id, CancellationToken ct);
    Task<int> BulkGenerateSlipsAsync(BulkPayrollActionRequest request, CancellationToken ct);
    Task<int> BulkGenerateEmailsAsync(BulkPayrollActionRequest request, CancellationToken ct);
    Task<byte[]> ExportSlipExcelAsync(int year, int month, int? employeeId, int? scheduleId, CancellationToken ct);
    Task<PagedResult<PayrollScheduleDto>> GetMySlipsPagedAsync(int page, int pageSize, CancellationToken ct);
    Task<byte[]> ExportMySlipExcelAsync(int scheduleId, CancellationToken ct);
    Task<GeneratedEmailPreviewDto> GetMySlipEmailPreviewAsync(int scheduleId, CancellationToken ct);
}

public interface IAttendanceService
{
    Task<PagedResult<AttendanceDto>> GetMyAttendancePagedAsync(int year, int month, int page, int pageSize, CancellationToken ct);
    Task<PagedResult<AttendanceDto>> GetOfficeAttendancePagedAsync(DateOnly? date, int? employeeId, string? status, int page, int pageSize, CancellationToken ct);
    Task<AttendanceDto> CheckInAsync(CheckInOutRequest request, CancellationToken ct);
    Task<AttendanceDto> CheckOutAsync(CheckInOutRequest request, CancellationToken ct);
    Task<AttendanceDto> MarkAttendanceAsync(MarkAttendanceRequest request, CancellationToken ct);
}
