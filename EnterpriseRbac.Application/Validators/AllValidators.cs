using EnterpriseRbac.Application.DTOs.Auth;
using EnterpriseRbac.Application.DTOs.Employees;
using EnterpriseRbac.Application.DTOs.Offices;
using EnterpriseRbac.Application.DTOs.Organization;
using EnterpriseRbac.Application.DTOs.Rbac;
using FluentValidation;

namespace EnterpriseRbac.Application.Validators;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(150);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(6).MaximumLength(128);
    }
}

public sealed class CreateOfficeValidator : AbstractValidator<CreateOfficeRequest>
{
    public CreateOfficeValidator()
    {
        RuleFor(x => x.OfficeCode).NotEmpty().MaximumLength(32).Matches("^[A-Za-z0-9-_]+$");
        RuleFor(x => x.OfficeName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Address).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.TimeZone).NotEmpty().MaximumLength(80);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3, 10);
    }
}

public sealed class UpdateOfficeValidator : AbstractValidator<UpdateOfficeRequest>
{
    public UpdateOfficeValidator()
    {
        RuleFor(x => x.OfficeName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Address).NotEmpty().MaximumLength(300);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.TimeZone).NotEmpty().MaximumLength(80);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3, 10);
    }
}

public sealed class CreateDepartmentValidator : AbstractValidator<CreateDepartmentRequest>
{
    public CreateDepartmentValidator()
    {
        RuleFor(x => x.DepartmentCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.DepartmentName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(300);
    }
}

public sealed class UpdateDepartmentValidator : AbstractValidator<UpdateDepartmentRequest>
{
    public UpdateDepartmentValidator()
    {
        RuleFor(x => x.DepartmentName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(300);
    }
}

public sealed class CreateDesignationValidator : AbstractValidator<CreateDesignationRequest>
{
    public CreateDesignationValidator()
    {
        RuleFor(x => x.DesignationCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.DesignationName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.LevelRank).InclusiveBetween(1, 20);
    }
}

public sealed class UpdateDesignationValidator : AbstractValidator<UpdateDesignationRequest>
{
    public UpdateDesignationValidator()
    {
        RuleFor(x => x.DesignationName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.LevelRank).InclusiveBetween(1, 20);
    }
}

public sealed class CreateEmployeeValidator : AbstractValidator<CreateEmployeeRequest>
{
    public CreateEmployeeValidator()
    {
        RuleFor(x => x.EmployeeCode).NotEmpty().MaximumLength(32);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.FatherOrSpouseName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.CNIC).NotEmpty().Matches("^[0-9]{5}-[0-9]{7}-[0-9]{1}$")
            .WithMessage("CNIC must match format 00000-0000000-0.");
        RuleFor(x => x.Gender).NotEmpty().MaximumLength(20);
        RuleFor(x => x.MaritalStatus).NotEmpty().MaximumLength(20);
        RuleFor(x => x.OfficialEmail).NotEmpty().EmailAddress().MaximumLength(150);
        RuleFor(x => x.PersonalEmail).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.PersonalEmail));
        RuleFor(x => x.PhoneNumber).NotEmpty().MaximumLength(30);
        RuleFor(x => x.EmergencyContactName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.EmergencyContactPhone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.CurrentAddress).NotEmpty().MaximumLength(400);
        RuleFor(x => x.PermanentAddress).NotEmpty().MaximumLength(400);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Country).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DepartmentId).GreaterThan(0);
        RuleFor(x => x.DesignationId).GreaterThan(0);
        RuleFor(x => x.EmploymentType).NotEmpty().MaximumLength(30);
        RuleFor(x => x.EmploymentStatus).NotEmpty().MaximumLength(30);
        RuleFor(x => x.BankName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.BankAccountTitle).NotEmpty().MaximumLength(150);
        RuleFor(x => x.BankAccountNumber).NotEmpty().MaximumLength(60);
        RuleFor(x => x.BasicSalary).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Allowances).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TaxStatus).NotEmpty().MaximumLength(30);
        RuleFor(x => x.InitialPassword)
            .MinimumLength(8)
            .When(x => x.CreateUserAccount && !string.IsNullOrWhiteSpace(x.InitialPassword));
    }
}

public sealed class UpdateEmployeeValidator : AbstractValidator<UpdateEmployeeRequest>
{
    public UpdateEmployeeValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.FatherOrSpouseName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.CNIC).NotEmpty().Matches("^[0-9]{5}-[0-9]{7}-[0-9]{1}$")
            .WithMessage("CNIC must match format 00000-0000000-0.");
        RuleFor(x => x.OfficialEmail).NotEmpty().EmailAddress().MaximumLength(150);
        RuleFor(x => x.PersonalEmail).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.PersonalEmail));
        RuleFor(x => x.PhoneNumber).NotEmpty().MaximumLength(30);
        RuleFor(x => x.CurrentAddress).NotEmpty().MaximumLength(400);
        RuleFor(x => x.PermanentAddress).NotEmpty().MaximumLength(400);
        RuleFor(x => x.DepartmentId).GreaterThan(0);
        RuleFor(x => x.DesignationId).GreaterThan(0);
        RuleFor(x => x.BankName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.BankAccountTitle).NotEmpty().MaximumLength(150);
        RuleFor(x => x.BankAccountNumber).NotEmpty().MaximumLength(60);
        RuleFor(x => x.BasicSalary).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Allowances).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateOwnProfileValidator : AbstractValidator<UpdateOwnProfileRequest>
{
    public UpdateOwnProfileValidator()
    {
        RuleFor(x => x.PhoneNumber).NotEmpty().MaximumLength(30);
        RuleFor(x => x.CurrentAddress).NotEmpty().MaximumLength(400);
    }
}

public sealed class CreatePageValidator : AbstractValidator<CreatePageRequest>
{
    public CreatePageValidator()
    {
        RuleFor(x => x.PageKey).NotEmpty().MaximumLength(80).Matches("^[a-z0-9._-]+$");
        RuleFor(x => x.PageTitle).NotEmpty().MaximumLength(120);
        RuleFor(x => x.RoutePath).MaximumLength(200);
        RuleFor(x => x.DisplayOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdatePageValidator : AbstractValidator<UpdatePageRequest>
{
    public UpdatePageValidator()
    {
        RuleFor(x => x.PageTitle).NotEmpty().MaximumLength(120);
        RuleFor(x => x.RoutePath).MaximumLength(200);
        RuleFor(x => x.DisplayOrder).GreaterThanOrEqualTo(0);
    }
}

public sealed class UpdateRolePermissionsValidator : AbstractValidator<UpdateRolePermissionsRequest>
{
    public UpdateRolePermissionsValidator()
    {
        RuleFor(x => x.RoleId).InclusiveBetween(1, 3);
        RuleFor(x => x.Permissions).NotNull();
    }
}

public sealed class CreateUserValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.RoleId).InclusiveBetween(1, 3);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(150);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
    }
}

public sealed class UpdateUserValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserValidator()
    {
        RuleFor(x => x.OfficeId).GreaterThan(0);
        RuleFor(x => x.RoleId).InclusiveBetween(1, 3);
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.NewPassword).MinimumLength(8).When(x => !string.IsNullOrWhiteSpace(x.NewPassword));
    }
}
