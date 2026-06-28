using Verdict.SharedKernel;

namespace Verdict.Api.Multitenancy;

internal sealed class TenantResolutionMiddleware
{
    public const string TenantHeader = "X-Tenant-Id";

    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context, ScopedTenantContext tenantContext)
    {
        if (context.Request.Headers.TryGetValue(TenantHeader, out var values)
            && Guid.TryParse(values.ToString(), out var tenantId)
            && tenantId != Guid.Empty)
        {
            tenantContext.Set(new TenantId(tenantId));
        }

        return _next(context);
    }
}
