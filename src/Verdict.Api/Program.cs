using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Verdict.Api.HealthChecks;
using Verdict.Modules.AccessModel;
using Verdict.Modules.Audit;
using Verdict.Modules.Decision;
using Verdict.Modules.Tenancy;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Verdict")
    ?? throw new InvalidOperationException("Connection string 'Verdict' is not configured.");

builder.Services.AddOpenApi();

builder.Services
    .AddTenancyModule(connectionString)
    .AddAccessModelModule()
    .AddDecisionModule()
    .AddAuditModule();

builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<ReadinessHealthCheck>("readiness", tags: ["ready"]);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();

    await app.Services.ApplyTenancyMigrationsAsync();
}

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = registration => registration.Tags.Contains("live") });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = registration => registration.Tags.Contains("ready") });

await app.RunAsync();

public partial class Program;
