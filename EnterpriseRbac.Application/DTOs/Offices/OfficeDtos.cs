using System.ComponentModel.DataAnnotations;

namespace EnterpriseRbac.Application.DTOs.Offices;

public sealed record OfficeDto(
    int OfficeId,
    string OfficeCode,
    string OfficeName,
    string City,
    string Country,
    string Address,
    string? Phone,
    string? Email,
    string TimeZone,
    string CurrencyCode,
    bool IsHeadOffice,
    bool IsActive,
    DateTime CreatedAt
);

public sealed record CreateOfficeRequest(
    [property: Required, StringLength(32, MinimumLength = 2), RegularExpression("^[A-Za-z0-9-_]+$")] string OfficeCode,
    [property: Required, StringLength(150, MinimumLength = 2)] string OfficeName,
    [property: Required, StringLength(100, MinimumLength = 2)] string City,
    [property: Required, StringLength(100, MinimumLength = 2)] string Country,
    [property: Required, StringLength(300, MinimumLength = 3)] string Address,
    [property: StringLength(20)] string? Phone,
    [property: EmailAddress, StringLength(150)] string? Email,
    [property: Required, StringLength(80)] string TimeZone,
    [property: Required, StringLength(10, MinimumLength = 3)] string CurrencyCode,
    bool IsHeadOffice
);

public sealed record UpdateOfficeRequest(
    [property: Required, StringLength(150, MinimumLength = 2)] string OfficeName,
    [property: Required, StringLength(100, MinimumLength = 2)] string City,
    [property: Required, StringLength(100, MinimumLength = 2)] string Country,
    [property: Required, StringLength(300, MinimumLength = 3)] string Address,
    [property: StringLength(20)] string? Phone,
    [property: EmailAddress, StringLength(150)] string? Email,
    [property: Required, StringLength(80)] string TimeZone,
    [property: Required, StringLength(10, MinimumLength = 3)] string CurrencyCode,
    bool IsHeadOffice,
    bool IsActive
);

public sealed record SetOfficeStatusRequest(bool IsActive);
