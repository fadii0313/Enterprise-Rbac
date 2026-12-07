using System.ComponentModel.DataAnnotations;

namespace EnterpriseRbac.Application.DTOs.Auth;

public sealed record LoginRequest
{
    [Required, EmailAddress, StringLength(150)]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(128, MinimumLength = 6)]
    public string Password { get; init; } = string.Empty;
}

public sealed record ChangePasswordRequest
{
    [Required]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required, StringLength(128, MinimumLength = 8)]
    public string NewPassword { get; init; } = string.Empty;
}

public sealed record AuthUserDto(
    int UserId,
    string Email,
    string FullName,
    int RoleId,
    string RoleName,
    int OfficeId,
    string OfficeCode,
    string OfficeName,
    bool MustChangePassword = false
);

public sealed record LoginResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    AuthUserDto User,
    IReadOnlyList<PageTreeNodeDto> AuthorizedPages
);

public sealed record PageTreeNodeDto
{
    public int PageId { get; init; }
    public int? ParentPageId { get; init; }
    public string PageKey { get; init; } = string.Empty;
    public string PageTitle { get; init; } = string.Empty;
    public string? RoutePath { get; init; }
    public string? IconName { get; init; }
    public int DisplayOrder { get; init; }
    public bool IsMenuVisible { get; init; }
    public bool CanView { get; init; }
    public bool CanCreate { get; init; }
    public bool CanEdit { get; init; }
    public bool CanDelete { get; init; }
    public bool CanExport { get; init; }
    public int TreeLevel { get; init; }
    public List<PageTreeNodeDto> Children { get; init; } = new();
}
