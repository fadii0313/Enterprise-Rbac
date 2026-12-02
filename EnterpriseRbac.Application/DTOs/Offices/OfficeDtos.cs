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

public sealed record CreateOfficeRequest
{
    [Required, StringLength(32, MinimumLength = 2), RegularExpression("^[A-Za-z0-9-_]+$")]
    public string OfficeCode { get; init; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 2)]
    public string OfficeName { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 2)]
    public string City { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 2)]
    public string Country { get; init; } = string.Empty;

    [Required, StringLength(300, MinimumLength = 3)]
    public string Address { get; init; } = string.Empty;

    [StringLength(20)]
    public string? Phone { get; init; }

    [EmailAddress, StringLength(150)]
    public string? Email { get; init; }

    [Required, StringLength(80)]
    public string TimeZone { get; init; } = "Asia/Karachi";

    [Required, StringLength(10, MinimumLength = 3)]
    public string CurrencyCode { get; init; } = "PKR";

    public bool IsHeadOffice { get; init; }
}

public sealed record UpdateOfficeRequest
{
    [Required, StringLength(150, MinimumLength = 2)]
    public string OfficeName { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 2)]
    public string City { get; init; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 2)]
    public string Country { get; init; } = string.Empty;

    [Required, StringLength(300, MinimumLength = 3)]
    public string Address { get; init; } = string.Empty;

    [StringLength(20)]
    public string? Phone { get; init; }

    [EmailAddress, StringLength(150)]
    public string? Email { get; init; }

    [Required, StringLength(80)]
    public string TimeZone { get; init; } = "Asia/Karachi";

    [Required, StringLength(10, MinimumLength = 3)]
    public string CurrencyCode { get; init; } = "PKR";

    public bool IsHeadOffice { get; init; }
    public bool IsActive { get; init; }
}

public sealed record SetOfficeStatusRequest(bool IsActive);
