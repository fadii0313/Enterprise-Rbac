using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EnterpriseRbac.Api.Security;
using EnterpriseRbac.Application.DTOs.Auth;
using EnterpriseRbac.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EnterpriseRbac.Api.Controllers;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting("AuthRateLimit")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    private const string RefreshCookieName = "erp_refresh_token";

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var (response, refreshToken, refreshExpUtc) = await authService.LoginAsync(request, ct);
        SetRefreshCookie(refreshToken, refreshExpUtc);
        return Ok(response);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<LoginResponse>> Refresh(CancellationToken ct)
    {
        var rawToken = Request.Cookies[RefreshCookieName] ?? string.Empty;
        var (response, newRefreshToken, refreshExpUtc) = await authService.RefreshAsync(rawToken, ct);
        SetRefreshCookie(newRefreshToken, refreshExpUtc);
        return Ok(response);
    }

    [HasPermission("dashboard", "view")]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        var jti = User.FindFirstValue(JwtRegisteredClaimNames.Jti);
        var expClaim = User.FindFirstValue(JwtRegisteredClaimNames.Exp);
        DateTime? expUtc = long.TryParse(expClaim, out var sec)
            ? DateTimeOffset.FromUnixTimeSeconds(sec).UtcDateTime
            : null;

        var rawRefresh = Request.Cookies[RefreshCookieName];
        await authService.LogoutAsync(jti, expUtc, rawRefresh, ct);

        Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/api/v1/auth"
        });

        return NoContent();
    }

    [HasPermission("dashboard", "view")]
    [HttpGet("me")]
    public async Task<ActionResult<AuthUserDto>> Me(CancellationToken ct)
    {
        return Ok(await authService.GetMeAsync(ct));
    }

    [HasPermission("dashboard", "view")]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        await authService.ChangePasswordAsync(request, ct);
        return NoContent();
    }

    private void SetRefreshCookie(string token, DateTime expiresAtUtc)
    {
        Response.Cookies.Append(RefreshCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Expires = expiresAtUtc,
            Path = "/api/v1/auth"
        });
    }
}
