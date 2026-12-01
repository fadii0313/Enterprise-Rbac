using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using EnterpriseRbac.Api.Middleware;
using EnterpriseRbac.Api.Security;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Application.Validators;
using EnterpriseRbac.Infrastructure;
using EnterpriseRbac.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IOfficeContext, HttpOfficeContext>();

builder.Services.AddValidatorsFromAssemblyContaining<LoginRequestValidator>();
builder.Services.AddControllers(options =>
{
    options.Filters.Add<FluentValidationActionFilter>();
});

builder.Services.AddInfrastructure(builder.Configuration);

// Strict JWT Validation Pipeline
var jwtSection = builder.Configuration.GetSection("Jwt");
var secret = jwtSection["Secret"] ?? throw new InvalidOperationException("Jwt:Secret is not configured.");
var issuer = jwtSection["Issuer"] ?? "EnterpriseRbac.Api";
var audience = jwtSection["Audience"] ?? "EnterpriseRbac.Client";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
            ClockSkew = TimeSpan.Zero,
            RoleClaimType = "role",
            NameClaimType = ClaimTypes.Name
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var principal = context.Principal;
                if (principal is null)
                {
                    context.Fail("Invalid token principal.");
                    return;
                }

                var jti = principal.FindFirstValue(JwtRegisteredClaimNames.Jti);
                var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
                var stamp = principal.FindFirstValue("security_stamp");

                if (string.IsNullOrWhiteSpace(jti) || !int.TryParse(sub, out var userId) || !Guid.TryParse(stamp, out var tokenStamp))
                {
                    context.Fail("Token claims are malformed.");
                    return;
                }

                var isRevoked = await db.RevokedTokens.AsNoTracking().AnyAsync(r => r.Jti == jti);
                if (isRevoked)
                {
                    context.Fail("Token has been revoked.");
                    return;
                }

                var user = await db.Users
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Include(u => u.Office)
                    .FirstOrDefaultAsync(u => !u.IsDeleted && u.UserId == userId);

                if (user is null || !user.IsActive || !user.Office.IsActive || user.SecurityStamp != tokenStamp)
                {
                    context.Fail("User session is no longer valid.");
                }
            }
        };
    });

// Default-Deny Authorization Policy
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();

// Rate Limiting for /api/v1/auth/*
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("AuthRateLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173"];
        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Security Headers
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    app.UseHttpsRedirection();
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseCors("FrontendPolicy");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapFallbackToFile("index.html").AllowAnonymous();

// Startup Endpoint Security Audit Guard: throws if any non-anonymous endpoint lacks explicit authorization
EndpointSecurityAuditGuard.VerifyAllEndpointsSecured(app.Services.GetRequiredService<EndpointDataSource>());

// Seed database on startup when SQL Server is reachable
try
{
    await DbSeeder.SeedAsync(app.Services);
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "Database seeding skipped or failed on startup. Ensure SQL Server is running and ConnectionStrings:DefaultConnection is valid.");
}

app.Run();
