using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Verdict.SharedKernel;

namespace Verdict.Modules.AccessModel.Persistence;

internal sealed class TenantSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly ITenantContext _tenantContext;

    public TenantSaveChangesInterceptor(ITenantContext tenantContext) => _tenantContext = tenantContext;

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Enforce(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Enforce(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void Enforce(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is not ITenantOwned)
            {
                continue;
            }

            if (entry.State is not (EntityState.Added or EntityState.Modified))
            {
                continue;
            }

            if (!_tenantContext.HasTenant)
            {
                throw new InvalidOperationException(
                    "A tenant-owned entity cannot be written without a tenant in context.");
            }

            var current = _tenantContext.TenantId;
            var property = entry.Property("TenantId");
            var value = (TenantId)property.CurrentValue!;

            if (entry.State == EntityState.Added)
            {
                if (value == default)
                {
                    property.CurrentValue = current;
                }
                else if (value != current)
                {
                    throw new InvalidOperationException(
                        $"Cannot write an entity owned by tenant '{value}' while the current tenant is '{current}'.");
                }
            }
            else if (value != current || (TenantId)property.OriginalValue! != current)
            {
                throw new InvalidOperationException(
                    $"Cannot modify an entity outside the current tenant '{current}'.");
            }
        }
    }
}
