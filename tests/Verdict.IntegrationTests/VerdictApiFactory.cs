using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Verdict.IntegrationTests;

internal sealed class VerdictApiFactory : WebApplicationFactory<Program>
{
    public VerdictApiFactory(string connectionString)
    {
        Environment.SetEnvironmentVariable("ConnectionStrings__Verdict", connectionString);
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Development");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
    }
}
