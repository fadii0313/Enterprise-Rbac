using EnterpriseRbac.Api.Security;
using EnterpriseRbac.Application.DTOs.Common;
using EnterpriseRbac.Application.DTOs.Employees;
using EnterpriseRbac.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EnterpriseRbac.Api.Controllers;

[ApiController]
[Route("api/v1/employees")]
public sealed class EmployeesController(IEmployeeService employeeService) : ControllerBase
{
    [HasPermission("hr.employees", "view")]
    [HttpGet]
    public async Task<ActionResult<PagedResult<EmployeeListItemDto>>> GetPaged(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
        => Ok(await employeeService.GetPagedAsync(page, pageSize, search, departmentId, status, ct));

    [HasPermission("hr.employees", "view")]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<EmployeeDetailDto>> GetById(int id, CancellationToken ct)
        => Ok(await employeeService.GetByIdAsync(id, ct));

    [HasPermission("self_service", "view")]
    [HttpGet("me")]
    public async Task<ActionResult<EmployeeDetailDto>> GetMyProfile(CancellationToken ct)
        => Ok(await employeeService.GetMyProfileAsync(ct));

    [HasPermission("self_service", "edit")]
    [HttpPut("me")]
    public async Task<ActionResult<EmployeeDetailDto>> UpdateOwnProfile([FromBody] UpdateOwnProfileRequest request, CancellationToken ct)
        => Ok(await employeeService.UpdateOwnProfileAsync(request, ct));

    [HasPermission("hr.employees", "create")]
    [HttpPost("upload-photo")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<ActionResult<object>> UploadPhoto(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails { Status = 400, Title = "Bad Request", Detail = "No file uploaded." });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        if (!allowed.Contains(ext))
            return BadRequest(new ProblemDetails { Status = 400, Title = "Bad Request", Detail = "Only .jpg, .jpeg, .png, and .webp images are allowed." });

        var webRoot = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "profiles");
        Directory.CreateDirectory(webRoot);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(webRoot, fileName);

        await using (var stream = new FileStream(fullPath, FileMode.Create))
        {
            await file.CopyToAsync(stream, ct);
        }

        return Ok(new { url = $"/uploads/profiles/{fileName}" });
    }

    [HasPermission("hr.employees", "create")]
    [HttpPost]
    public async Task<ActionResult<EmployeeDetailDto>> Create([FromBody] CreateEmployeeRequest request, CancellationToken ct)
    {
        var created = await employeeService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.EmployeeId }, created);
    }

    [HasPermission("hr.employees", "edit")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<EmployeeDetailDto>> Update(int id, [FromBody] UpdateEmployeeRequest request, CancellationToken ct)
        => Ok(await employeeService.UpdateAsync(id, request, ct));

    [HasPermission("hr.employees", "delete")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await employeeService.DeleteAsync(id, ct);
        return NoContent();
    }

    [HasPermission("hr.employees", "export")]
    [HttpGet("export")]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] string? search = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
    {
        var bytes = await employeeService.ExportCsvAsync(search, departmentId, status, ct);
        return File(bytes, "text/csv", $"employees-{DateTime.UtcNow:yyyyMMdd-HHmm}.csv");
    }

    [Authorize(Roles = "SuperAdmin")]
    [HttpGet("import-template")]
    public async Task<IActionResult> DownloadImportTemplate(CancellationToken ct)
    {
        var bytes = await employeeService.GenerateExcelTemplateAsync(ct);
        return File(
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "PPRA-Employee-Import-Template.xlsx");
    }

    [Authorize(Roles = "SuperAdmin")]
    [HttpPost("import-excel")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ActionResult<EmployeeExcelImportResultDto>> ImportExcel(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new ProblemDetails { Status = 400, Title = "Bad Request", Detail = "No Excel file uploaded." });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext != ".xlsx")
            return BadRequest(new ProblemDetails { Status = 400, Title = "Bad Request", Detail = "Only .xlsx Excel files are supported." });

        await using var stream = file.OpenReadStream();
        return Ok(await employeeService.ImportFromExcelAsync(stream, ct));
    }
}
