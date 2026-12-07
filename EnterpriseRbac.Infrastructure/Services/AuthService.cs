using EnterpriseRbac.Application.DTOs.Auth;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Domain.Exceptions;
using EnterpriseRbac.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace EnterpriseRbac.Infrastructure.Services;

public sealed class AuthService(
    AppDbContext db,
    IJwtTokenService jwtTokenService,
    IPageService pageService,
    IOfficeContext officeContext,
    IAuditLogService auditLogService,
    IConfiguration? configuration = null) : IAuthService
{
    private int RefreshTokenMinutes =>
        int.TryParse(configuration?["Jwt:RefreshTokenMinutes"], out var m) && m > 0 ? m : 15;
    public async Task<(LoginResponse Response, string RefreshToken, DateTime RefreshExpiresAtUtc)> LoginAsync(
        LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users
            .IgnoreQueryFilters()
            .Include(u => u.Role)
            .Include(u => u.Office)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Email.ToLower() == email, ct);

        if (user is null)
            throw new UnauthorizedException("Invalid email or password.");

        if (!user.IsActive || !user.Office.IsActive)
            throw new UnauthorizedException("Your account or assigned office is inactive.");

        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc > DateTime.UtcNow)
            throw new UnauthorizedException("Account is temporarily locked due to multiple failed login attempts.");

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= 5)
            {
                user.LockoutEndUtc = DateTime.UtcNow.AddMinutes(15);
                user.FailedLoginCount = 0;
            }
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedException("Invalid email or password.");
        }

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        user.LastLoginAt = DateTime.UtcNow;

        var (accessToken, _, accessExpUtc) = jwtTokenService.GenerateAccessToken(user, user.Role.RoleName);
        var rawRefresh = jwtTokenService.GenerateRefreshTokenRaw();
        var refreshHash = jwtTokenService.HashToken(rawRefresh);
        var refreshExpUtc = DateTime.UtcNow.AddMinutes(RefreshTokenMinutes);

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.UserId,
            TokenHash = refreshHash,
            TokenFamilyId = Guid.NewGuid(),
            ExpiresAtUtc = refreshExpUtc,
            CreatedByIp = officeContext.ClientIp
        });

        await db.SaveChangesAsync(ct);

        await auditLogService.WriteAsync(
            user.OfficeId, user.UserId, user.Email, "Login", "User", user.UserId.ToString(),
            null, null, officeContext.ClientIp, ct);

        var tree = await pageService.GetAuthorizedPageTreeAsync(user.RoleId, user.RoleId == 1 ? null : user.OfficeId, ct);

        var dto = new AuthUserDto(
            user.UserId,
            user.Email,
            user.FullName,
            user.RoleId,
            user.Role.RoleName,
            user.OfficeId,
            user.Office.OfficeCode,
            user.Office.OfficeName,
            user.MustChangePassword
        );

        return (new LoginResponse(accessToken, accessExpUtc, dto, tree), rawRefresh, refreshExpUtc);
    }

    public async Task<(LoginResponse Response, string NewRefreshToken, DateTime RefreshExpiresAtUtc)> RefreshAsync(
        string refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new UnauthorizedException("Refresh token is missing.");

        var hash = jwtTokenService.HashToken(refreshToken);
        var existing = await db.RefreshTokens
            .Include(rt => rt.User)
            .ThenInclude(u => u.Role)
            .Include(rt => rt.User)
            .ThenInclude(u => u.Office)
            .FirstOrDefaultAsync(rt => rt.TokenHash == hash, ct);

        if (existing is null)
            throw new UnauthorizedException("Invalid refresh token.");

        // Reuse / Theft Detection: if an already-revoked token is replayed, revoke the entire token family!
        if (existing.IsRevoked)
        {
            var familyTokens = await db.RefreshTokens
                .Where(rt => rt.TokenFamilyId == existing.TokenFamilyId && rt.RevokedAtUtc == null)
                .ToListAsync(ct);

            foreach (var ft in familyTokens)
            {
                ft.RevokedAtUtc = DateTime.UtcNow;
                ft.RevocationReason = "Token reuse detected - family revoked";
            }
            await db.SaveChangesAsync(ct);
            throw new UnauthorizedException("Refresh token reuse detected. All sessions in this family have been revoked.");
        }

        if (existing.IsExpired)
            throw new UnauthorizedException("Refresh token has expired.");

        var user = existing.User;
        if (user.IsDeleted || !user.IsActive || !user.Office.IsActive)
            throw new UnauthorizedException("User account or office is inactive.");

        var newRawRefresh = jwtTokenService.GenerateRefreshTokenRaw();
        var newHash = jwtTokenService.HashToken(newRawRefresh);
        var newRefreshExp = DateTime.UtcNow.AddMinutes(RefreshTokenMinutes);

        existing.RevokedAtUtc = DateTime.UtcNow;
        existing.ReplacedByTokenHash = newHash;
        existing.RevocationReason = "Rotated";

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.UserId,
            TokenHash = newHash,
            TokenFamilyId = existing.TokenFamilyId,
            ExpiresAtUtc = newRefreshExp,
            CreatedByIp = officeContext.ClientIp
        });

        await db.SaveChangesAsync(ct);

        var (accessToken, _, accessExpUtc) = jwtTokenService.GenerateAccessToken(user, user.Role.RoleName);
        var tree = await pageService.GetAuthorizedPageTreeAsync(user.RoleId, user.RoleId == 1 ? null : user.OfficeId, ct);

        var dto = new AuthUserDto(
            user.UserId,
            user.Email,
            user.FullName,
            user.RoleId,
            user.Role.RoleName,
            user.OfficeId,
            user.Office.OfficeCode,
            user.Office.OfficeName,
            user.MustChangePassword
        );

        return (new LoginResponse(accessToken, accessExpUtc, dto, tree), newRawRefresh, newRefreshExp);
    }

    public async Task LogoutAsync(string? accessTokenJti, DateTime? accessTokenExpUtc, string? refreshToken, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(accessTokenJti))
        {
            var alreadyRevoked = await db.RevokedTokens.AnyAsync(r => r.Jti == accessTokenJti, ct);
            if (!alreadyRevoked)
            {
                db.RevokedTokens.Add(new RevokedToken
                {
                    Jti = accessTokenJti,
                    UserId = officeContext.CurrentUserId,
                    ExpiresAtUtc = accessTokenExpUtc ?? DateTime.UtcNow.AddMinutes(15),
                    Reason = "User logout"
                });
            }
        }

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = jwtTokenService.HashToken(refreshToken);
            var rt = await db.RefreshTokens.FirstOrDefaultAsync(x => x.TokenHash == hash, ct);
            if (rt is not null && !rt.IsRevoked)
            {
                rt.RevokedAtUtc = DateTime.UtcNow;
                rt.RevocationReason = "User logout";
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<AuthUserDto> GetMeAsync(CancellationToken ct)
    {
        var user = await db.Users
            .IgnoreQueryFilters()
            .Include(u => u.Role)
            .Include(u => u.Office)
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.UserId == officeContext.CurrentUserId, ct)
            ?? throw new NotFoundException("Authenticated user not found.");

        return new AuthUserDto(
            user.UserId,
            user.Email,
            user.FullName,
            user.RoleId,
            user.Role.RoleName,
            user.OfficeId,
            user.Office.OfficeCode,
            user.Office.OfficeName,
            user.MustChangePassword
        );
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await db.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.UserId == officeContext.CurrentUserId, ct)
            ?? throw new NotFoundException("Authenticated user not found.");

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
            throw new DomainValidationException("Current password is incorrect.");

        if (request.CurrentPassword == request.NewPassword)
            throw new DomainValidationException("New password must be different from your current password.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.MustChangePassword = false;
        user.SecurityStamp = Guid.NewGuid();
        await db.SaveChangesAsync(ct);

        await auditLogService.WriteAsync(
            user.OfficeId, user.UserId, user.Email, "ChangePassword", "User", user.UserId.ToString(),
            null, "{\"PasswordUpdated\":true}", officeContext.ClientIp, ct);
    }
}
