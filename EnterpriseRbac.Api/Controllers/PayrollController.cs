using EnterpriseRbac.Api.Security;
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
    [HttpGet("history")]
    public async Task<ActionResult<IReadOnlyList<PayrollScheduleDto>>> GetHistory(
        [FromQuery] int? employeeId = null, CancellationToken ct = default)
        => Ok(await payrollService.GetHistoryAsync(employeeId, ct));

    [HasPermission("hr.payroll", "view")]
    [HttpGet("logs")]
    public async Task<ActionResult<IReadOnlyList<EnterpriseRbac.Application.DTOs.Rbac.AuditLogDto>>> GetLogs(CancellationToken ct = default)
        => Ok(await payrollService.GetPayrollLogsAsync(ct));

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
}
