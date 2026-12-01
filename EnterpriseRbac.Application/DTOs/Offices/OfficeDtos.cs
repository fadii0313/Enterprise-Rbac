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
    string OfficeCode,
    string OfficeName,
    string City,
    string Country,
    string Address,
    string? Phone,
    string? Email,
    string TimeZone,
    string CurrencyCode,
    bool IsHeadOffice
);

public sealed record UpdateOfficeRequest(
    string OfficeName,
    string City,
    string Country,
    string Address,
    string? Phone,
    string? Email,
    string TimeZone,
    string CurrencyCode,
    bool IsHeadOffice,
    bool IsActive
);

public sealed record SetOfficeStatusRequest(bool IsActive);
