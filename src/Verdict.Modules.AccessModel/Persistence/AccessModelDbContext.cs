using Microsoft.EntityFrameworkCore;
using Verdict.Modules.AccessModel.Domain;
using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Persistence;

internal sealed class AccessModelDbContext : DbContext
{
    public const string Schema = "access_model";

    private readonly TenantId _currentTenant;

    public AccessModelDbContext(DbContextOptions<AccessModelDbContext> options, ITenantContext tenantContext)
        : base(options)
    {
        _currentTenant = tenantContext.HasTenant ? tenantContext.TenantId : default;
    }

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<Assignment> Assignments => Set<Assignment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Role>(entity =>
        {
            entity.ToTable("roles");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasConversion(id => id.Value, value => new RoleId(value))
                .ValueGeneratedNever();
            entity.Property(e => e.TenantId)
                .HasColumnName("tenant_id")
                .HasConversion(id => id.Value, value => new TenantId(value));
            entity.Property(e => e.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(e => new { e.TenantId, e.Name }).IsUnique();
            entity.HasQueryFilter(e => e.TenantId == _currentTenant);
        });

        modelBuilder.Entity<Permission>(entity =>
        {
            entity.ToTable("permissions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasConversion(id => id.Value, value => new PermissionId(value))
                .ValueGeneratedNever();
            entity.Property(e => e.TenantId)
                .HasColumnName("tenant_id")
                .HasConversion(id => id.Value, value => new TenantId(value));
            entity.Property(e => e.Action).HasMaxLength(200).IsRequired();
            entity.Property(e => e.ResourceType).HasMaxLength(200).IsRequired();
            entity.HasIndex(e => new { e.TenantId, e.Action, e.ResourceType }).IsUnique();
            entity.HasQueryFilter(e => e.TenantId == _currentTenant);
        });

        modelBuilder.Entity<RolePermission>(entity =>
        {
            entity.ToTable("role_permissions");
            entity.HasKey(e => new { e.RoleId, e.PermissionId });
            entity.Property(e => e.RoleId).HasConversion(id => id.Value, value => new RoleId(value));
            entity.Property(e => e.PermissionId).HasConversion(id => id.Value, value => new PermissionId(value));
            entity.Property(e => e.TenantId)
                .HasColumnName("tenant_id")
                .HasConversion(id => id.Value, value => new TenantId(value));
            entity.HasQueryFilter(e => e.TenantId == _currentTenant);
        });

        modelBuilder.Entity<Assignment>(entity =>
        {
            entity.ToTable("assignments");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id)
                .HasConversion(id => id.Value, value => new AssignmentId(value))
                .ValueGeneratedNever();
            entity.Property(e => e.TenantId)
                .HasColumnName("tenant_id")
                .HasConversion(id => id.Value, value => new TenantId(value));
            entity.Property(e => e.SubjectId)
                .HasColumnName("subject_id")
                .HasMaxLength(200)
                .HasConversion(id => id.Value, value => new SubjectId(value));
            entity.Property(e => e.RoleId).HasConversion(id => id.Value, value => new RoleId(value));
            entity.HasIndex(e => new { e.TenantId, e.SubjectId, e.RoleId }).IsUnique();
            entity.HasQueryFilter(e => e.TenantId == _currentTenant);
        });
    }
}
