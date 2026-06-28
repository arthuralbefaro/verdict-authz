using Microsoft.AspNetCore.Http;
using Shouldly;
using Verdict.Api.Multitenancy;
using Verdict.SharedKernel;
using Xunit;

namespace Verdict.IntegrationTests;

public sealed class TenantResolutionMiddlewareTests
{
    [Fact]
    public async Task Resolves_tenant_from_the_header()
    {
        var tenantId = Guid.NewGuid();
        var tenantContext = new ScopedTenantContext();
        var middleware = new TenantResolutionMiddleware(_ => Task.CompletedTask);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers[TenantResolutionMiddleware.TenantHeader] = tenantId.ToString();

        await middleware.InvokeAsync(httpContext, tenantContext);

        tenantContext.HasTenant.ShouldBeTrue();
        tenantContext.TenantId.ShouldBe(new TenantId(tenantId));
    }

    [Fact]
    public async Task Leaves_context_empty_when_the_header_is_missing()
    {
        var tenantContext = new ScopedTenantContext();
        var middleware = new TenantResolutionMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(new DefaultHttpContext(), tenantContext);

        tenantContext.HasTenant.ShouldBeFalse();
    }

    [Fact]
    public async Task Leaves_context_empty_when_the_header_is_not_a_valid_tenant()
    {
        var tenantContext = new ScopedTenantContext();
        var middleware = new TenantResolutionMiddleware(_ => Task.CompletedTask);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers[TenantResolutionMiddleware.TenantHeader] = "not-a-guid";

        await middleware.InvokeAsync(httpContext, tenantContext);

        tenantContext.HasTenant.ShouldBeFalse();
    }
}
