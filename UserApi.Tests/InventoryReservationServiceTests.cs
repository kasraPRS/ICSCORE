using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using UserApi.Configurations.Options;
using UserApi.Core.Exceptions;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Inventory;
using UserApi.Core.Models.Inventory;
using UserApi.Data;
using UserApi.Services.Inventory;

namespace UserApi.Tests;

[CollectionDefinition(nameof(PostgresCollection), DisableParallelization = true)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>;

public sealed class PostgresFixture : IAsyncLifetime
{
    private const string TestDatabaseName = "ICSCOREServiceAreaTests";
    private NpgsqlDataSource? _dataSource;

    public DbContextOptions<ApiDbContext> Options { get; private set; } = null!;
    public bool IsAvailable { get; private set; }
    public string? SkipReason { get; private set; }
    public string ConnectionSource { get; private set; } = "";

    public async ValueTask InitializeAsync()
    {
        var connectionString = Environment.GetEnvironmentVariable("ICSCORE_TEST_POSTGRES");

        try
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
            {
                connectionString = await PrepareConfiguredDatabaseAsync(connectionString);
                ConnectionSource = "ICSCORE_TEST_POSTGRES";
            }
            else
            {
                connectionString = await PrepareLocalDatabaseAsync();
                ConnectionSource = "local PostgreSQL";
            }

            var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
            dataSourceBuilder.UseNetTopologySuite();
            _dataSource = dataSourceBuilder.Build();

            Options = new DbContextOptionsBuilder<ApiDbContext>()
                .UseNpgsql(_dataSource, npgsql => npgsql.UseNetTopologySuite())
                .Options;

            await using var db = CreateDbContext();
            await ApplyMigrationsAsync(db);
            await VerifySchemaAsync(db);
            IsAvailable = true;
        }
        catch (Exception ex)
        {
            SkipReason = $"PostgreSQL/PostGIS integration test database is unavailable: {ex.GetType().Name}: {ex.Message}";
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_dataSource is not null)
            await _dataSource.DisposeAsync();
    }

    public ApiDbContext CreateDbContext() => new(Options);

    private static async Task ApplyMigrationsAsync(ApiDbContext db)
    {
        const string firstAddressMigration = "20260623091620_init address";
        var migrator = db.GetService<IMigrator>();
        var availableMigrations = db.Database.GetMigrations().ToHashSet(StringComparer.Ordinal);

        if (availableMigrations.Contains(firstAddressMigration))
        {
            await migrator.MigrateAsync(firstAddressMigration);

            var duplicateMarked = await db.Database.SqlQueryRaw<bool>(
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM "__EFMigrationsHistory"
                    WHERE "MigrationId" = '20260623093016_CreateUserAddressesTable'
                ) AS "Value"
                """)
                .SingleAsync();

            if (!duplicateMarked)
            {
                await db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
                    VALUES ('20260623093016_CreateUserAddressesTable', '8.0.4');
                    """);
            }
        }

        await migrator.MigrateAsync();
    }

    private static async Task<string> PrepareConfiguredDatabaseAsync(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        EnsureSafeTestDatabase(builder.Database);
        await EnsureDatabaseReadyAsync(builder);
        return builder.ConnectionString;
    }

    private static async Task<string> PrepareLocalDatabaseAsync()
    {
        var failures = new List<string>();
        foreach (var port in new[] { 5433, 5432 })
        {
            var builder = new NpgsqlConnectionStringBuilder
            {
                Host = "127.0.0.1",
                Port = port,
                Username = Environment.UserName,
                Database = TestDatabaseName,
                IncludeErrorDetail = true
            };

            try
            {
                await EnsureDatabaseReadyAsync(builder);
                return builder.ConnectionString;
            }
            catch (Exception ex)
            {
                failures.Add($"127.0.0.1:{port} user={Environment.UserName}: {ex.Message}");
            }
        }

        throw new InvalidOperationException(
            "No local PostgreSQL instance could prepare the test database. Attempts: " +
            string.Join(" | ", failures) +
            ". Set ICSCORE_TEST_POSTGRES to a PostgreSQL/PostGIS test database named ICSCOREServiceAreaTests.");
    }

    private static async Task EnsureDatabaseReadyAsync(NpgsqlConnectionStringBuilder builder)
    {
        EnsureSafeTestDatabase(builder.Database);
        var adminBuilder = new NpgsqlConnectionStringBuilder(builder.ConnectionString)
        {
            Database = "postgres"
        };

        await using (var admin = new NpgsqlConnection(adminBuilder.ConnectionString))
        {
            await admin.OpenAsync();

            await using (var exists = new NpgsqlCommand("SELECT 1 FROM pg_database WHERE datname = @name", admin))
            {
                exists.Parameters.AddWithValue("name", builder.Database!);
                if (await exists.ExecuteScalarAsync() is not null)
                {
                    var quoted = new NpgsqlCommandBuilder().QuoteIdentifier(builder.Database!);
                    await using (var terminate = new NpgsqlCommand(
                        """
                        SELECT pg_terminate_backend(pid)
                        FROM pg_stat_activity
                        WHERE datname = @name AND pid <> pg_backend_pid();
                        """,
                        admin))
                    {
                        terminate.Parameters.AddWithValue("name", builder.Database!);
                        await terminate.ExecuteNonQueryAsync();
                    }

                    await using var drop = new NpgsqlCommand($$"""DROP DATABASE {{quoted}}""", admin);
                    await drop.ExecuteNonQueryAsync();
                }
            }

            var database = new NpgsqlCommandBuilder().QuoteIdentifier(builder.Database!);
            await using var create = new NpgsqlCommand($$"""CREATE DATABASE {{database}}""", admin);
            await create.ExecuteNonQueryAsync();
        }

        await using var db = new NpgsqlConnection(builder.ConnectionString);
        await db.OpenAsync();
        await using (var extension = new NpgsqlCommand("CREATE EXTENSION IF NOT EXISTS postgis;", db))
            await extension.ExecuteNonQueryAsync();
    }

    private static async Task VerifySchemaAsync(ApiDbContext db)
    {
        var databaseName = db.Database.GetDbConnection().Database;
        EnsureSafeTestDatabase(databaseName);

        var postgisInstalled = await db.Database.SqlQueryRaw<bool>(
            "SELECT EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'postgis') AS \"Value\"")
            .SingleAsync();

        if (!postgisInstalled)
            throw new InvalidOperationException("PostGIS extension is not installed in the test database.");
    }

    private static void EnsureSafeTestDatabase(string? databaseName)
    {
        if (!string.Equals(databaseName, TestDatabaseName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Refusing to run integration tests against database '{databaseName}'. Expected '{TestDatabaseName}'.");
        }
    }

    public InventoryReservationService CreateService(ApiDbContext db) =>
        new(
            db,
            Microsoft.Extensions.Options.Options.Create(new InventoryReservationOptions
            {
                Enabled = true,
                DefaultExpirationMinutes = 15,
                ExpirationBatchSize = 100
            }),
            NullLogger<InventoryReservationService>.Instance);
}

