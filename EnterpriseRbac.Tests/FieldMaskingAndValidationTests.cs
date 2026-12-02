using EnterpriseRbac.Application.DTOs.Employees;
using EnterpriseRbac.Application.DTOs.Offices;
using EnterpriseRbac.Application.DTOs.Rbac;
using EnterpriseRbac.Application.Helpers;
using EnterpriseRbac.Application.Validators;

namespace EnterpriseRbac.Tests;

public sealed class FieldMaskingAndValidationTests
{
    [Fact]
    public void MaskCnic_ShouldReturnUnmasked_WhenSuperAdmin()
    {
        var result = FieldMaskingHelper.MaskCnic("61101-4829103-2", unmasked: true);
        Assert.Equal("61101-4829103-2", result);
    }

    [Fact]
    public void MaskCnic_ShouldMaskAllExceptLastThreeAndCheckDigit_WhenNonSuperAdmin()
    {
        var result = FieldMaskingHelper.MaskCnic("61101-4829103-2", unmasked: false);
        Assert.Equal("*****-****103-2", result);
    }

    [Fact]
    public void MaskBankAccount_ShouldMaskMiddleCharacters_WhenNonSuperAdmin()
    {
        var result = FieldMaskingHelper.MaskBankAccount("PK36MEZN0003010104567890", unmasked: false);
        Assert.Equal("PK******************7890", result);
    }

    [Theory]
    [InlineData("61101-4829103-2", true)]
    [InlineData("6110148291032", false)]
    [InlineData("ABCDE-1234567-1", false)]
    public void CreateEmployeeValidator_ShouldEnforceCnicFormat(string cnic, bool expectedValid)
    {
        var validator = new CreateEmployeeValidator();
        var req = new CreateEmployeeRequest
        {
            OfficeId = 1,
            EmployeeCode = "EMP-001",
            FullName = "Test User",
            FatherOrSpouseName = "Father Name",
            CNIC = cnic,
            DateOfBirth = new DateOnly(1995, 1, 1),
            Gender = "Male",
            MaritalStatus = "Single",
            OfficialEmail = "user@enterprise.local",
            PhoneNumber = "+92-300-1234567",
            EmergencyContactName = "Emergency",
            EmergencyContactPhone = "+92-300-7654321",
            CurrentAddress = "Current Addr",
            PermanentAddress = "Permanent Addr",
            City = "Islamabad",
            Country = "Pakistan",
            DepartmentId = 1,
            DesignationId = 1,
            EmploymentType = "Full-Time",
            JoiningDate = new DateOnly(2024, 1, 1),
            EmploymentStatus = "Active",
            BankName = "Meezan Bank",
            BankBranchCode = "0301",
            BankAccountTitle = "Test User",
            BankAccountNumber = "PK36MEZN0003010104567890",
            BasicSalary = 100000m,
            Allowances = 20000m,
            TaxStatus = "Filer"
        };

        var result = validator.Validate(req);
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(0, false)]
    public void UpdateRolePermissionsValidator_ShouldRestrictToFixedThreeRoles(int roleId, bool expectedValid)
    {
        var validator = new UpdateRolePermissionsValidator();
        var result = validator.Validate(new UpdateRolePermissionsRequest(1, roleId, []));
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Fact]
    public void CreateOfficeValidator_ShouldRejectInvalidOfficeCode()
    {
        var validator = new CreateOfficeValidator();
        var req = new CreateOfficeRequest { OfficeCode = "INVALID CODE!", OfficeName = "Test", City = "City", Country = "Country", Address = "Addr" };
        Assert.False(validator.Validate(req).IsValid);
    }
}
