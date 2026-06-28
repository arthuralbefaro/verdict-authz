using Microsoft.EntityFrameworkCore;
using Verdict.Modules.Tenancy.Domain;
using Verdict.SharedKernel;

namespace Verdict.Modules.Tenancy.Persistence;

internal sealed class TenancyDbContext : DbContext
{
    public const string Schema = "tenancy";

    public TenancyDbContext(DbContextOptions<TenancyDbContext> options)
        : base(options)
    {
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Tenant>(entity =>
        {
            entity.ToTable("tenants");
            entity.HasKey(t => t.Id);

            entity.Property(t => t.Id)
                .HasConversion(id => id.Value, value => new TenantId(value))
                .ValueGeneratedNever();

            entity.Property(t => t.Name)
                .HasMaxLength(200)
                .IsRequired();
        });
    }
}
