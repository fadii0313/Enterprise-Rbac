using EnterpriseRbac.Api.Security;
using EnterpriseRbac.Application.DTOs.Attendance;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseRbac.Api.Controllers;

[ApiController]
[Route("api/v1/attendance")]
public sealed class AttendanceController(IAttendanceService attendanceService) : ControllerBase
{
    [HasPermission("self_service.attendance", "view")]
    [HttpGet("my")]
    public async Task<ActionResult<PagedResult<AttendanceDto>>> GetMy(
        [FromQuery] int year,
        [FromQuery] int month,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(await attendanceService.GetMyAttendancePagedAsync(year, month, page, pageSize, ct));

    [HasPermission("self_service.attendance", "view")]
    [HttpPost("check-in")]
    public async Task<ActionResult<AttendanceDto>> CheckIn([FromBody] CheckInOutRequest request, CancellationToken ct)
        => Ok(await attendanceService.CheckInAsync(request, ct));

    [HasPermission("self_service.attendance", "view")]
    [HttpPost("check-out")]
    public async Task<ActionResult<AttendanceDto>> CheckOut([FromBody] CheckInOutRequest request, CancellationToken ct)
        => Ok(await attendanceService.CheckOutAsync(request, ct));

    [HasPermission("self_service.attendance", "edit")]
    [HttpGet("paged")]
    public async Task<ActionResult<PagedResult<AttendanceDto>>> GetOfficePaged(
        [FromQuery] DateOnly? date = null,
        [FromQuery] int? employeeId = null,
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(await attendanceService.GetOfficeAttendancePagedAsync(date, employeeId, status, page, pageSize, ct));

    [HasPermission("self_service.attendance", "edit")]
    [HttpPost("mark")]
    public async Task<ActionResult<AttendanceDto>> Mark([FromBody] MarkAttendanceRequest request, CancellationToken ct)
        => Ok(await attendanceService.MarkAttendanceAsync(request, ct));
}
