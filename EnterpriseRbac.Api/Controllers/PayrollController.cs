using EnterpriseRbac.Api.Security;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Payroll;
using EnterpriseRbac.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseRbac.Api.Controllers;

[ApiController]
[Route("api/v1/payroll")]
public sealed class PayrollController(IPayrollService payrollService) : ControllerBase
{
    [HasPermission("hr.payroll", "view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PayrollScheduleDto>>> GetSchedules(
        [FromQuery] int year,
        [FromQuery] int month,
        [FromQuery] int? employeeId = null,
        [FromQuery] bool? slipGenerated = null,
        [FromQuery] bool? emailGenerated = null,
        CancellationToken ct = default)
        => Ok(await payrollService.GetSchedulesAsync(year, month, employeeId, slipGenerated, emailGenerated, ct));

    [HasPermission("hr.payroll", "view")]
    [HttpGet("paged")]
    public async Task<ActionResult<PagedResult<PayrollScheduleDto>>> GetSchedulesPaged(
        [FromQuery] int year,
        [FromQuery] int month,
        [FromQuery] int? employeeId = null,
        [FromQuery] bool? slipGenerated = null,
        [FromQuery] bool? emailGenerated = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(await payrollService.GetSchedulesPagedAsync(year, month, employeeId, slipGenerated, emailGenerated, page, pageSize, ct));

    [HasPermission("hr.payroll", "view")]
    [HttpGet("export-slip-excel")]
    public async Task<IActionResult> ExportSlipExcel(
        [FromQuery] int year,
        [FromQuery] int month,
        [FromQuery] int? employeeId = null,
        [FromQuery] int? scheduleId = null,
        CancellationToken ct = default)
    {
        var bytes = await payrollService.ExportSlipExcelAsync(year, month, employeeId, scheduleId, ct);
        var fileName = scheduleId.HasValue
            ? $"SalarySlip_{scheduleId.Value}_{year}_{month:D2}.xlsx"
            : $"SalarySlips_{year}_{month:D2}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    [HasPermission("hr.payroll", "view")]
    [HttpGet("history")]
    public async Task<ActionResult<PagedResult<PayrollScheduleDto>>> GetHistory(
        [FromQuery] int? employeeId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(await payrollService.GetHistoryAsync(employeeId, page, pageSize, ct));

    [HasPermission("hr.payroll", "view")]
    [HttpGet("logs")]
    public async Task<ActionResult<PagedResult<EnterpriseRbac.Application.DTOs.Rbac.AuditLogDto>>> GetLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(await payrollService.GetPayrollLogsAsync(page, pageSize, ct));

    [HasPermission("hr.payroll", "create")]
    [HttpGet("check-existing")]
    public async Task<ActionResult<PayrollExistingCheckDto>> CheckExisting(
        [FromQuery] int year,
        [FromQuery] int month,
        [FromQuery] string scope = "All",
        [FromQuery] int? employeeId = null,
        CancellationToken ct = default)
        => Ok(await payrollService.CheckExistingAsync(year, month, scope, employeeId, ct));

    [HasPermission("hr.payroll", "create")]
    [HttpPost("generate")]
    public async Task<ActionResult<IReadOnlyList<PayrollScheduleDto>>> Generate(
        [FromBody] GeneratePayrollScheduleRequest request, CancellationToken ct)
        => Ok(await payrollService.GenerateAsync(request, ct));

    [HasPermission("hr.payroll", "edit")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<PayrollScheduleDto>> UpdateAdjustments(
        int id, [FromBody] UpdatePayrollAdjustmentsRequest request, CancellationToken ct)
        => Ok(await payrollService.UpdateAdjustmentsAsync(id, request, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpPost("{id:int}/generate-slip")]
    public async Task<ActionResult<GeneratedSlipDto>> GenerateSlip(int id, CancellationToken ct)
        => Ok(await payrollService.GenerateSlipAsync(id, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpPost("{id:int}/generate-email")]
    public async Task<ActionResult<GeneratedEmailPreviewDto>> GenerateEmail(int id, CancellationToken ct)
        => Ok(await payrollService.GenerateEmailAsync(id, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpPost("bulk-slips")]
    public async Task<ActionResult<object>> BulkGenerateSlips(
        [FromBody] BulkPayrollActionRequest request, CancellationToken ct)
        => Ok(new { count = await payrollService.BulkGenerateSlipsAsync(request, ct) });

    [Authorize(Roles = "SuperAdmin")]
    [HttpPost("bulk-emails")]
    public async Task<ActionResult<object>> BulkGenerateEmails(
        [FromBody] BulkPayrollActionRequest request, CancellationToken ct)
        => Ok(new { count = await payrollService.BulkGenerateEmailsAsync(request, ct) });

    [HasPermission("self_service.payslips", "view")]
    [HttpGet("my-slips")]
    public async Task<ActionResult<PagedResult<PayrollScheduleDto>>> GetMySlips(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken ct = default)
        => Ok(await payrollService.GetMySlipsPagedAsync(page, pageSize, ct));

    [HasPermission("self_service.payslips", "view")]
    [HttpGet("my-slips/{id:int}/export-excel")]
    public async Task<IActionResult> ExportMySlipExcel(int id, CancellationToken ct = default)
    {
        var bytes = await payrollService.ExportMySlipExcelAsync(id, ct);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"My_SalarySlip_{id}.xlsx");
    }

    [HasPermission("self_service.payslips", "view")]
    [HttpGet("my-slips/{id:int}/email-preview")]
    public async Task<ActionResult<GeneratedEmailPreviewDto>> GetMySlipEmailPreview(int id, CancellationToken ct = default)
        => Ok(await payrollService.GetMySlipEmailPreviewAsync(id, ct));
}
