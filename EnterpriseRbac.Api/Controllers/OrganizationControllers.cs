using EnterpriseRbac.Api.Security;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Organization;
using EnterpriseRbac.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseRbac.Api.Controllers;

[ApiController]
[Route("api/v1/departments")]
public sealed class DepartmentsController(IDepartmentService departmentService) : ControllerBase
{
    [HasPermission("hr.departments", "view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DepartmentDto>>> GetAll(CancellationToken ct)
        => Ok(await departmentService.GetAllAsync(ct));

    [HasPermission("hr.departments", "view")]
    [HttpGet("paged")]
    public async Task<ActionResult<PagedResult<DepartmentDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default)
        => Ok(await departmentService.GetPagedAsync(page, pageSize, search, isActive, ct));

    [HasPermission("hr.departments", "view")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<DepartmentDto>> GetById(int id, CancellationToken ct)
        => Ok(await departmentService.GetByIdAsync(id, ct));

    [HasPermission("hr.departments", "create")]
    [HttpPost]
    public async Task<ActionResult<DepartmentDto>> Create([FromBody] CreateDepartmentRequest request, CancellationToken ct)
    {
        var created = await departmentService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.DepartmentId }, created);
    }

    [HasPermission("hr.departments", "edit")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<DepartmentDto>> Update(int id, [FromBody] UpdateDepartmentRequest request, CancellationToken ct)
        => Ok(await departmentService.UpdateAsync(id, request, ct));

    [HasPermission("hr.departments", "delete")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await departmentService.DeleteAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/v1/designations")]
public sealed class DesignationsController(IDesignationService designationService) : ControllerBase
{
    [HasPermission("hr.designations", "view")]
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DesignationDto>>> GetAll(CancellationToken ct)
        => Ok(await designationService.GetAllAsync(ct));

    [HasPermission("hr.designations", "view")]
    [HttpGet("paged")]
    public async Task<ActionResult<PagedResult<DesignationDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? search = null,
        [FromQuery] bool? isActive = null,
        CancellationToken ct = default)
        => Ok(await designationService.GetPagedAsync(page, pageSize, search, isActive, ct));

    [HasPermission("hr.designations", "view")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<DesignationDto>> GetById(int id, CancellationToken ct)
        => Ok(await designationService.GetByIdAsync(id, ct));

    [HasPermission("hr.designations", "create")]
    [HttpPost]
    public async Task<ActionResult<DesignationDto>> Create([FromBody] CreateDesignationRequest request, CancellationToken ct)
    {
        var created = await designationService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.DesignationId }, created);
    }

    [HasPermission("hr.designations", "edit")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<DesignationDto>> Update(int id, [FromBody] UpdateDesignationRequest request, CancellationToken ct)
        => Ok(await designationService.UpdateAsync(id, request, ct));

    [HasPermission("hr.designations", "delete")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await designationService.DeleteAsync(id, ct);
        return NoContent();
    }
}
