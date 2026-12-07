using System.Text.Json;
using EnterpriseRbac.Application.Interfaces;
using EnterpriseRbac.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseRbac.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    private readonly IOfficeContext? _officeContext;

    public AppDbContext(DbContextOptions<AppDbContext> options, IOfficeContext? officeContext = null)
        : base(options)
    {
        _officeContext = officeContext;
    }

    // Evaluated dynamically per query by EF Core Global Query Filters
    private int? CurrentOfficeIdFilter => _officeContext?.CurrentOfficeId;

    public DbSet<Office> Offices => Set<Office>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<RevokedToken> RevokedTokens => Set<RevokedToken>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Designation> Designations => Set<Designation>();
    public DbSet<Page> Pages => Set<Page>();
    public DbSet<RolePagePermission> RolePagePermissions => Set<RolePagePermission>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<MonthlyPayrollSchedule> MonthlyPayrollSchedules => Set<MonthlyPayrollSchedule>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<EmailDeliveryLog> EmailDeliveryLogs => Set<EmailDeliveryLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Office>(e =>
        {
            e.ToTable("Offices", "dbo");
            e.HasKey(x => x.OfficeId);
            e.HasIndex(x => x.OfficeCode).IsUnique();
            e.Property(x => x.OfficeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.OfficeName).HasMaxLength(150).IsRequired();
            e.Property(x => x.City).HasMaxLength(100).IsRequired();
            e.Property(x => x.Country).HasMaxLength(100).IsRequired();
            e.Property(x => x.Address).HasMaxLength(300).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(30);
            e.Property(x => x.Email).HasMaxLength(150);
            e.Property(x => x.TimeZone).HasMaxLength(80).IsRequired();
            e.Property(x => x.CurrencyCode).HasMaxLength(10).IsRequired();
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<Role>(e =>
        {
            e.ToTable("Roles", "dbo");
            e.HasKey(x => x.RoleId);
            e.Property(x => x.RoleId).ValueGeneratedNever();
            e.HasIndex(x => x.RoleName).IsUnique();
            e.Property(x => x.RoleName).HasMaxLength(50).IsRequired();
            e.Property(x => x.Description).HasMaxLength(250).IsRequired();
        });

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users", "dbo");
            e.HasKey(x => x.UserId);
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(150).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(256).IsRequired();
            e.HasOne(x => x.Office).WithMany(o => o.Users).HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Role).WithMany(r => r.Users).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !x.IsDeleted && (CurrentOfficeIdFilter == null || x.OfficeId == CurrentOfficeIdFilter));
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.ToTable("RefreshTokens", "dbo");
            e.HasKey(x => x.RefreshTokenId);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            e.Property(x => x.CreatedByIp).HasMaxLength(64);
            e.Property(x => x.ReplacedByTokenHash).HasMaxLength(128);
            e.Property(x => x.RevocationReason).HasMaxLength(200);
            e.HasOne(x => x.User).WithMany(u => u.RefreshTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RevokedToken>(e =>
        {
            e.ToTable("RevokedTokens", "dbo");
            e.HasKey(x => x.RevokedTokenId);
            e.HasIndex(x => x.Jti).IsUnique();
            e.Property(x => x.Jti).HasMaxLength(64).IsRequired();
            e.Property(x => x.Reason).HasMaxLength(200);
        });

        modelBuilder.Entity<Department>(e =>
        {
            e.ToTable("Departments", "dbo");
            e.HasKey(x => x.DepartmentId);
            e.HasIndex(x => new { x.OfficeId, x.DepartmentCode }).IsUnique();
            e.Property(x => x.DepartmentCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.DepartmentName).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(300);
            e.HasOne(x => x.Office).WithMany(o => o.Departments).HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !x.IsDeleted && (CurrentOfficeIdFilter == null || x.OfficeId == CurrentOfficeIdFilter));
        });

        modelBuilder.Entity<Designation>(e =>
        {
            e.ToTable("Designations", "dbo");
            e.HasKey(x => x.DesignationId);
            e.HasIndex(x => new { x.OfficeId, x.DesignationCode }).IsUnique();
            e.Property(x => x.DesignationCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.DesignationName).HasMaxLength(120).IsRequired();
            e.HasOne(x => x.Office).WithMany(o => o.Designations).HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !x.IsDeleted && (CurrentOfficeIdFilter == null || x.OfficeId == CurrentOfficeIdFilter));
        });

        modelBuilder.Entity<Page>(e =>
        {
            e.ToTable("Pages", "dbo");
            e.HasKey(x => x.PageId);
            e.HasIndex(x => x.PageKey).IsUnique();
            e.Property(x => x.PageKey).HasMaxLength(80).IsRequired();
            e.Property(x => x.PageTitle).HasMaxLength(120).IsRequired();
            e.Property(x => x.RoutePath).HasMaxLength(200);
            e.Property(x => x.IconName).HasMaxLength(60);
            e.HasOne(x => x.ParentPage).WithMany(p => p.ChildPages).HasForeignKey(x => x.ParentPageId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !x.IsDeleted);
        });

        modelBuilder.Entity<RolePagePermission>(e =>
        {
            e.ToTable("RolePagePermissions", "dbo");
            e.HasKey(x => x.PermissionId);
            e.HasIndex(x => new { x.OfficeId, x.RoleId, x.PageId }).IsUnique();
            e.HasOne(x => x.Office).WithMany(o => o.RolePagePermissions).HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Role).WithMany(r => r.RolePagePermissions).HasForeignKey(x => x.RoleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Page).WithMany(p => p.RolePagePermissions).HasForeignKey(x => x.PageId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Employee>(e =>
        {
            e.ToTable("Employees", "dbo");
            e.HasKey(x => x.EmployeeId);
            e.HasIndex(x => new { x.OfficeId, x.EmployeeCode }).IsUnique();
            e.HasIndex(x => x.CNIC).IsUnique();
            e.HasIndex(x => x.OfficialEmail).IsUnique();
            e.Property(x => x.EmployeeCode).HasMaxLength(32).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.FatherOrSpouseName).HasMaxLength(150).IsRequired();
            e.Property(x => x.CNIC).HasMaxLength(20).IsRequired();
            e.Property(x => x.Gender).HasMaxLength(20).IsRequired();
            e.Property(x => x.MaritalStatus).HasMaxLength(20).IsRequired();
            e.Property(x => x.BloodGroup).HasMaxLength(10);
            e.Property(x => x.ProfilePhotoUrl).HasMaxLength(500);
            e.Property(x => x.PersonalEmail).HasMaxLength(150);
            e.Property(x => x.OfficialEmail).HasMaxLength(150).IsRequired();
            e.Property(x => x.PhoneNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.EmergencyContactName).HasMaxLength(150).IsRequired();
            e.Property(x => x.EmergencyContactPhone).HasMaxLength(30).IsRequired();
            e.Property(x => x.CurrentAddress).HasMaxLength(400).IsRequired();
            e.Property(x => x.PermanentAddress).HasMaxLength(400).IsRequired();
            e.Property(x => x.City).HasMaxLength(100).IsRequired();
            e.Property(x => x.Country).HasMaxLength(100).IsRequired();
            e.Property(x => x.EmploymentType).HasMaxLength(30).IsRequired();
            e.Property(x => x.EmploymentStatus).HasMaxLength(30).IsRequired();
            e.Property(x => x.BankName).HasMaxLength(120).IsRequired();
            e.Property(x => x.BankBranchCode).HasMaxLength(30);
            e.Property(x => x.BankAccountTitle).HasMaxLength(150).IsRequired();
            e.Property(x => x.BankAccountNumber).HasMaxLength(60).IsRequired();
            e.Property(x => x.BasicSalary).HasColumnType("decimal(18,2)");
            e.Property(x => x.Allowances).HasColumnType("decimal(18,2)");
            e.Property(x => x.GrossSalary).HasColumnType("decimal(18,2)")
                .HasComputedColumnSql("CAST(BasicSalary + Allowances AS DECIMAL(18,2))", stored: true);
            e.Property(x => x.TaxStatus).HasMaxLength(30).IsRequired();
            e.Property(x => x.NTN).HasMaxLength(30);

            e.HasOne(x => x.Office).WithMany(o => o.Employees).HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Department).WithMany(d => d.Employees).HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Designation).WithMany(d => d.Employees).HasForeignKey(x => x.DesignationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ReportingManager).WithMany().HasForeignKey(x => x.ReportingManagerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithOne(u => u.Employee).HasForeignKey<Employee>(x => x.UserId).OnDelete(DeleteBehavior.Restrict);

            e.HasQueryFilter(x => !x.IsDeleted && (CurrentOfficeIdFilter == null || x.OfficeId == CurrentOfficeIdFilter));
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLogs", "dbo");
            e.HasKey(x => x.AuditLogId);
            e.Property(x => x.Action).HasMaxLength(50).IsRequired();
            e.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(100);
            e.Property(x => x.UserEmail).HasMaxLength(150);
            e.Property(x => x.IpAddress).HasMaxLength(64);
        });

        modelBuilder.Entity<MonthlyPayrollSchedule>(e =>
        {
            e.ToTable("MonthlyPayrollSchedules", "dbo");
            e.HasKey(x => x.PayrollScheduleId);
            e.HasIndex(x => new { x.EmployeeId, x.PayYear, x.PayMonth }).IsUnique();
            e.Property(x => x.BasicSalary).HasColumnType("decimal(18,2)");
            e.Property(x => x.Allowances).HasColumnType("decimal(18,2)");
            e.Property(x => x.Bonus).HasColumnType("decimal(18,2)");
            e.Property(x => x.Deductions).HasColumnType("decimal(18,2)");
            e.Property(x => x.NetSalary).HasColumnType("decimal(18,2)")
                .HasComputedColumnSql("CAST(BasicSalary + Allowances + Bonus - Deductions AS DECIMAL(18,2))", stored: true);
            e.Property(x => x.ScheduleScope).HasMaxLength(20).IsRequired();
            e.Property(x => x.SlipNumber).HasMaxLength(50);
            e.Property(x => x.EmailStatus).HasMaxLength(30).IsRequired();
            e.Property(x => x.PaymentStatus).HasMaxLength(30).IsRequired();
            e.HasOne(x => x.Office).WithMany().HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !x.IsDeleted && (CurrentOfficeIdFilter == null || x.OfficeId == CurrentOfficeIdFilter));
        });

        modelBuilder.Entity<AttendanceRecord>(e =>
        {
            e.ToTable("AttendanceRecords", "dbo");
            e.HasKey(x => x.AttendanceId);
            e.HasIndex(x => new { x.EmployeeId, x.AttendanceDate }).IsUnique();
            e.Property(x => x.Status).HasMaxLength(30).IsRequired();
            e.Property(x => x.Remarks).HasMaxLength(300);
            e.HasOne(x => x.Office).WithMany().HasForeignKey(x => x.OfficeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => !x.IsDeleted && (CurrentOfficeIdFilter == null || x.OfficeId == CurrentOfficeIdFilter));
        });

        modelBuilder.Entity<EmailDeliveryLog>(e =>
        {
            e.ToTable("EmailDeliveryLogs", "dbo");
            e.HasKey(x => x.EmailLogId);
            e.Property(x => x.RecipientEmail).HasMaxLength(150).IsRequired();
            e.Property(x => x.Subject).HasMaxLength(250).IsRequired();
            e.Property(x => x.Status).HasMaxLength(30).IsRequired();
            e.Property(x => x.ProviderMessageId).HasMaxLength(120);
            e.Property(x => x.ErrorMessage).HasMaxLength(1000);
        });
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var userId = _officeContext?.CurrentUserId > 0 ? _officeContext.CurrentUserId : (int?)null;
        var userEmail = _officeContext?.CurrentUserEmail;
        var ip = _officeContext?.ClientIp;

        var pendingAudits = new List<(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry Entry, AuditLog Log)>();

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy ??= userId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = userId;
            }
        }

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog or RefreshToken or RevokedToken)
                continue;

            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            {
                int? entityOfficeId = entry.Entity is IOfficeScoped scoped
                    ? scoped.OfficeId
                    : (entry.Entity is Office off ? off.OfficeId : _officeContext?.CurrentOfficeId);

                var action = entry.State switch
                {
                    EntityState.Added => "Create",
                    EntityState.Modified => (entry.Entity is AuditableEntity ae && ae.IsDeleted) ? "SoftDelete" : "Update",
                    EntityState.Deleted => "Delete",
                    _ => "Change"
                };

                var oldVals = entry.State == EntityState.Modified
                    ? SerializeProperties(entry.Properties.Where(p => p.IsModified && !IsSensitiveProperty(p.Metadata.Name))
                        .ToDictionary(p => p.Metadata.Name, p => p.OriginalValue))
                    : null;

                var newVals = entry.State is EntityState.Added or EntityState.Modified
                    ? SerializeProperties(entry.Properties
                        .Where(p => (entry.State == EntityState.Added || p.IsModified) && !IsSensitiveProperty(p.Metadata.Name))
                        .ToDictionary(p => p.Metadata.Name, p => p.CurrentValue))
                    : null;

                var log = new AuditLog
                {
                    OfficeId = entityOfficeId,
                    UserId = userId,
                    UserEmail = string.IsNullOrWhiteSpace(userEmail) ? null : userEmail,
                    Action = action,
                    EntityName = entry.Entity.GetType().Name,
                    OldValues = oldVals,
                    NewValues = newVals,
                    IpAddress = ip,
                    TimestampUtc = now
                };
                pendingAudits.Add((entry, log));
            }
        }

        var result = await base.SaveChangesAsync(cancellationToken);

        if (pendingAudits.Count > 0)
        {
            foreach (var (entry, log) in pendingAudits)
            {
                var pkProp = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey());
                log.EntityId = pkProp?.CurrentValue?.ToString();
                AuditLogs.Add(log);
            }
            await base.SaveChangesAsync(cancellationToken);
        }

        return result;
    }

    private static bool IsSensitiveProperty(string name) =>
        name is nameof(User.PasswordHash) or nameof(User.SecurityStamp);

    private static string? SerializeProperties(Dictionary<string, object?> dict) =>
        dict.Count == 0 ? null : JsonSerializer.Serialize(dict);
}
