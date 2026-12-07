namespace EnterpriseRbac.Application.DTOs.Attendance;

public sealed record AttendanceDto(
    int AttendanceId,
    int OfficeId,
    string OfficeName,
    int EmployeeId,
    string EmployeeCode,
    string EmployeeName,
    string DepartmentName,
    DateOnly AttendanceDate,
    DateTime? CheckInUtc,
    DateTime? CheckOutUtc,
    string Status,
    string? Remarks);

public sealed record MarkAttendanceRequest(
    int EmployeeId,
    DateOnly AttendanceDate,
    string Status,
    string? Remarks);

public sealed record CheckInOutRequest(string? Remarks = null);