[Collection(nameof(PostgresCollection))]
public sealed class InventoryReservationServiceTests
{
    private readonly PostgresFixture _fixture;

    public InventoryReservationServiceTests(PostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CreateAsync_HoldsStockAndIsIdempotent()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        var productId = await SeedProductWithStockAsync(db, 5m);
        var service = _fixture.CreateService(db);

        var runId = Guid.NewGuid().ToString("N");
        var userId = $"hold-user-{runId}";
        await EnsureUserAsync(db, userId);

        var request = new CreateInventoryReservationRequestDto
        {
            IdempotencyKey = $"hold-idempotent-{runId}",
            Items =
            [
                new CreateInventoryReservationItemDto
            {
                ProductId = productId,
                Quantity = 2m
            }
            ]
        };

        var first = await service.CreateAsync(request, userId, userId);
        var second = await service.CreateAsync(request, userId, userId);

        var lot = await db.InventoryLots.SingleAsync(
            x => x.ProductId == productId);

        Assert.Equal(
            first.InventoryReservationId,
            second.InventoryReservationId);

        Assert.Equal(
            InventoryReservationStatus.Active,
            first.Status);

        Assert.Equal(2m, lot.ReservedQuantity);
        Assert.Equal(3m, lot.QtyOnHand - lot.ReservedQuantity);
    }
    [Fact]
    public async Task CaptureForPaidOrderAsync_DecrementsOnHandOnce()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        var productId = await SeedProductWithStockAsync(db, 5m);

