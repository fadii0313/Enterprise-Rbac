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
        var req = new CreateEmployeeRequest(
            1, "EMP-001", "Test User", "Father Name", cnic,
            new DateOnly(1995, 1, 1), "Male", "Single", null, null, null,
            "user@enterprise.local", "+92-300-1234567", "Emergency", "+92-300-7654321",
            "Current Addr", "Permanent Addr", "Islamabad", "Pakistan",
            1, 1, null, "Full-Time", new DateOnly(2024, 1, 1), null, "Active",
            "Meezan Bank", "0301", "Test User", "PK36MEZN0003010104567890",
            100000m, 20000m, "Filer", null, false, null);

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
        var req = new CreateOfficeRequest("INVALID CODE!", "Test", "City", "Country", "Addr", null, null, "Asia/Karachi", "PKR", false);
        Assert.False(validator.Validate(req).IsValid);
    }
}
