using EnterpriseRbac.Api.Security;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Offices;
using EnterpriseRbac.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseRbac.Api.Controllers;

[ApiController]
[Route("api/v1/offices")]
public sealed class OfficesController(IOfficeService officeService) : ControllerBase
{
    [HasPermission("dashboard", "view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OfficeDto>>> GetAll(CancellationToken ct)
        => Ok(await officeService.GetAllAsync(ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpGet("paged")]
    public async Task<ActionResult<PagedResult<OfficeDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default)
        => Ok(await officeService.GetPagedAsync(page, pageSize, search, isActive, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<OfficeDto>> GetById(int id, CancellationToken ct)
        => Ok(await officeService.GetByIdAsync(id, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpPost]
    public async Task<ActionResult<OfficeDto>> Create([FromBody] CreateOfficeRequest request, CancellationToken ct)
    {
        var created = await officeService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.OfficeId }, created);
    }

    [Authorize(Roles = "SuperAdmin")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<OfficeDto>> Update(int id, [FromBody] UpdateOfficeRequest request, CancellationToken ct)
        => Ok(await officeService.UpdateAsync(id, request, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<OfficeDto>> SetStatus(int id, [FromBody] SetOfficeStatusRequest request, CancellationToken ct)
        => Ok(await officeService.SetActiveStatusAsync(id, request.IsActive, ct));

    [Authorize(Roles = "SuperAdmin")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await officeService.DeleteAsync(id, ct);
        return NoContent();
    }
}
