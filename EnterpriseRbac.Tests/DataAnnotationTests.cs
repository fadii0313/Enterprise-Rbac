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
        var invalid = new CreateEmployeeRequest
        {
            OfficeId = 1,
            EmployeeCode = "EMP-01",
            FullName = "Ali Khan",
            FatherOrSpouseName = "Khan",
            CNIC = "BAD-CNIC",
            DateOfBirth = new DateOnly(1995, 1, 1),
            Gender = "Male",
            MaritalStatus = "Single",
            OfficialEmail = "ali@enterprise.local",
            PhoneNumber = "123",
            EmergencyContactName = "Emergency",
            EmergencyContactPhone = "456",
            CurrentAddress = "Addr 1",
            PermanentAddress = "Addr 2",
            City = "ISB",
            Country = "PK",
            DepartmentId = 1,
            DesignationId = 1,
            EmploymentType = "Full-Time",
            JoiningDate = new DateOnly(2024, 1, 1),
            EmploymentStatus = "Active",
            BankName = "Meezan",
            BankAccountTitle = "Ali Khan",
            BankAccountNumber = "1234",
            BasicSalary = -500m,
            Allowances = 0m,
            TaxStatus = "Filer"
        };

        var errors = Validate(invalid);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreateEmployeeRequest.CNIC)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreateEmployeeRequest.PhoneNumber)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreateEmployeeRequest.BankAccountNumber)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(CreateEmployeeRequest.BasicSalary)));
    }

    [Fact]
    public void UpdateOwnProfileRequest_DataAnnotations_ShouldPassValidAndRejectShortPhone()
    {
        var valid = new UpdateOwnProfileRequest { PhoneNumber = "+92-300-5550101", CurrentAddress = "House 12, F-8/3, Islamabad" };
        Assert.Empty(Validate(valid));

        var invalid = new UpdateOwnProfileRequest { PhoneNumber = "123", CurrentAddress = "abc" };
        var errors = Validate(invalid);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(UpdateOwnProfileRequest.PhoneNumber)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(UpdateOwnProfileRequest.CurrentAddress)));
    }

    [Fact]
    public void GeneratePayrollScheduleRequest_DataAnnotations_ShouldEnforceMonthAndScope()
    {
        var invalid = new GeneratePayrollScheduleRequest { PayYear = 2026, PayMonth = 13, Scope = "InvalidScope", Bonus = -10m, Deductions = 0m };
        var errors = Validate(invalid);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(GeneratePayrollScheduleRequest.PayMonth)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(GeneratePayrollScheduleRequest.Scope)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(GeneratePayrollScheduleRequest.Bonus)));

        var valid = new GeneratePayrollScheduleRequest { PayYear = 2026, PayMonth = 12, Scope = "All", Bonus = 5000m, Deductions = 0m };
        Assert.Empty(Validate(valid));
    }

    [Fact]
    public void CreateOfficeRequest_DataAnnotations_ShouldValidateRequiredFields()
    {
        var invalid = new CreateOfficeRequest { OfficeCode = "!", OfficeName = "", City = "I", Country = "P", Address = "A", Email = "not-an-email", CurrencyCode = "PK" };
        var errors = Validate(invalid);
        Assert.NotEmpty(errors);
    }
}
