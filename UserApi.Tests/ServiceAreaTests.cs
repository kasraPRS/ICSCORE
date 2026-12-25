using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UserApi.Controllers;
using UserApi.Core.Errors;
using NetTopologySuite.Geometries;
using UserApi.Configurations.Options;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models.DTOs.ServiceAreas;
using UserApi.Core.Models.ServiceAreas;
using UserApi.Data;
using UserApi.Services.ServiceAreas;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class ServiceAreaTests
{
    private const int H3Resolution = 8;
    private static readonly GeometryFactory GeometryFactory =
        NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory(4326);

    private readonly PostgresFixture _fixture;

    public ServiceAreaTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public void GeometryValidation_RejectsSelfIntersection()
    {
        var service = CreateGeometryService();
        var geoJson = """
            {"type":"Polygon","coordinates":[[[51.0,35.0],[52.0,36.0],[51.0,36.0],[52.0,35.0],[51.0,35.0]]]}
            """;

        Assert.Throws<BusinessException>(() => service.ParseAndValidateGeoJson(geoJson));
    }

    [Fact]
    public void GeometryValidation_ClosesOpenRing()
    {
        var service = CreateGeometryService();
        var geoJson = """
            {"type":"Polygon","coordinates":[[[51.0,35.0],[51.1,35.0],[51.1,35.1],[51.0,35.1]]]}
            """;

        var geometry = service.ParseAndValidateGeoJson(geoJson);

        Assert.True(geometry.IsValid);
        Assert.Equal(4326, geometry.SRID);
        Assert.True(geometry.Coordinates.First().Equals2D(geometry.Coordinates.Last()));
    }

    [Fact]
    public void GeometryValidation_RejectsNonFiniteCoordinate()
    {
        var service = CreateGeometryService();
        var geoJson = """
            {"type":"Polygon","coordinates":[[[1e999,35.0],[51.1,35.0],[51.1,35.1],[1e999,35.0]]]}
            """;

        var ex = Assert.Throws<BusinessException>(() => service.ParseAndValidateGeoJson(geoJson));

        Assert.Equal(ServiceAreaErrors.InvalidCoordinates.Code, ex.Code);
    }

    [Fact]
    public void AdminServiceAreaDiagnosticEndpoints_RequireAdminOrOperatorAuthorization()
    {
        AssertAdminOperatorGet(nameof(AdminServiceAreasController.GeometryHistory), "{id:int}/geometry-history");
        AssertAdminOperatorGet(nameof(AdminServiceAreasController.Audit), "{id:int}/audit");
        AssertAdminOperatorGet(nameof(AdminServiceAreasController.Overlaps), "{id:int}/overlaps");

        var validate = typeof(AdminServiceAreasController).GetMethod(nameof(AdminServiceAreasController.ValidateGeometry))!;
        Assert.Equal("validate-geometry", validate.GetCustomAttribute<HttpPostAttribute>()?.Template);
        Assert.Equal("Admin,Operator", validate.GetCustomAttribute<AuthorizeAttribute>()?.Roles);

        var testLocation = typeof(AdminServiceAreasController).GetMethod(nameof(AdminServiceAreasController.TestLocation))!;
        Assert.Equal("test-location", testLocation.GetCustomAttribute<HttpPostAttribute>()?.Template);
        Assert.Equal("Admin,Operator", testLocation.GetCustomAttribute<AuthorizeAttribute>()?.Roles);
    }

    [Fact]
    public void ValidateGeometry_ReturnsMetadataForPolygonAndMultiPolygon()
    {
        var service = new ServiceAreaService(null!, CreateGeometryService(), null!, NullLogger<ServiceAreaService>.Instance);

        var polygon = service.ValidateGeometry(new ValidateServiceAreaGeometryRequestDto
        {
            GeoJson = Square(51.0, 35.0, 51.2, 35.2)
        });
        var multiPolygon = service.ValidateGeometry(new ValidateServiceAreaGeometryRequestDto
        {
            GeoJson = """
                {"type":"MultiPolygon","coordinates":[[[[51.0,35.0],[51.1,35.0],[51.1,35.1],[51.0,35.1],[51.0,35.0]]],[[[52.0,36.0],[52.1,36.0],[52.1,36.1],[52.0,36.1],[52.0,36.0]]]]}
                """
        });

        Assert.True(polygon.IsValid);
        Assert.Equal("Polygon", polygon.GeometryType);
        Assert.Equal(4326, polygon.Srid);
        Assert.True(polygon.VertexCount >= 5);
        Assert.True(multiPolygon.IsValid);
        Assert.Equal("MultiPolygon", multiPolygon.GeometryType);
        Assert.Equal(4326, multiPolygon.Srid);
    }

    [Fact]
    public async Task CreateUpdate_AuditAndHistory_ArePersistedAndQueryable()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var service = CreateServiceAreaService(db);
        var runId = Guid.NewGuid().ToString("N");

        var created = await service.CreateAsync(CreateRequest($"audit-{runId}", Square(51.0, 35.0, 51.2, 35.2)), "user-1", "admin@example.com", "127.0.0.1", "corr-1");
        var updated = await service.UpdateAsync(created.ServiceAreaId, new UpdateServiceAreaRequestDto
        {
            Name = "Updated area",
            Description = "Updated description",
            IsActive = true,
            Priority = 7,
            DeliveryFee = 22_000m,
            MinimumOrderAmount = 120_000m,
            Currency = "IRR",
            DisplayColor = "#123456",
            BorderColor = "#654321",
            TimeZoneId = "Asia/Tehran",
            Version = created.Version,
            OperatingHours =
            [
                new ServiceAreaOperatingHourDto
                {
                    DayOfWeek = DayOfWeek.Monday,
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(17, 0),
                    SortOrder = 1
                }
            ]
        }, "user-2", "operator@example.com", "127.0.0.2", "corr-2");

        await service.UpdateGeometryAsync(created.ServiceAreaId, new UpdateServiceAreaGeometryRequestDto
        {
            GeoJson = Square(51.0, 35.0, 51.3, 35.3),
            Version = updated.Version,
            Reason = "Expand coverage"
        }, "user-3", "admin@example.com", "127.0.0.3", "corr-3");

        var stored = await db.ServiceAreas.Include(x => x.OperatingHours).SingleAsync(x => x.ServiceAreaId == created.ServiceAreaId);
        Assert.Equal("#123456", stored.DisplayColor);
        Assert.Equal("#654321", stored.BorderColor);
        Assert.Equal(7, stored.Priority);
        Assert.Equal(22_000m, stored.DeliveryFee);
        Assert.Equal(120_000m, stored.MinimumOrderAmount);
        Assert.Single(stored.OperatingHours);
        Assert.Equal(2, stored.GeometryVersion);
        Assert.Equal(4326, stored.Geometry.SRID);

        var audit = await service.GetAuditAsync(created.ServiceAreaId, new ServiceAreaAuditQueryDto { PageSize = 10 });
        Assert.Contains(audit, x => x.Action == "Created" && x.CorrelationId == "corr-1");
        Assert.Contains(audit, x => x.Action == "Updated" && x.UserId == "user-2");
        Assert.Contains(audit, x => x.Action == "GeometryUpdated" && x.NewGeometryVersion == 2);
        Assert.DoesNotContain(audit, x => (x.AfterJson ?? "").Contains("\"coordinates\"", StringComparison.OrdinalIgnoreCase));

        var filtered = await service.GetAuditAsync(created.ServiceAreaId, new ServiceAreaAuditQueryDto { Action = "Updated" });
        Assert.Single(filtered);
        Assert.Equal("operator@example.com", filtered[0].UserEmail);

        var historyWithoutGeometry = await service.GetHistoryAsync(created.ServiceAreaId);
        Assert.Equal([2, 1], historyWithoutGeometry.Select(x => x.GeometryVersion).ToArray());
        Assert.All(historyWithoutGeometry, x => Assert.Null(x.GeoJson));

        var historyWithGeometry = await service.GetHistoryAsync(created.ServiceAreaId, includeGeometry: true);
        Assert.All(historyWithGeometry, x => Assert.StartsWith("{\"type\":", x.GeoJson));
        Assert.Contains(historyWithGeometry, x => x.GeometryVersion == 2 && x.Reason == "Expand coverage");
    }

    [Fact]
    public async Task Overlaps_ReportAreaOverlapAndIgnoreBoundaryOnlyContact()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        var baseArea = await SeedServiceAreaAsync(db, $"base-{runId}", 5, 10_000m, 0, Square(51.0, 35.0, 51.4, 35.4), createH3: false);
        var overlap = await SeedServiceAreaAsync(db, $"overlap-{runId}", 10, 20_000m, 0, Square(51.2, 35.2, 51.5, 35.5), createH3: false);
        await SeedServiceAreaAsync(db, $"touch-edge-{runId}", 99, 30_000m, 0, Square(51.4, 35.0, 51.6, 35.2), createH3: false);
        await SeedServiceAreaAsync(db, $"touch-vertex-{runId}", 99, 30_000m, 0, Square(51.4, 35.4, 51.6, 35.6), createH3: false);
        var service = CreateServiceAreaService(db);

        var overlaps = await service.GetOverlapsAsync(baseArea.ServiceAreaId);

        var item = Assert.Single(overlaps);
        Assert.Equal(overlap.ServiceAreaId, item.OverlappingServiceAreaId);
        Assert.True(item.IntersectionArea > 0);
        Assert.True(item.OverlapPercentageOfBase > 0);
        Assert.True(item.OverlapPercentageOfOther > 0);
        Assert.Equal(overlap.ServiceAreaId, item.WinningServiceAreaId);
        Assert.Contains("priority", item.ResolutionReason, StringComparison.OrdinalIgnoreCase);
        Assert.Null(item.IntersectionGeoJson);

        var withGeometry = await service.GetOverlapsAsync(baseArea.ServiceAreaId, includeGeometry: true);
        Assert.StartsWith("{\"type\":\"Polygon\"", Assert.Single(withGeometry).IntersectionGeoJson);
    }

    [Fact]
    public async Task InvalidOperatingHours_DoNotPersistAreaOrAudit()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var service = CreateServiceAreaService(db);
        var request = CreateRequest($"bad-hours-{Guid.NewGuid():N}", Square(51.0, 35.0, 51.2, 35.2));
        request.OperatingHours =
        [
            new ServiceAreaOperatingHourDto { DayOfWeek = DayOfWeek.Tuesday, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(12, 0), SortOrder = 1 },
            new ServiceAreaOperatingHourDto { DayOfWeek = DayOfWeek.Tuesday, StartTime = new TimeOnly(11, 0), EndTime = new TimeOnly(13, 0), SortOrder = 2 }
        ];

        await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(request, "user-1", "admin@example.com", null, "corr-bad"));

        Assert.False(await db.ServiceAreas.AnyAsync());
        Assert.False(await db.ServiceAreaAuditLogs.AnyAsync());
        Assert.False(await db.ServiceAreaGeometryHistories.AnyAsync());
    }

    [Fact]
    public async Task LookupAsync_TreatsBoundaryAsInsideAndAppliesMinimum()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        var area = await SeedServiceAreaAsync(db, $"boundary-{runId}", 10, 25_000m, 100_000m, Square(51.0, 35.0, 51.2, 35.2));
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.0m,
            BasketAmount = 50_000m
        });

        Assert.Equal(area.ServiceAreaId, result.ServiceAreaId);
        Assert.True(result.IsCurrentlyActive);
        Assert.False(result.IsServiceable);
        Assert.Equal("MINIMUM_ORDER_NOT_MET", result.FailureCode);
    }

    [Fact]
    public async Task LookupAsync_SelectsHigherPriorityForOverlap()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        await SeedServiceAreaAsync(db, $"overlap-low-{runId}", 1, 10_000m, 0, Square(51.0, 35.0, 51.4, 35.4));
        var high = await SeedServiceAreaAsync(db, $"overlap-high-{runId}", 5, 20_000m, 0, Square(51.1, 35.1, 51.3, 35.3));
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.2m,
            Longitude = 51.2m,
            BasketAmount = 1m
        });

        Assert.True(result.IsServiceable);
        Assert.Equal(high.ServiceAreaId, result.ServiceAreaId);
        Assert.Equal(20_000m, result.DeliveryFee);
    }

    [Fact]
    public async Task LookupAsync_FallsBackToExactPolygonWhenH3Missing()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        var area = await SeedServiceAreaAsync(db, $"fallback-{runId}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2), createH3: false);
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = 1m
        });

        Assert.True(result.IsServiceable);
        Assert.Equal(area.ServiceAreaId, result.ServiceAreaId);
    }

    [Fact]
    public async Task LookupAsync_ReturnsNotFoundWhenPointIsOutsideAllAreas()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        await SeedServiceAreaAsync(db, $"outside-{runId}", 1, 15_000m, 50_000m, Square(51.0, 35.0, 51.2, 35.2));
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 36.0m,
            Longitude = 52.0m,
            BasketAmount = 100_000m
        });

        Assert.False(result.IsServiceable);
        Assert.False(result.IsCurrentlyActive);
        Assert.Null(result.ServiceAreaId);
        Assert.Null(result.DeliveryFee);
        Assert.Null(result.MinimumOrderAmount);
        Assert.Equal("LOCATION_OUTSIDE_SERVICE_AREA", result.FailureCode);
    }

    [Fact]
    public async Task LookupAsync_DoesNotSelectInactiveServiceArea()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        await SeedServiceAreaAsync(db, $"inactive-{runId}", 10, 15_000m, 0, Square(51.0, 35.0, 51.2, 35.2), isActive: false);
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = 100_000m
        });

        Assert.False(result.IsServiceable);
        Assert.Null(result.ServiceAreaId);
        Assert.Equal("LOCATION_OUTSIDE_SERVICE_AREA", result.FailureCode);
    }

    [Fact]
    public async Task LookupAsync_SelectsDeterministicallyWhenPrioritiesAreEqual()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        var first = await SeedServiceAreaAsync(db, $"equal-first-{runId}", 5, 11_000m, 0, Square(51.0, 35.0, 51.2, 35.2), createH3: false);
        var second = await SeedServiceAreaAsync(db, $"equal-second-{runId}", 5, 22_000m, 0, Square(51.0, 35.0, 51.2, 35.2), createH3: false);
        var sameCreatedAt = DateTime.UtcNow.AddMinutes(-1);
        first.CreatedAt = sameCreatedAt;
        second.CreatedAt = sameCreatedAt;
        await db.SaveChangesAsync();

        var h3 = new H3IndexService();
        var h3Cell = h3.GetCell(35.1m, 51.1m, H3Resolution);
        await AddH3CellAsync(db, first, h3Cell);
        await AddH3CellAsync(db, second, h3Cell);
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = 100_000m
        });

        Assert.True(result.IsServiceable);
        Assert.Equal(first.ServiceAreaId, result.ServiceAreaId);
        Assert.True(first.ServiceAreaId < second.ServiceAreaId);
    }

    [Fact]
    public async Task LookupAsync_FallsBackWhenH3CandidateDoesNotCoverPoint()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        var wrong = await SeedServiceAreaAsync(db, $"wrong-candidate-{runId}", 100, 90_000m, 0, Square(52.0, 36.0, 52.2, 36.2), createH3: false);
        var correct = await SeedServiceAreaAsync(db, $"fallback-correct-{runId}", 1, 25_000m, 0, Square(51.0, 35.0, 51.2, 35.2), createH3: false);
        var h3 = new H3IndexService();
        await AddH3CellAsync(db, wrong, h3.GetCell(35.1m, 51.1m, H3Resolution));
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = 100_000m
        });

        Assert.True(result.IsServiceable);
        Assert.Equal(correct.ServiceAreaId, result.ServiceAreaId);
        Assert.Equal(1, result.CandidateCount);
        Assert.Equal(25_000m, result.DeliveryFee);
    }

    [Fact]
    public async Task LookupAsync_SelectsHighestPriorityAmongMultipleH3Candidates()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        var low = await SeedServiceAreaAsync(db, $"multi-low-{runId}", 1, 10_000m, 0, Square(51.0, 35.0, 51.3, 35.3), createH3: false);
        var high = await SeedServiceAreaAsync(db, $"multi-high-{runId}", 10, 30_000m, 0, Square(51.05, 35.05, 51.2, 35.2), createH3: false);
        var wrong = await SeedServiceAreaAsync(db, $"multi-wrong-{runId}", 99, 90_000m, 0, Square(52.0, 36.0, 52.2, 36.2), createH3: false);
        var h3 = new H3IndexService();
        var h3Cell = h3.GetCell(35.1m, 51.1m, H3Resolution);
        await AddH3CellAsync(db, low, h3Cell);
        await AddH3CellAsync(db, high, h3Cell);
        await AddH3CellAsync(db, wrong, h3Cell);
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = 100_000m
        });

        Assert.True(result.IsServiceable);
        Assert.Equal(high.ServiceAreaId, result.ServiceAreaId);
        Assert.Equal(3, result.H3CandidateCount);
        Assert.Equal(2, result.CandidateCount);
        Assert.Equal(10, result.SelectedPriority);
        Assert.Equal(30_000m, result.DeliveryFee);
    }

    [Theory]
    [InlineData(99_999, false, "MINIMUM_ORDER_NOT_MET")]
    [InlineData(100_000, true, null)]
    [InlineData(100_001, true, null)]
    public async Task LookupAsync_EnforcesMinimumOrderAmount(decimal basketAmount, bool expectedServiceable, string? expectedFailureCode)
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        var area = await SeedServiceAreaAsync(db, $"minimum-{runId}", 1, 15_000m, 100_000m, Square(51.0, 35.0, 51.2, 35.2));
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = basketAmount
        });

        Assert.Equal(area.ServiceAreaId, result.ServiceAreaId);
        Assert.Equal(expectedServiceable, result.IsServiceable);
        Assert.Equal(expectedServiceable, result.MeetsMinimumOrder);
        Assert.Equal(expectedFailureCode, result.FailureCode);
    }

    [Fact]
    public async Task LookupAsync_AppliesFullDayExceptionInServiceAreaTimeZone()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(
            db,
            $"closed-exception-{Guid.NewGuid():N}",
            1,
            15_000m,
            0,
            Square(51.0, 35.0, 51.2, 35.2));

        var localDate = new DateOnly(2026, 7, 30);
        db.ServiceAreaExceptionDates.Add(new ServiceAreaExceptionDate
        {
            ServiceAreaId = area.ServiceAreaId,
            Date = localDate,
            IsClosed = true,
            Reason = "Public holiday"
        });
        await db.SaveChangesAsync();

        var evaluatedAtUtc = TehranLocalToUtc(localDate, new TimeOnly(1, 0));
        var result = await CreateLookupService(db).LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = 100_000m,
            EvaluationTime = evaluatedAtUtc
        });

        Assert.False(result.IsServiceable);
        Assert.Equal(ServiceAreaErrors.Closed.Code, result.FailureCode);
    }

    [Fact]
    public async Task LookupAsync_ExceptionHoursOverrideRegularAvailability()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(
            db,
            $"hours-exception-{Guid.NewGuid():N}",
            1,
            15_000m,
            0,
            Square(51.0, 35.0, 51.2, 35.2));

        var localDate = new DateOnly(2026, 7, 30);
        db.ServiceAreaExceptionDates.Add(new ServiceAreaExceptionDate
        {
            ServiceAreaId = area.ServiceAreaId,
            Date = localDate,
            IsClosed = false,
            StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0),
            Reason = "Reduced hours"
        });
        await db.SaveChangesAsync();

        var lookup = CreateLookupService(db);
        var beforeWindow = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            EvaluationTime = TehranLocalToUtc(localDate, new TimeOnly(9, 59))
        });
        var withinWindow = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            EvaluationTime = TehranLocalToUtc(localDate, new TimeOnly(11, 0))
        });

        Assert.False(beforeWindow.IsServiceable);
        Assert.True(withinWindow.IsServiceable);
        Assert.Equal(area.ServiceAreaId, withinWindow.ServiceAreaId);
    }

    [Theory]
    [InlineData(-90.0001, 51.1)]
    [InlineData(90.0001, 51.1)]
    [InlineData(35.1, -180.0001)]
    [InlineData(35.1, 180.0001)]
    public async Task LookupAsync_RejectsInvalidCoordinates(decimal latitude, decimal longitude)
    {
        await using var db = _fixture.IsAvailable ? _fixture.CreateDbContext() : null;
        var lookup = db is null ? CreateLookupService(new ApiDbContext(new DbContextOptionsBuilder<ApiDbContext>().Options)) : CreateLookupService(db);

        var ex = await Assert.ThrowsAsync<BusinessException>(() => lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = latitude,
            Longitude = longitude
        }));

        Assert.Equal("INVALID_COORDINATES", ex.Code);
    }

    [Fact]
    public async Task LookupAsync_StopsWhenCancellationIsRequested()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var runId = Guid.NewGuid().ToString("N");
        await SeedServiceAreaAsync(db, $"cancel-{runId}", 1, 15_000m, 0, Square(51.0, 35.0, 51.2, 35.2));
        var lookup = CreateLookupService(db);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = 100_000m
        }, cts.Token));
    }

    [Fact]
    public async Task LookupAsync_UsesH3CandidateAndConfirmsExactPolygon()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        const decimal latitude = 35.1m;
        const decimal longitude = 51.1m;
        const decimal deliveryFee = 37_500m;
        const decimal minimumOrder = 125_000m;
        var runId = Guid.NewGuid().ToString("N");
        var h3 = new H3IndexService();
        var h3Cell = h3.GetCell(latitude, longitude, H3Resolution);

        int serviceAreaId;
        await using (var seedDb = _fixture.CreateDbContext())
        {
            await ClearServiceAreaDataAsync(seedDb);
            var area = await SeedServiceAreaAsync(
                seedDb,
                $"h3-candidate-{runId}",
                20,
                deliveryFee,
                minimumOrder,
                Square(51.0, 35.0, 51.2, 35.2),
                createH3: false);

            seedDb.ServiceAreaH3Cells.Add(new ServiceAreaH3Cell
            {
                ServiceAreaId = area.ServiceAreaId,
                H3Index = h3Cell,
                Resolution = H3Resolution,
                GeometryVersion = area.GeometryVersion,
                CreatedAt = DateTime.UtcNow
            });
            area.H3IndexedGeometryVersion = area.GeometryVersion;
            area.H3IndexedAt = DateTime.UtcNow;
            await seedDb.SaveChangesAsync();

            serviceAreaId = area.ServiceAreaId;
        }

        await using var db = _fixture.CreateDbContext();
        var savedCandidateCount = await db.ServiceAreaH3Cells
            .AsNoTracking()
            .CountAsync(x =>
                x.ServiceAreaId == serviceAreaId &&
                x.H3Index == h3Cell &&
                x.Resolution == H3Resolution);
        Assert.Equal(1, savedCandidateCount);

        var point = GeometryFactory.CreatePoint(new Coordinate((double)longitude, (double)latitude));
        point.SRID = 4326;
        var exactPolygonContainsPoint = await db.ServiceAreas
            .AsNoTracking()
            .Where(x => x.ServiceAreaId == serviceAreaId)
            .Select(x => x.Geometry.Covers(point))
            .SingleAsync();
        Assert.True(exactPolygonContainsPoint);

        var lookup = CreateLookupService(db);
        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = latitude,
            Longitude = longitude,
            BasketAmount = minimumOrder
        });

        Console.WriteLine($"H3Resolution={H3Resolution}");
        Console.WriteLine($"TestPoint=lat:{latitude},lng:{longitude}");
        Console.WriteLine($"H3Index={h3Cell}");
        Console.WriteLine($"H3CandidateCount={result.CandidateCount}");
        Console.WriteLine($"ExactPolygonCoversPoint={exactPolygonContainsPoint}");

        Assert.True(result.IsServiceable);
        Assert.Equal(serviceAreaId, result.ServiceAreaId);
        Assert.Equal(1, result.CandidateCount);
        Assert.Equal(deliveryFee, result.DeliveryFee);
        Assert.Equal(minimumOrder, result.MinimumOrderAmount);
    }

    [Fact]
    public async Task Create_GeneratesH3Cells()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var service = CreateServiceAreaService(db);
        var runId = Guid.NewGuid().ToString("N");

        var created = await service.CreateAsync(CreateRequest($"create-h3-{runId}", Square(51.0, 35.0, 51.2, 35.2)), null, null, null, null);
        var cellCount = await db.ServiceAreaH3Cells.AsNoTracking().CountAsync(x => x.ServiceAreaId == created.ServiceAreaId);

        Assert.True(cellCount > 0);
        Assert.Equal(created.GeometryVersion, created.GeometryVersion);
        Assert.Equal(cellCount, (await CreateH3RebuildService(db).GetStatusAsync(created.ServiceAreaId)).CellCount);
    }

    [Fact]
    public async Task UpdatePolygon_ReplacesOldH3Cells()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var service = CreateServiceAreaService(db);
        var runId = Guid.NewGuid().ToString("N");
        var created = await service.CreateAsync(CreateRequest($"update-h3-{runId}", Square(51.0, 35.0, 51.2, 35.2)), null, null, null, null);
        var oldCells = await db.ServiceAreaH3Cells.AsNoTracking()
            .Where(x => x.ServiceAreaId == created.ServiceAreaId)
            .Select(x => x.H3Index)
            .ToListAsync();

        await service.UpdateGeometryAsync(created.ServiceAreaId, new UpdateServiceAreaGeometryRequestDto
        {
            GeoJson = Square(52.0, 36.0, 52.2, 36.2),
            Version = created.Version,
            Reason = "integration-test"
        }, null, null, null, null);

        var newCells = await db.ServiceAreaH3Cells.AsNoTracking()
            .Where(x => x.ServiceAreaId == created.ServiceAreaId)
            .Select(x => new { x.H3Index, x.GeometryVersion })
            .ToListAsync();

        Assert.NotEmpty(oldCells);
        Assert.NotEmpty(newCells);
        Assert.All(newCells, x => Assert.Equal(created.GeometryVersion + 1, x.GeometryVersion));
        Assert.Empty(newCells.Select(x => x.H3Index).Intersect(oldCells));
    }

    [Fact]
    public async Task Delete_RemovesH3Cells()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var service = CreateServiceAreaService(db);
        var runId = Guid.NewGuid().ToString("N");
        var created = await service.CreateAsync(CreateRequest($"delete-h3-{runId}", Square(51.0, 35.0, 51.2, 35.2)), null, null, null, null);

        Assert.True(await db.ServiceAreaH3Cells.AnyAsync(x => x.ServiceAreaId == created.ServiceAreaId));
        await service.DeleteAsync(created.ServiceAreaId, null, null, null, null);

        Assert.False(await db.ServiceAreaH3Cells.AsNoTracking().AnyAsync(x => x.ServiceAreaId == created.ServiceAreaId));
    }

    [Fact]
    public async Task Deactivate_PreventsLookup()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var service = CreateServiceAreaService(db);
        var runId = Guid.NewGuid().ToString("N");
        var created = await service.CreateAsync(CreateRequest($"deactivate-{runId}", Square(51.0, 35.0, 51.2, 35.2)), null, null, null, null);
        await service.SetActiveAsync(created.ServiceAreaId, false, null, null, null, null);
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = 100_000m
        });

        Assert.False(result.IsServiceable);
        Assert.Null(result.ServiceAreaId);
        Assert.True(await db.ServiceAreaH3Cells.AsNoTracking().AnyAsync(x => x.ServiceAreaId == created.ServiceAreaId));
    }

    [Fact]
    public async Task Activate_AllowsLookupAgain()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var service = CreateServiceAreaService(db);
        var runId = Guid.NewGuid().ToString("N");
        var created = await service.CreateAsync(CreateRequest($"activate-{runId}", Square(51.0, 35.0, 51.2, 35.2), isActive: false), null, null, null, null);
        await service.SetActiveAsync(created.ServiceAreaId, true, null, null, null, null);
        var lookup = CreateLookupService(db);

        var result = await lookup.LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = 35.1m,
            Longitude = 51.1m,
            BasketAmount = 100_000m
        });

        Assert.True(result.IsServiceable);
        Assert.Equal(created.ServiceAreaId, result.ServiceAreaId);
    }

    [Fact]
    public async Task Rebuild_RecreatesMissingCells()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"rebuild-missing-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2), createH3: false);

        var status = await CreateH3RebuildService(db).RebuildAsync(area.ServiceAreaId);

        Assert.True(status.CellCount > 0);
        Assert.Equal(0, status.PreviousCellCount);
        Assert.Equal(status.CellCount, status.NewCellCount);
    }

    [Fact]
    public async Task Rebuild_IsIdempotent()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"rebuild-idempotent-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2));
        var rebuild = CreateH3RebuildService(db);
        var first = await rebuild.RebuildAsync(area.ServiceAreaId);
        var firstCells = await db.ServiceAreaH3Cells.AsNoTracking().Where(x => x.ServiceAreaId == area.ServiceAreaId).Select(x => x.H3Index).OrderBy(x => x).ToListAsync();

        var second = await rebuild.RebuildAsync(area.ServiceAreaId);
        var secondCells = await db.ServiceAreaH3Cells.AsNoTracking().Where(x => x.ServiceAreaId == area.ServiceAreaId).Select(x => x.H3Index).OrderBy(x => x).ToListAsync();

        Assert.Equal(first.CellCount, second.CellCount);
        Assert.Equal(firstCells, secondCells);
    }

    [Fact]
    public async Task DuplicateCell_IsRejected()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"duplicate-cell-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2), createH3: false);
        var h3Cell = new H3IndexService().GetCell(35.1m, 51.1m, H3Resolution);
        await AddH3CellAsync(db, area, h3Cell);
        db.ServiceAreaH3Cells.Add(new ServiceAreaH3Cell
        {
            ServiceAreaId = area.ServiceAreaId,
            H3Index = h3Cell,
            Resolution = H3Resolution + 1,
            GeometryVersion = area.GeometryVersion + 1,
            CreatedAt = DateTime.UtcNow
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task ResolutionChange_RebuildsCellsWithNewResolution()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"resolution-change-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2));
        var rebuildAtResolution7 = CreateH3RebuildService(db, h3Resolution: 7);

        var status = await rebuildAtResolution7.RebuildAsync(area.ServiceAreaId);
        var resolutions = await db.ServiceAreaH3Cells.AsNoTracking()
            .Where(x => x.ServiceAreaId == area.ServiceAreaId)
            .Select(x => x.Resolution)
            .Distinct()
            .ToListAsync();

        Assert.True(status.CellCount > 0);
        Assert.Equal(new[] { 7 }, resolutions);
    }

    [Fact]
    public async Task Rebuild_DoesNotLeavePartialStateOnFailure()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"rebuild-failure-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2));
        var cellsBefore = await db.ServiceAreaH3Cells.AsNoTracking().Where(x => x.ServiceAreaId == area.ServiceAreaId).Select(x => x.H3Index).OrderBy(x => x).ToListAsync();
        var failingRebuild = CreateH3RebuildService(db, h3: new ThrowingH3IndexService());

        await Assert.ThrowsAsync<BusinessException>(() => failingRebuild.RebuildAsync(area.ServiceAreaId));
        var cellsAfter = await db.ServiceAreaH3Cells.AsNoTracking().Where(x => x.ServiceAreaId == area.ServiceAreaId).Select(x => x.H3Index).OrderBy(x => x).ToListAsync();

        Assert.Equal(cellsBefore, cellsAfter);
    }

    [Fact]
    public async Task GetH3GeoJson_ReturnsServiceAreaAndHexagonalCells()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"h3-geojson-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2));

        using var json = JsonDocument.Parse(await CreateServiceAreaService(db).GetH3GeoJsonAsync(area.ServiceAreaId));
        var features = json.RootElement.GetProperty("features").EnumerateArray().ToList();

        Assert.Equal("FeatureCollection", json.RootElement.GetProperty("type").GetString());
        Assert.Contains(features, f => f.GetProperty("properties").GetProperty("layer").GetString() == "service-area");
        Assert.Contains(features, f => f.GetProperty("properties").GetProperty("layer").GetString() == "h3-cell");
        Assert.True(json.RootElement.GetProperty("metadata").GetProperty("h3CellCount").GetInt32() > 0);
        Assert.Equal(0, json.RootElement.GetProperty("metadata").GetProperty("skippedH3CellCount").GetInt32());
    }

    [Fact]
    public async Task GetH3GeoJson_UsesLongitudeLatitudeOrder()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"h3-order-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2));

        using var json = JsonDocument.Parse(await CreateServiceAreaService(db).GetH3GeoJsonAsync(area.ServiceAreaId));
        var coordinate = FirstH3CellRing(json).EnumerateArray().First();
        var longitude = coordinate[0].GetDouble();
        var latitude = coordinate[1].GetDouble();

        Assert.InRange(longitude, -180, 180);
        Assert.InRange(latitude, -90, 90);
        Assert.InRange(longitude, 50.0, 52.0);
        Assert.InRange(latitude, 34.0, 36.0);
    }

    [Fact]
    public async Task GetH3GeoJson_ClosesEveryCellRing()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"h3-closed-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2));

        using var json = JsonDocument.Parse(await CreateServiceAreaService(db).GetH3GeoJsonAsync(area.ServiceAreaId));
        foreach (var feature in H3CellFeatures(json))
        {
            Assert.Equal("Polygon", feature.GetProperty("geometry").GetProperty("type").GetString());
            var ring = feature.GetProperty("geometry").GetProperty("coordinates")[0].EnumerateArray().ToList();
            Assert.Equal(7, ring.Count);
            Assert.Equal(ring[0][0].GetDouble(), ring[^1][0].GetDouble());
            Assert.Equal(ring[0][1].GetDouble(), ring[^1][1].GetDouble());
        }
    }

    [Fact]
    public async Task GetH3GeoJson_ReturnsOnlyServiceAreaWhenCellsAreMissing()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"h3-missing-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2), createH3: false);

        using var json = JsonDocument.Parse(await CreateServiceAreaService(db).GetH3GeoJsonAsync(area.ServiceAreaId));
        var features = json.RootElement.GetProperty("features").EnumerateArray().ToList();

        Assert.Single(features);
        Assert.Equal("service-area", features[0].GetProperty("properties").GetProperty("layer").GetString());
        Assert.Equal(0, json.RootElement.GetProperty("metadata").GetProperty("h3CellCount").GetInt32());
    }

    [Fact]
    public async Task GetH3GeoJson_ReturnsNotFoundForUnknownArea()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);

        var ex = await Assert.ThrowsAsync<BusinessException>(() => CreateServiceAreaService(db).GetH3GeoJsonAsync(999_999));

        Assert.Equal(ServiceAreaErrors.NotFound.Code, ex.Code);
    }

    [Fact]
    public async Task GetH3GeoJson_ExcludesDeletedArea()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"h3-deleted-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2));
        area.IsDeleted = true;
        await db.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => CreateServiceAreaService(db).GetH3GeoJsonAsync(area.ServiceAreaId));

        Assert.Equal(ServiceAreaErrors.NotFound.Code, ex.Code);
    }

    [Fact]
    public void GetH3GeoJson_RequiresAdminAuthorization()
    {
        var method = typeof(AdminServiceAreasController).GetMethod(nameof(AdminServiceAreasController.H3GeoJson))!;
        var route = method.GetCustomAttribute<HttpGetAttribute>();
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        Assert.Equal("{id:int}/h3-geojson", route?.Template);
        Assert.Equal("Admin,Operator", authorize?.Roles);
        Assert.NotNull(typeof(AdminServiceAreasController).GetCustomAttribute<AuthorizeAttribute>());
    }

    [Fact]
    public async Task GetH3GeoJson_SkipsInvalidH3IndexWithoutCrashing()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        await ClearServiceAreaDataAsync(db);
        var area = await SeedServiceAreaAsync(db, $"h3-invalid-{Guid.NewGuid():N}", 1, 10_000m, 0, Square(51.0, 35.0, 51.2, 35.2), createH3: false);
        db.ServiceAreaH3Cells.Add(new ServiceAreaH3Cell
        {
            ServiceAreaId = area.ServiceAreaId,
            H3Index = "not-a-valid-h3-index",
            Resolution = H3Resolution,
            GeometryVersion = area.GeometryVersion,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        using var json = JsonDocument.Parse(await CreateServiceAreaService(db).GetH3GeoJsonAsync(area.ServiceAreaId));
        var features = json.RootElement.GetProperty("features").EnumerateArray().ToList();

        Assert.Single(features);
        Assert.Equal(1, json.RootElement.GetProperty("metadata").GetProperty("h3CellCount").GetInt32());
        Assert.Equal(1, json.RootElement.GetProperty("metadata").GetProperty("skippedH3CellCount").GetInt32());
    }

    private static async Task ClearServiceAreaDataAsync(ApiDbContext db)
    {
        var databaseName = db.Database.GetDbConnection().Database;
        Assert.Equal("ICSCOREServiceAreaTests", databaseName);

        await db.Database.ExecuteSqlRawAsync("""
            TRUNCATE TABLE
                "ServiceAreaAuditLogs",
                "ServiceAreaExceptionDates",
                "ServiceAreaGeometryHistories",
                "ServiceAreaH3Cells",
                "ServiceAreaH3RebuildLogs",
                "ServiceAreaOperatingHours",
                "ServiceAreas"
            RESTART IDENTITY CASCADE;
            """);
    }

    private static async Task AddH3CellAsync(ApiDbContext db, ServiceArea area, string h3Cell)
    {
        db.ServiceAreaH3Cells.Add(new ServiceAreaH3Cell
        {
            ServiceAreaId = area.ServiceAreaId,
            H3Index = h3Cell,
            Resolution = H3Resolution,
            GeometryVersion = area.GeometryVersion,
            CreatedAt = DateTime.UtcNow
        });
        area.H3IndexedGeometryVersion = area.GeometryVersion;
        area.H3IndexedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    private async Task<ServiceArea> SeedServiceAreaAsync(
        ApiDbContext db,
        string code,
        int priority,
        decimal deliveryFee,
        decimal minimumOrder,
        string geoJson,
        bool createH3 = true,
        bool isActive = true)
    {
        var geometryService = CreateGeometryService();
        var geometry = geometryService.ParseAndValidateGeoJson(geoJson);
        var area = new ServiceArea
        {
            Name = code,
            Code = code,
            Geometry = geometry,
            IsActive = isActive,
            Priority = priority,
            DeliveryFee = deliveryFee,
            MinimumOrderAmount = minimumOrder,
            DisplayColor = "#2F80ED",
            TimeZoneId = "Asia/Tehran",
            GeometryVersion = 1,
            CreatedAt = DateTime.UtcNow
        };

        db.ServiceAreas.Add(area);
        await db.SaveChangesAsync();

        if (createH3)
        {
            var h3 = new H3IndexService();
            foreach (var cell in h3.GetCoveringCells(area.Geometry, H3Resolution))
            {
                db.ServiceAreaH3Cells.Add(new ServiceAreaH3Cell
                {
                    ServiceAreaId = area.ServiceAreaId,
                    H3Index = cell,
                    Resolution = H3Resolution,
                    GeometryVersion = area.GeometryVersion,
                    CreatedAt = DateTime.UtcNow
                });
            }

            area.H3IndexedGeometryVersion = area.GeometryVersion;
            area.H3IndexedAt = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }

        return area;
    }

    private static ServiceAreaGeometryService CreateGeometryService() =>
        new(Options.Create(new ServiceAreaOptions
        {
            MaxGeoJsonSizeBytes = 1_000_000,
            MaxPolygonPoints = 10_000
        }));

    private static ServiceAreaLookupService CreateLookupService(ApiDbContext db) =>
        new(
            db,
            new H3IndexService(),
            Options.Create(new ServiceAreaOptions
            {
                H3Enabled = true,
                H3Resolution = H3Resolution,
                H3FallbackToExactPolygon = true
            }),
            NullLogger<ServiceAreaLookupService>.Instance);

    private static ServiceAreaH3RebuildService CreateH3RebuildService(
        ApiDbContext db,
        IH3IndexService? h3 = null,
        int h3Resolution = H3Resolution) =>
        new(
            db,
            h3 ?? new H3IndexService(),
            Options.Create(new ServiceAreaOptions
            {
                H3Enabled = true,
                H3Resolution = h3Resolution,
                H3FallbackToExactPolygon = true,
                RebuildBatchSize = 100
            }),
            NullLogger<ServiceAreaH3RebuildService>.Instance);

    private static ServiceAreaService CreateServiceAreaService(ApiDbContext db) =>
        new(db, CreateGeometryService(), CreateH3RebuildService(db), NullLogger<ServiceAreaService>.Instance);

    private static CreateServiceAreaRequestDto CreateRequest(string code, string geoJson, bool isActive = true) =>
        new()
        {
            Name = code,
            Code = code,
            GeoJson = geoJson,
            IsActive = isActive,
            Priority = 1,
            DeliveryFee = 10_000m,
            MinimumOrderAmount = 0,
            DisplayColor = "#2F80ED",
            TimeZoneId = "Asia/Tehran"
        };

    private static string Square(double minLng, double minLat, double maxLng, double maxLat) =>
        $$"""{"type":"Polygon","coordinates":[[[{{minLng}},{{minLat}}],[{{maxLng}},{{minLat}}],[{{maxLng}},{{maxLat}}],[{{minLng}},{{maxLat}}],[{{minLng}},{{minLat}}]]]}""";

    private static DateTime TehranLocalToUtc(DateOnly date, TimeOnly time)
    {
        var local = DateTime.SpecifyKind(date.ToDateTime(time), DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(local, TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran"));
    }

    private static IEnumerable<JsonElement> H3CellFeatures(JsonDocument json) =>
        json.RootElement.GetProperty("features")
            .EnumerateArray()
            .Where(f => f.GetProperty("properties").GetProperty("layer").GetString() == "h3-cell");

    private static JsonElement FirstH3CellRing(JsonDocument json) =>
        H3CellFeatures(json)
            .First()
            .GetProperty("geometry")
            .GetProperty("coordinates")[0];

    private static void AssertAdminOperatorGet(string methodName, string template)
    {
        var method = typeof(AdminServiceAreasController).GetMethod(methodName)!;
        Assert.Equal(template, method.GetCustomAttribute<HttpGetAttribute>()?.Template);
        Assert.Equal("Admin,Operator", method.GetCustomAttribute<AuthorizeAttribute>()?.Roles);
    }

    private sealed class ThrowingH3IndexService : IH3IndexService
    {
        public string GetCell(decimal latitude, decimal longitude, int resolution) =>
            throw new InvalidOperationException("H3 failure");

        public IReadOnlyCollection<string> GetCoveringCells(Geometry geometry, int resolution) =>
            throw new InvalidOperationException("H3 failure");
    }
}
