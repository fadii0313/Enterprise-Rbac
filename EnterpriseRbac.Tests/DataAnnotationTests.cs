using System.ComponentModel.DataAnnotations;
using EnterpriseRbac.Application.DTOs.Employees;
using EnterpriseRbac.Application.DTOs.Offices;
using EnterpriseRbac.Application.DTOs.Payroll;

namespace EnterpriseRbac.Tests;

public sealed class DataAnnotationTests
{
    private static IList<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void CreateEmployeeRequest_DataAnnotations_ShouldCatchInvalidPhoneAndCnic()
    {
        var invalid = new CreateEmployeeRequest(
            1, "EMP-01", "Ali Khan", "Khan", "BAD-CNIC",
            new DateOnly(1995, 1, 1), "Male", "Single", null, null, null,
            "ali@enterprise.local", "123", "Emergency", "456",
            "Addr 1", "Addr 2", "ISB", "PK", 1, 1, null, "Full-Time",
            new DateOnly(2024, 1, 1), null, "Active", "Meezan", "0301",
            "Ali Khan", "1234", -500m, 0m, "Filer", null, false, null);

        var errors = Validate(invalid);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreateEmployeeRequest.CNIC)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreateEmployeeRequest.PhoneNumber)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreateEmployeeRequest.BankAccountNumber)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreateEmployeeRequest.BasicSalary)));
    }

    [Fact]
    public void UpdateOwnProfileRequest_DataAnnotations_ShouldPassValidAndRejectShortPhone()
    {
        var valid = new UpdateOwnProfileRequest("+92-300-5550101", "House 12, F-8/3, Islamabad");
        Assert.Empty(Validate(valid));

        var invalid = new UpdateOwnProfileRequest("123", "abc");
        var errors = Validate(invalid);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(UpdateOwnProfileRequest.PhoneNumber)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(UpdateOwnProfileRequest.CurrentAddress)));
    }

    [Fact]
    public void GeneratePayrollScheduleRequest_DataAnnotations_ShouldEnforceMonthAndScope()
    {
        var invalid = new GeneratePayrollScheduleRequest(2026, 13, "InvalidScope", null, -10m, 0m);
        var errors = Validate(invalid);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(GeneratePayrollScheduleRequest.PayMonth)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(GeneratePayrollScheduleRequest.Scope)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(GeneratePayrollScheduleRequest.Bonus)));

        var valid = new GeneratePayrollScheduleRequest(2026, 12, "All", null, 5000m, 0m);
        Assert.Empty(Validate(valid));
    }

    [Fact]
    public void CreateOfficeRequest_DataAnnotations_ShouldValidateRequiredFields()
    {
        var invalid = new CreateOfficeRequest("!", "", "I", "P", "A", null, "not-an-email", "Asia/Karachi", "PK", false);
        var errors = Validate(invalid);
        Assert.NotEmpty(errors);
    }
}
