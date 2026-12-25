using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Controllers;
using UserApi.Core.Models.DTOs;
using UserApi.Services.Observability;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class ObservabilityTests
{
    private readonly PostgresFixture _fixture;

    public ObservabilityTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public void LiveHealth_ReturnsTypedHealthyResponse()
    {
        using var db = _fixture.CreateDbContext();
        var result = new HealthController(db).Live();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ServiceHealthResponseDto>(ok.Value);
        Assert.Equal("Healthy", response.Status);
        Assert.Empty(response.Dependencies);
    }

    [Fact]
    public async Task ReadyHealth_VerifiesDatabaseAndPendingMigrations()
    {
        await using var db = _fixture.CreateDbContext();
        var result = await new HealthController(db).Ready(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ServiceHealthResponseDto>(ok.Value);
        Assert.Equal("Healthy", response.Status);
        Assert.Contains(
            response.Dependencies,
            dependency => dependency is { Name: "postgresql", Status: "Healthy" });
        Assert.Contains(
            response.Dependencies,
            dependency => dependency is { Name: "migrations", Status: "Healthy" });
    }

    [Fact]
    public void OperationalTelemetry_TracksDomainOutcomesWithoutSensitivePayloads()
    {
        using var telemetry = new OperationalTelemetry();
        telemetry.RecordAuthSessionCreated();
        telemetry.RecordAuthRotation();
        telemetry.RecordAuthReuseDetected();
        telemetry.RecordRefundCompleted(12.5);
        telemetry.RecordOrderTransition(2.5, succeeded: true);
        telemetry.RecordOrderTransition(1.5, succeeded: false);
        telemetry.RecordOutboxPublished();
        telemetry.RecordOutboxRetry();
        telemetry.RecordOutboxDeadLetter();

        var snapshot = telemetry.Snapshot();

        Assert.Equal(1, snapshot.AuthSessionsCreated);
        Assert.Equal(1, snapshot.AuthRefreshRotations);
        Assert.Equal(1, snapshot.AuthRefreshReuseDetections);
        Assert.Equal(1, snapshot.RefundsCompleted);
        Assert.Equal(1, snapshot.OrderTransitionsSucceeded);
        Assert.Equal(1, snapshot.OrderTransitionsFailed);
        Assert.Equal(1, snapshot.OutboxPublished);
        Assert.Equal(1, snapshot.OutboxRetriesScheduled);
        Assert.Equal(1, snapshot.OutboxDeadLetters);
    }

    [Fact]
    public void MetricsEndpoint_RequiresAdminOrOperatorRole()
    {
        var authorize = typeof(AdminObservabilityController)
            .GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorize);
        Assert.Equal("Admin,Operator", authorize!.Roles);
    }
}