        var runId = Guid.NewGuid().ToString("N");
        var transactionId = $"txn-capture-{runId}";

        var order = await SeedOrderForPaymentAsync(
            db,
            productId,
            2m);

        var service = _fixture.CreateService(db);

        await service.CreateAsync(
            new CreateInventoryReservationRequestDto
            {
                OrderId = order.CustomerOrderId,
                IdempotencyKey = $"order:{order.CustomerOrderId}:hold:{runId}",
                Items =
                [
                    new CreateInventoryReservationItemDto
                {
                    ProductId = productId,
                    Quantity = 2m
                }
                ]
            },
            order.UserId,
            order.UserId);

        order.PaymentStatus = "Paid";
        order.PaymentTransactionId = transactionId;
        order.PaidAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var captured = await service.CaptureForPaidOrderAsync(
            order.CustomerOrderId,
            transactionId);

        var capturedAgain = await service.CaptureForPaidOrderAsync(
            order.CustomerOrderId,
            transactionId);

        var lot = await db.InventoryLots.SingleAsync(
            x => x.ProductId == productId);

        Assert.Equal(
            captured.InventoryReservationId,
            capturedAgain.InventoryReservationId);

        Assert.Equal(
            InventoryReservationStatus.Captured,
            captured.Status);

        Assert.Equal(3m, lot.QtyOnHand);
        Assert.Equal(0m, lot.ReservedQuantity);
    }
    [Fact]
    public async Task ReleaseAsync_RestoresAvailableStockOnce()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        await using var db = _fixture.CreateDbContext();
        var productId = await SeedProductWithStockAsync(db, 5m);
        var service = _fixture.CreateService(db);

        var runId = Guid.NewGuid().ToString("N");
        var userId = $"release-user-{runId}";
        await EnsureUserAsync(db, userId);

        var reservation = await service.CreateAsync(
            new CreateInventoryReservationRequestDto
            {
                IdempotencyKey = $"release-once-{runId}",
                Items =
                [
                    new CreateInventoryReservationItemDto
                {
                    ProductId = productId,
                    Quantity = 2m
                }
                ]
            },
            userId,
            userId);

        var released = await service.ReleaseAsync(
            reservation.InventoryReservationId,
            "TestRelease",
            userId,
            true);

        var releasedAgain = await service.ReleaseAsync(
            reservation.InventoryReservationId,
            "TestRelease",
            userId,
            true);

        var lot = await db.InventoryLots.SingleAsync(
            x => x.ProductId == productId);

        Assert.Equal(
            released.InventoryReservationId,
            releasedAgain.InventoryReservationId);

        Assert.Equal(
            InventoryReservationStatus.Released,
            released.Status);

        Assert.Equal(5m, lot.QtyOnHand);
        Assert.Equal(0m, lot.ReservedQuantity);
    }

    [Fact]
    public async Task ConcurrentCreateAsync_AllowsOnlyOneReservationWhenStockIsOne()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        for (var round = 0; round < 100; round++)
        {
            var productId = await SeedProductWithStockInNewContextAsync(1m);
            var runId = Guid.NewGuid().ToString("N");
            var firstUserId = $"concurrent-user-1-{runId}";
            var secondUserId = $"concurrent-user-2-{runId}";
            await using (var userDb = _fixture.CreateDbContext())
            {
                await EnsureUserAsync(userDb, firstUserId);
                await EnsureUserAsync(userDb, secondUserId);
            }

            async Task<bool> TryHoldAsync(string userId, string key)
            {
                await using var db = _fixture.CreateDbContext();
                var service = _fixture.CreateService(db);

                try
                {
                    await service.CreateAsync(
                        new CreateInventoryReservationRequestDto
                        {
                            IdempotencyKey = key,
                            Items =
                            [
                                new CreateInventoryReservationItemDto
                                {
                                    ProductId = productId,
                                    Quantity = 1m
                                }
                            ]
                        },
                        userId,
                        userId);

                    return true;
                }
                catch (BusinessException)
                {
                    return false;
                }
            }

            var results = await Task.WhenAll(
                TryHoldAsync(
                    firstUserId,
                    $"concurrent-key-1-{runId}"),
                TryHoldAsync(
                    secondUserId,
                    $"concurrent-key-2-{runId}"));

            await using var verifyDb = _fixture.CreateDbContext();

            var lot = await verifyDb.InventoryLots.SingleAsync(
                x => x.ProductId == productId);

            var activeReservations = await verifyDb.InventoryReservations
                .CountAsync(x =>
                    x.Status == InventoryReservationStatus.Active &&
                    x.Items.Any(i => i.ProductId == productId));

            Assert.Equal(1, results.Count(x => x));
            Assert.Equal(1, activeReservations);
            Assert.Equal(1m, lot.ReservedQuantity);
            Assert.Equal(0m, lot.QtyOnHand - lot.ReservedQuantity);
        }
    }

    [Fact]
    public async Task InventoryLot_CheckConstraintsRejectInvalidDirectSql()
    {
        Assert.True(_fixture.IsAvailable, _fixture.SkipReason ?? "PostgreSQL/PostGIS integration test database is unavailable.");

        var productId = await SeedProductWithStockInNewContextAsync(1m);

        await using var db = _fixture.CreateDbContext();
        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE "InventoryLots"
                 SET "ReservedQuantity" = 2
                 WHERE "ProductId" = {productId}
                 """));

        await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE "InventoryLots"
                 SET "QtyOnHand" = -1
                 WHERE "ProductId" = {productId}
                 """));
    }
    private async Task<int> SeedProductWithStockInNewContextAsync(decimal quantity)
    {
        await using var db = _fixture.CreateDbContext();
        return await SeedProductWithStockAsync(db, quantity);
    }

    private static async Task<int> SeedProductWithStockAsync(ApiDbContext db, decimal quantity)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = new Category { Name = $"cat-{suffix}", Name_fa = $"cat-fa-{suffix}" };
        var unit = new Unit { Name = $"unit-{suffix}", Name_fa = $"unit-fa-{suffix}", Symbol = "pc" };
        var store = new Store { Name = $"store-{suffix}", Name_fa = $"store-fa-{suffix}" };
        db.Categories.Add(category);
        db.Units.Add(unit);
        db.Stores.Add(store);
        await db.SaveChangesAsync();

        var product = new Product
        {
            SKU = $"SKU-{suffix}",
            NameFa = $"Product {suffix}",
            CategoryId = category.CategoryId,
            UnitId = unit.UnitId,
            IsActive = true
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        db.InventoryLots.Add(new InventoryLot
        {
            ProductId = product.ProductId,
            StoreId = store.StoreId,
            QtyOnHand = quantity,
            ReservedQuantity = 0m,
            ReceivedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return product.ProductId;
    }

    private static async Task<CustomerOrder> SeedOrderForPaymentAsync(
        ApiDbContext db,
        int productId,
        decimal quantity)
    {
        var userId = $"order-user-{Guid.NewGuid():N}";
        await EnsureUserAsync(db, userId);
        var order = new CustomerOrder
        {
            UserId = userId,
            ReceiverName = "Test",
            ReceiverLastName = "User",
            ReceiverCellNumber = "09120000000",
            ReceiverAddress = "Test address",
            ReceiverZipCode = "1234567890",
            GeoNameId = "1",
            PaymentStatus = "Pending",
            TotalAmount = 1000m,
            TotalValue = 1000m,
            Items =
            [
                new CustomerOrderItem
                {
                    ProductId = productId,
                    ProductCode = "snapshot",
                    ProductName = "snapshot",
                    ProductNameSnapshot = "snapshot",
                    ProductSkuSnapshot = "snapshot",
                    Count = quantity,
                    UnitPrice = 500m,
                    OrderItemValue = 500m,
                    TotalPrice = 1000m
                }
            ]
        };

        db.CustomerOrders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    private static async Task EnsureUserAsync(ApiDbContext db, string userId)
    {
        if (await db.Users.AnyAsync(x => x.Id == userId))
            return;

        db.Users.Add(new ApplicationUser
        {
            Id = userId,
            UserName = $"{userId}@example.com",
            NormalizedUserName = $"{userId}@example.com".ToUpperInvariant(),
            Email = $"{userId}@example.com",
            NormalizedEmail = $"{userId}@example.com".ToUpperInvariant()
        });
        await db.SaveChangesAsync();
    }
}
