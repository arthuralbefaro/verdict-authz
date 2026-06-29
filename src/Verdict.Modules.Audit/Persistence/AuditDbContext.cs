using Microsoft.EntityFrameworkCore;
using Verdict.Modules.Audit.Domain;
using Verdict.SharedKernel;

namespace Verdict.Modules.Audit.Persistence;

internal sealed class AuditDbContext : DbContext
{
    public const string Schema = "audit";

    private readonly TenantId _currentTenant;

    public AuditDbContext(DbContextOptions<AuditDbContext> options, ITenantContext tenantContext)
        : base(options)
    {
        _currentTenant = tenantContext.HasTenant ? tenantContext.TenantId : default;
    }

    public DbSet<AuditRecord> DecisionRecords => Set<AuditRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<AuditRecord>(entity =>
        {
            entity.ToTable("decision_records");
            entity.HasKey(e => e.DecisionId);
            entity.Property(e => e.DecisionId).HasColumnName("decision_id").ValueGeneratedNever();
            entity.Property(e => e.TenantId)
                .HasColumnName("tenant_id")
                .HasConversion(id => id.Value, value => new TenantId(value));
            entity.Property(e => e.Subject).HasColumnName("subject").HasMaxLength(200).IsRequired();
            entity.Property(e => e.Action).HasColumnName("action").HasMaxLength(200).IsRequired();
            entity.Property(e => e.ResourceType).HasColumnName("resource_type").HasMaxLength(200).IsRequired();
            entity.Property(e => e.Allowed).HasColumnName("allowed");
            entity.Property(e => e.Reason).HasColumnName("reason").HasMaxLength(100).IsRequired();
            entity.Property(e => e.DecidedAt).HasColumnName("decided_at");
            entity.HasQueryFilter(e => e.TenantId == _currentTenant);
        });
    }
}
