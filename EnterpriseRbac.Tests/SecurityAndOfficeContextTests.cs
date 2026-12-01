using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EnterpriseRbac.Api.Security;
using EnterpriseRbac.Domain.Entities;
using EnterpriseRbac.Infrastructure.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace EnterpriseRbac.Tests;

public sealed class SecurityAndOfficeContextTests
{
    [Fact]
    public void HttpOfficeContext_SuperAdmin_CanSwitchOfficeViaHeader()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers["X-Office-Id"] = "2";
        ctx.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", "1"),
            new Claim("email", "superadmin@enterprise.local"),
            new Claim("role_id", "1"),
            new Claim("office_id", "1")
        ], "Bearer"));

        var accessor = new HttpContextAccessor { HttpContext = ctx };
        var officeCtx = new HttpOfficeContext(accessor);

        Assert.True(officeCtx.IsSuperAdmin);
        Assert.Equal(2, officeCtx.CurrentOfficeId);

        ctx.Request.Headers["X-Office-Id"] = "0";
        Assert.Null(officeCtx.CurrentOfficeId);
    }

    [Fact]
    public void HttpOfficeContext_Admin_CannotSpoofOfficeViaHeader()
    {
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers["X-Office-Id"] = "99";
        ctx.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", "2"),
            new Claim("email", "admin.isb@enterprise.local"),
            new Claim("role_id", "2"),
            new Claim("office_id", "1")
        ], "Bearer"));

        var accessor = new HttpContextAccessor { HttpContext = ctx };
        var officeCtx = new HttpOfficeContext(accessor);

        Assert.True(officeCtx.IsAdmin);
        Assert.Equal(1, officeCtx.CurrentOfficeId);
    }

    [Fact]
    public void JwtTokenService_ShouldSignWithHmacSha512AndIncludeRequiredClaims()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = "TEST_SECRET_KEY_THAT_IS_AT_LEAST_64_CHARACTERS_LONG_FOR_HMAC_SHA512_SIGNING!",
                ["Jwt:Issuer"] = "EnterpriseRbac.Api",
                ["Jwt:Audience"] = "EnterpriseRbac.Client",
                ["Jwt:AccessTokenMinutes"] = "15"
            })
            .Build();

        var svc = new JwtTokenService(config);
        var stamp = Guid.NewGuid();
        var user = new User
        {
            UserId = 10,
            OfficeId = 2,
            RoleId = 2,
            Email = "admin.lhr@enterprise.local",
            FullName = "Bilal Ahmed",
            SecurityStamp = stamp
        };

        var (token, jti, expiresAtUtc) = svc.GenerateAccessToken(user, "Admin");
        var handler = new JwtSecurityTokenHandler();
        var jwt = handler.ReadJwtToken(token);

        Assert.Equal(SecurityAlgorithms.HmacSha512, jwt.Header.Alg);
        Assert.Equal("10", jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Sub).Value);
        Assert.Equal("2", jwt.Claims.First(c => c.Type == "office_id").Value);
        Assert.Equal("2", jwt.Claims.First(c => c.Type == "role_id").Value);
        Assert.Equal(stamp.ToString(), jwt.Claims.First(c => c.Type == "security_stamp").Value);
        Assert.Equal(jti, jwt.Claims.First(c => c.Type == JwtRegisteredClaimNames.Jti).Value);
        Assert.True(expiresAtUtc > DateTime.UtcNow.AddMinutes(14));
    }
}
