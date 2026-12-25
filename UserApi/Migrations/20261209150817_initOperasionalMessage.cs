using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace UserApi.Migrations
{
    /// <inheritdoc />
    public partial class initOperasionalMessage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:postgis", ",,");

            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    FirstName = table.Column<string>(type: "text", nullable: true),
                    LastName = table.Column<string>(type: "text", nullable: true),
                    ReferralCode = table.Column<string>(type: "text", nullable: true),
                    UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    SecurityStamp = table.Column<string>(type: "text", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                    PhoneNumber = table.Column<string>(type: "text", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Banks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SwiftCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Banks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BasketCategories",
                columns: table => new
                {
                    BasketCategoryId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BasketCategories", x => x.BasketCategoryId);
                });

            migrationBuilder.CreateTable(
                name: "Brands",
                columns: table => new
                {
                    BrandId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Name_fa = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Country = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    IsPremium = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Brands", x => x.BrandId);
                });

            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    CategoryId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ParentCategoryId = table.Column<int>(type: "integer", nullable: true),
                    Name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Name_fa = table.Column<string>(type: "text", nullable: false),
                    IconName = table.Column<string>(type: "text", nullable: true),
                    Description = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.CategoryId);
                    table.ForeignKey(
                        name: "FK_Categories_Categories_ParentCategoryId",
                        column: x => x.ParentCategoryId,
                        principalTable: "Categories",
                        principalColumn: "CategoryId");
                });

            migrationBuilder.CreateTable(
                name: "DeliveryAuditLogs",
                columns: table => new
                {
                    DeliveryAuditLogId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    EntityType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<int>(type: "integer", nullable: true),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    UserEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    OldValuesJson = table.Column<string>(type: "text", nullable: true),
                    NewValuesJson = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryAuditLogs", x => x.DeliveryAuditLogId);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryBlackoutDates",
                columns: table => new
                {
                    DeliveryBlackoutDateId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    IsRecurringYearly = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryBlackoutDates", x => x.DeliveryBlackoutDateId);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryPlanningPolicies",
                columns: table => new
                {
                    DeliveryPlanningPolicyId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MinLeadTimeDays = table.Column<int>(type: "integer", nullable: false),
                    MaxPlanningHorizonDays = table.Column<int>(type: "integer", nullable: false),
                    DefaultPreviewSlotCount = table.Column<int>(type: "integer", nullable: false),
                    DefaultIntervalDays = table.Column<int>(type: "integer", nullable: false),
                    DefaultDeliveryTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    ReservationHoldMinutes = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryPlanningPolicies", x => x.DeliveryPlanningPolicyId);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryTimeWindows",
                columns: table => new
                {
                    DeliveryTimeWindowId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    LabelFa = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LabelEn = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DefaultMaxCapacity = table.Column<int>(type: "integer", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryTimeWindows", x => x.DeliveryTimeWindowId);
                });

            migrationBuilder.CreateTable(
                name: "Drivers",
                columns: table => new
                {
                    DriverId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FullName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    LicenseNumber = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Drivers", x => x.DriverId);
                });

            migrationBuilder.CreateTable(
                name: "Fees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FeeAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SourceCardLastFour = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    DestinationCardLastFour = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    TransactionId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fees", x => x.Id);
                    table.CheckConstraint("CK_Fees_DestinationCardLastFour_Digits", "\"DestinationCardLastFour\" IS NULL OR \"DestinationCardLastFour\" ~ '^[0-9]{4}$'");
                    table.CheckConstraint("CK_Fees_SourceCardLastFour_Digits", "\"SourceCardLastFour\" IS NULL OR \"SourceCardLastFour\" ~ '^[0-9]{4}$'");
                });

            migrationBuilder.CreateTable(
                name: "GatewayConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false),
                    PublishedVersion = table.Column<long>(type: "bigint", nullable: false),
                    PublishAfterUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GatewayConfigurations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Consumer = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    ProcessedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessages", x => x.Id);
                    table.CheckConstraint("CK_InboxMessages_EventIdentity", "length(btrim(\"EventType\")) > 0 AND length(btrim(\"Consumer\")) > 0");
                });

            migrationBuilder.CreateTable(
                name: "InstalledModules",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ModuleKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ArtifactSha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    InstalledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastHealthReportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ActiveVersion = table.Column<string>(type: "text", nullable: true),
                    HighestTrustedVersion = table.Column<string>(type: "text", nullable: true),
                    HighestTrustedRevision = table.Column<long>(type: "bigint", nullable: false),
                    EffectiveCapabilitiesJson = table.Column<string>(type: "text", nullable: true),
                    ActiveInstallationAuthorizationId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstalledModules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InventoryReservationAuditLogs",
                columns: table => new
                {
                    InventoryReservationAuditLogId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InventoryReservationId = table.Column<long>(type: "bigint", nullable: true),
                    Action = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PreviousStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    NewStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    OrderId = table.Column<int>(type: "integer", nullable: true),
                    BasketId = table.Column<int>(type: "integer", nullable: true),
                    Reason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Details = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryReservationAuditLogs", x => x.InventoryReservationAuditLogId);
                });

            migrationBuilder.CreateTable(
                name: "JobRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    NotifyTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TransactionTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobRequests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "KivoUnits",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    KeyHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Lifecycle = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ConfigurationVersion = table.Column<int>(type: "integer", nullable: false),
                    AppliedConfigurationVersion = table.Column<int>(type: "integer", nullable: false),
                    DriverId = table.Column<int>(type: "integer", nullable: true),
                    VehicleId = table.Column<int>(type: "integer", nullable: true),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: true),
                    ShiftStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ShiftEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PairedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    LastContactAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastFixAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastFixRevision = table.Column<int>(type: "integer", nullable: false),
                    Latitude = table.Column<double>(type: "double precision", nullable: true),
                    Longitude = table.Column<double>(type: "double precision", nullable: true),
                    SpeedKph = table.Column<double>(type: "double precision", nullable: true),
                    StoppedSince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Inside = table.Column<bool>(type: "boolean", nullable: true),
                    AppliedRevision = table.Column<int>(type: "integer", nullable: false),
                    PendingEvents = table.Column<int>(type: "integer", nullable: false),
                    FenceVersion = table.Column<int>(type: "integer", nullable: false),
                    FenceFingerprint = table.Column<string>(type: "text", nullable: false),
                    AppliedFenceVersion = table.Column<int>(type: "integer", nullable: false),
                    FenceReportJson = table.Column<string>(type: "text", nullable: true),
                    FenceEligibleAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KivoUnits", x => x.Id);
                    table.CheckConstraint("CK_KivoUnits_Configuration", "\"Lifecycle\" = 'Registered' OR (\"DriverId\" IS NOT NULL AND \"VehicleId\" IS NOT NULL AND \"ServiceAreaId\" IS NOT NULL AND \"ShiftStart\" IS NOT NULL AND \"ShiftEnd\" IS NOT NULL AND \"ShiftEnd\" > \"ShiftStart\" AND \"ConfigurationVersion\" > 0)");
                    table.CheckConstraint("CK_KivoUnits_Lifecycle", "\"Lifecycle\" IN ('Registered','Configured','Paired','Active','Inactive')");
                    table.CheckConstraint("CK_KivoUnits_Pairing", "\"Lifecycle\" NOT IN ('Paired','Active') OR (\"PairedAt\" IS NOT NULL AND \"AppliedConfigurationVersion\" = \"ConfigurationVersion\")");
                });

            migrationBuilder.CreateTable(
                name: "ModuleInstallationRequests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RequestId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ModuleId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ArtifactDigest = table.Column<string>(type: "character varying(71)", maxLength: 71, nullable: false),
                    ManifestDigest = table.Column<string>(type: "character varying(71)", maxLength: 71, nullable: true),
                    SigningKeyId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    FailureCode = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    FailureDetail = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    FailureCount = table.Column<int>(type: "integer", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModuleInstallationRequests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Otps",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PhoneNumber = table.Column<string>(type: "text", nullable: false),
                    Code = table.Column<string>(type: "text", nullable: false),
                    Salt = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ExpiryTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    IsUsed = table.Column<bool>(type: "boolean", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Otps", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "OutboxAdminAuditLogs",
                columns: table => new
                {
                    OutboxAdminAuditLogId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OutboxMessageId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ActorUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MetadataJson = table.Column<string>(type: "jsonb", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxAdminAuditLogs", x => x.OutboxAdminAuditLogId);
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Producer = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    AggregateType = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    AggregateId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    AggregateVersion = table.Column<int>(type: "integer", nullable: true),
                    Destination = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    PayloadJson = table.Column<string>(type: "jsonb", nullable: false),
                    HeadersJson = table.Column<string>(type: "jsonb", nullable: true),
                    ContentType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AvailableAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NextAttemptAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastAttemptAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeadLetteredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    MaxAttempts = table.Column<int>(type: "integer", nullable: false),
                    LastErrorCode = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    LastErrorMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CausationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: true),
                    TraceId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    LockedBy = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    LockedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LockExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                    table.CheckConstraint("CK_OutboxMessages_Attempts", "\"AttemptCount\" >= 0 AND \"MaxAttempts\" > 0 AND \"AttemptCount\" <= \"MaxAttempts\"");
                    table.CheckConstraint("CK_OutboxMessages_EventIdentity", "length(btrim(\"EventType\")) > 0 AND \"SchemaVersion\" > 0");
                    table.CheckConstraint("CK_OutboxMessages_State_Coherence", "(\"Status\" <> 1 OR (\"LockedBy\" IS NOT NULL AND \"LockExpiresAtUtc\" IS NOT NULL))\nAND (\"Status\" <> 2 OR \"PublishedAtUtc\" IS NOT NULL)\nAND (\"Status\" <> 4 OR \"DeadLetteredAtUtc\" IS NOT NULL)");
                    table.CheckConstraint("CK_OutboxMessages_Status_Range", "\"Status\" BETWEEN 0 AND 5");
                });

            migrationBuilder.CreateTable(
                name: "PriceLists",
                columns: table => new
                {
                    PriceListId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "IRR"),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    Priority = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    Version = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    ValidFromUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ValidToUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceLists", x => x.PriceListId);
                    table.CheckConstraint("CK_PriceLists_Currency_Format", "\"Currency\" ~ '^[A-Z]{3,10}$'");
                });

            migrationBuilder.CreateTable(
                name: "PricingDiscrepancyAudits",
                columns: table => new
                {
                    PricingDiscrepancyAuditId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ShoppingBasketId = table.Column<int>(type: "integer", nullable: true),
                    PricingQuoteId = table.Column<long>(type: "bigint", nullable: true),
                    CustomerOrderId = table.Column<int>(type: "integer", nullable: true),
                    PreviewAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    FinalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DifferenceAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DifferencePercentage = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    PreviewCreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FinalizedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PreviewRuleVersion = table.Column<int>(type: "integer", nullable: false),
                    FinalRuleVersion = table.Column<int>(type: "integer", nullable: false),
                    ReasonCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    DetailsJson = table.Column<string>(type: "text", nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PricingDiscrepancyAudits", x => x.PricingDiscrepancyAuditId);
                });

            migrationBuilder.CreateTable(
                name: "PricingQuotes",
                columns: table => new
                {
                    PricingQuoteId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    QuoteNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ShoppingBasketId = table.Column<int>(type: "integer", nullable: true),
                    CustomerId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PricingRuleSetId = table.Column<int>(type: "integer", nullable: true),
                    RuleSetVersion = table.Column<int>(type: "integer", nullable: false),
                    ConfigurationHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ItemsGrossAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ItemDiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OrderDiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SubtotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DeliveryFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DeliveryDiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ServiceFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RoundingAdjustment = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GrandTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: true),
                    ServiceAreaName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ServiceAreaGeometryVersion = table.Column<int>(type: "integer", nullable: true),
                    ServiceAreaMinimumOrderAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    AppliedCouponCode = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ValidUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UsedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    InvalidatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CustomerOrderId = table.Column<int>(type: "integer", nullable: true),
                    IsApproximate = table.Column<bool>(type: "boolean", nullable: false),
                    ApproximationReasonsJson = table.Column<string>(type: "text", nullable: true),
                    StateVersion = table.Column<int>(type: "integer", nullable: false),
                    RequestFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ResultHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RoundingPolicyCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    RoundingPolicyVersion = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PricingQuotes", x => x.PricingQuoteId);
                });

            migrationBuilder.CreateTable(
                name: "PricingRuleSets",
                columns: table => new
                {
                    PricingRuleSetId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    EffectiveFromUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EffectiveToUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    RoundingPolicyCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    RoundingPolicyVersion = table.Column<int>(type: "integer", nullable: false),
                    TaxPolicyCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ServiceFeePolicyCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    DiscountPolicyCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ConfigurationHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PricingRuleSets", x => x.PricingRuleSetId);
                });

            migrationBuilder.CreateTable(
                name: "ServiceAreaAuditLogs",
                columns: table => new
                {
                    ServiceAreaAuditLogId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: true),
                    Action = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    UserEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    IpAddress = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    BeforeJson = table.Column<string>(type: "text", nullable: true),
                    AfterJson = table.Column<string>(type: "text", nullable: true),
                    PreviousGeometryVersion = table.Column<int>(type: "integer", nullable: true),
                    NewGeometryVersion = table.Column<int>(type: "integer", nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAreaAuditLogs", x => x.ServiceAreaAuditLogId);
                });

            migrationBuilder.CreateTable(
                name: "ServiceAreaGeometryHistories",
                columns: table => new
                {
                    ServiceAreaGeometryHistoryId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false),
                    GeometryVersion = table.Column<int>(type: "integer", nullable: false),
                    GeoJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    CreatedByUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    Reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAreaGeometryHistories", x => x.ServiceAreaGeometryHistoryId);
                });

            migrationBuilder.CreateTable(
                name: "ServiceAreaH3RebuildLogs",
                columns: table => new
                {
                    ServiceAreaH3RebuildLogId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false),
                    GeometryVersion = table.Column<int>(type: "integer", nullable: false),
                    Resolution = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ErrorMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CellCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAreaH3RebuildLogs", x => x.ServiceAreaH3RebuildLogId);
                });

            migrationBuilder.CreateTable(
                name: "ServiceAreas",
                columns: table => new
                {
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Geometry = table.Column<Geometry>(type: "geometry(Geometry,4326)", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    DeliveryFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    MinimumOrderAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "IRR"),
                    DisplayColor = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BorderColor = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    TimeZoneId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false, defaultValue: "Asia/Tehran"),
                    EffectiveFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EffectiveTo = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedByUserId = table.Column<string>(type: "text", nullable: true),
                    UpdatedByUserId = table.Column<string>(type: "text", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    GeometryVersion = table.Column<int>(type: "integer", nullable: false),
                    H3IndexedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    H3IndexedGeometryVersion = table.Column<int>(type: "integer", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAreas", x => x.ServiceAreaId);
                });

            migrationBuilder.CreateTable(
                name: "Stores",
                columns: table => new
                {
                    StoreId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Name_fa = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Area = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Address = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stores", x => x.StoreId);
                });

            migrationBuilder.CreateTable(
                name: "Suppliers",
                columns: table => new
                {
                    SupplierId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Name_fa = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    IsImporter = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Address = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.SupplierId);
                });

            migrationBuilder.CreateTable(
                name: "Units",
                columns: table => new
                {
                    UnitId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name_fa = table.Column<string>(type: "text", nullable: false),
                    Description = table.Column<string>(type: "text", nullable: true),
                    Symbol = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Units", x => x.UnitId);
                });

            migrationBuilder.CreateTable(
                name: "Vehicles",
                columns: table => new
                {
                    VehicleId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RegistrationPlate = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Model = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vehicles", x => x.VehicleId);
                });

            migrationBuilder.CreateTable(
                name: "VerifiedModuleInstallationAuthorizations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InstallationRequestId = table.Column<long>(type: "bigint", nullable: false),
                    RequestId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ModuleId = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Version = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ArtifactDigest = table.Column<string>(type: "character varying(71)", maxLength: 71, nullable: false),
                    ManifestDigest = table.Column<string>(type: "character varying(71)", maxLength: 71, nullable: false),
                    VerifiedSignerSetJson = table.Column<string>(type: "text", nullable: false),
                    ProvenanceIdentityJson = table.Column<string>(type: "text", nullable: false),
                    EffectiveCapabilitiesJson = table.Column<string>(type: "text", nullable: false),
                    RuntimeProfile = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    DatabaseScope = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    NetworkPolicy = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ModuleCredentialHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    RuntimeInstanceId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    VerifiedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Revoked = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VerifiedModuleInstallationAuthorizations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "operational_assignment_ready",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uuid", nullable: false),
                    MissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "OperationalAssignmentReady"),
                    EventVersion = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    AssignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssignmentVersion = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    DriverId = table.Column<int>(type: "integer", nullable: false),
                    VehicleId = table.Column<int>(type: "integer", nullable: false),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false),
                    ShiftStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ShiftEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_operational_assignment_ready", x => x.EventId);
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleId = table.Column<string>(type: "text", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    ProviderKey = table.Column<string>(type: "text", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                    UserId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    RoleId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AuthSessions",
                columns: table => new
                {
                    AuthSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    FamilyId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    RefreshTokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TokenVersion = table.Column<int>(type: "integer", nullable: false),
                    ReplacedBySessionId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserAgent = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IpAddress = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastUsedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RotatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RevocationReason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthSessions", x => x.AuthSessionId);
                    table.CheckConstraint("CK_AuthSessions_Expiry_After_Creation", "\"ExpiresAtUtc\" > \"CreatedAtUtc\"");
                    table.CheckConstraint("CK_AuthSessions_RefreshTokenHash_Format", "\"RefreshTokenHash\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_AuthSessions_TokenVersion_Positive", "\"TokenVersion\" > 0");
                    table.ForeignKey(
                        name: "FK_AuthSessions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AuthSessions_AuthSessions_ReplacedBySessionId",
                        column: x => x.ReplacedBySessionId,
                        principalTable: "AuthSessions",
                        principalColumn: "AuthSessionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Contacts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Phone = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: false),
                    Mail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    DestinationCardBin = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    DestinationCardLastFour = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    DestinationCardFingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    DestinationCardFingerprintVersion = table.Column<short>(type: "smallint", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Contacts", x => x.Id);
                    table.CheckConstraint("CK_Contacts_DestinationCardBin_Digits", "\"DestinationCardBin\" ~ '^[0-9]{6}$'");
                    table.CheckConstraint("CK_Contacts_DestinationCardFingerprint_Hex", "\"DestinationCardFingerprint\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_Contacts_DestinationCardLastFour_Digits", "\"DestinationCardLastFour\" ~ '^[0-9]{4}$'");
                    table.CheckConstraint("CK_Contacts_Phone_Format", "\"Phone\" ~ '^09[0-9]{9}$'");
                    table.ForeignKey(
                        name: "FK_Contacts_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CustomerOrders",
                columns: table => new
                {
                    CustomerOrderId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: true),
                    ShoppingBasketId = table.Column<int>(type: "integer", nullable: true),
                    ShoppingBasketTitle = table.Column<string>(type: "text", nullable: true),
                    ReceiverName = table.Column<string>(type: "text", nullable: false),
                    ReceiverLastName = table.Column<string>(type: "text", nullable: false),
                    ReceiverCellNumber = table.Column<string>(type: "text", nullable: false),
                    ReceiverAddress = table.Column<string>(type: "text", nullable: false),
                    ReceiverPlate = table.Column<string>(type: "text", nullable: true),
                    ReceiverFloor = table.Column<string>(type: "text", nullable: true),
                    ReceiverUnit = table.Column<string>(type: "text", nullable: true),
                    ReceiverZipCode = table.Column<string>(type: "text", nullable: false),
                    GeoNameId = table.Column<string>(type: "text", nullable: false),
                    Latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    WarehouseId = table.Column<string>(type: "text", nullable: true),
                    HasPod = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    StateVersion = table.Column<int>(type: "integer", nullable: false),
                    CurrentStateChangedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancelledAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CancellationReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ManualReviewReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FulfillmentRetryCount = table.Column<int>(type: "integer", nullable: false),
                    LastFulfillmentFailureCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    LastFulfillmentFailureReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TotalValue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    FulfillmentTrackingCode = table.Column<string>(type: "text", nullable: true),
                    FulfillmentState = table.Column<string>(type: "text", nullable: true),
                    FulfillmentStatePersian = table.Column<string>(type: "text", nullable: true),
                    Courier = table.Column<string>(type: "text", nullable: true),
                    CourierPersian = table.Column<string>(type: "text", nullable: true),
                    CourierTrackingCode = table.Column<string>(type: "text", nullable: true),
                    FulfillmentLastMessage = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SentToFulfillmentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastFulfillmentSyncAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PricingQuoteId = table.Column<long>(type: "bigint", nullable: true),
                    PricingRuleSetId = table.Column<int>(type: "integer", nullable: true),
                    PricingRuleVersion = table.Column<int>(type: "integer", nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "IRR"),
                    ItemsGrossAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ItemDiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    OrderDiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    SubtotalAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DeliveryDiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ServiceFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RoundingAdjustment = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GrandTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AppliedCouponCode = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    PricingCalculatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PricingValidUntilUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PricingConfigurationHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    PricingResultHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    PricingBreakdownJson = table.Column<string>(type: "text", nullable: true),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: true),
                    ServiceAreaName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ServiceAreaGeometryVersion = table.Column<int>(type: "integer", nullable: true),
                    DeliveryFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    ServiceAreaMinimumOrderAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    ServiceAreaEvaluatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ServiceAreaEvaluatedLatitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    ServiceAreaEvaluatedLongitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    PaymentTransactionId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    PaymentStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    PaidAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrders", x => x.CustomerOrderId);
                    table.ForeignKey(
                        name: "FK_CustomerOrders_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotificationRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotificationRequests_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserAddresses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Title = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ReceiverName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ReceiverLastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ReceiverCellNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ReceiverAddress = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ReceiverPlate = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ReceiverFloor = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ReceiverUnit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ReceiverZipCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    GeoNameId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    Longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserAddresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserAddresses_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Wallets",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Balance = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wallets", x => x.Id);
                    table.CheckConstraint("CK_Wallets_Balance_NonNegative", "\"Balance\" >= 0");
                    table.ForeignKey(
                        name: "FK_Wallets_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CardDetails",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Bin = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    LastFour = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    FingerprintVersion = table.Column<short>(type: "smallint", nullable: false),
                    ExpirationDate = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    BankId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CardDetails", x => x.Id);
                    table.CheckConstraint("CK_CardDetails_Bin_Digits", "\"Bin\" ~ '^[0-9]{6}$'");
                    table.CheckConstraint("CK_CardDetails_ExpirationDate_Format", "\"ExpirationDate\" ~ '^(0[1-9]|1[0-2])/[0-9]{2}$'");
                    table.CheckConstraint("CK_CardDetails_Fingerprint_Hex", "\"Fingerprint\" ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("CK_CardDetails_LastFour_Digits", "\"LastFour\" ~ '^[0-9]{4}$'");
                    table.ForeignKey(
                        name: "FK_CardDetails_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CardDetails_Banks_BankId",
                        column: x => x.BankId,
                        principalTable: "Banks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CardPrefixes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Prefix = table.Column<string>(type: "text", nullable: false),
                    BankName = table.Column<string>(type: "text", nullable: false),
                    BankId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CardPrefixes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CardPrefixes_Banks_BankId",
                        column: x => x.BankId,
                        principalTable: "Banks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ShoppingBaskets",
                columns: table => new
                {
                    ShoppingBasketId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    BasketCategoryId = table.Column<int>(type: "integer", nullable: false),
                    Tier = table.Column<int>(type: "integer", nullable: false),
                    MinPersons = table.Column<int>(type: "integer", nullable: false),
                    MaxPersons = table.Column<int>(type: "integer", nullable: false),
                    SuggestedPersons = table.Column<int>(type: "integer", nullable: true),
                    IsDefault = table.Column<bool>(type: "boolean", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    MinTotalPriceIRR = table.Column<long>(type: "bigint", nullable: true),
                    MaxTotalPriceIRR = table.Column<long>(type: "bigint", nullable: true),
                    PublishFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    PublishTo = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdateAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsQuickExpire = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShoppingBaskets", x => x.ShoppingBasketId);
                    table.ForeignKey(
                        name: "FK_ShoppingBaskets_BasketCategories_BasketCategoryId",
                        column: x => x.BasketCategoryId,
                        principalTable: "BasketCategories",
                        principalColumn: "BasketCategoryId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryDaySlots",
                columns: table => new
                {
                    DeliveryDaySlotId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DeliveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    DeliveryTimeWindowId = table.Column<int>(type: "integer", nullable: true),
                    MaxCapacity = table.Column<int>(type: "integer", nullable: false),
                    ReservedCount = table.Column<int>(type: "integer", nullable: false),
                    IsClosed = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryDaySlots", x => x.DeliveryDaySlotId);
                    table.CheckConstraint("CK_DeliveryDaySlots_MaxCapacity_Positive", "\"MaxCapacity\" > 0");
                    table.CheckConstraint("CK_DeliveryDaySlots_ReservedCount_Range", "\"ReservedCount\" >= 0 AND \"ReservedCount\" <= \"MaxCapacity\"");
                    table.ForeignKey(
                        name: "FK_DeliveryDaySlots_DeliveryTimeWindows_DeliveryTimeWindowId",
                        column: x => x.DeliveryTimeWindowId,
                        principalTable: "DeliveryTimeWindows",
                        principalColumn: "DeliveryTimeWindowId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "DeviceConfigurations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GatewayId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    SampleRateHz = table.Column<int>(type: "integer", nullable: false),
                    WindowSeconds = table.Column<double>(type: "double precision", nullable: false),
                    Metric = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    WarningThreshold = table.Column<double>(type: "double precision", nullable: false),
                    CriticalThreshold = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceConfigurations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeviceConfigurations_GatewayConfigurations_GatewayId",
                        column: x => x.GatewayId,
                        principalTable: "GatewayConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ModuleMigrations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InstalledModuleId = table.Column<long>(type: "bigint", nullable: false),
                    MigrationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AppliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModuleMigrations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModuleMigrations_InstalledModules_InstalledModuleId",
                        column: x => x.InstalledModuleId,
                        principalTable: "InstalledModules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KivoAlerts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    OutsideSince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReturnedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AcknowledgedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Lat = table.Column<double>(type: "double precision", nullable: false),
                    Lng = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KivoAlerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KivoAlerts_KivoUnits_UnitId",
                        column: x => x.UnitId,
                        principalTable: "KivoUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KivoEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    Boot = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Lat = table.Column<double>(type: "double precision", nullable: true),
                    Lng = table.Column<double>(type: "double precision", nullable: true),
                    SpeedKph = table.Column<double>(type: "double precision", nullable: true),
                    StoppedSeconds = table.Column<int>(type: "integer", nullable: true),
                    Inside = table.Column<bool>(type: "boolean", nullable: true),
                    CompletedOrderId = table.Column<int>(type: "integer", nullable: true),
                    FenceTransitionJson = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KivoEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KivoEvents_KivoUnits_UnitId",
                        column: x => x.UnitId,
                        principalTable: "KivoUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KivoLifecycleEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Lifecycle = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ConfigurationVersion = table.Column<int>(type: "integer", nullable: false),
                    DriverId = table.Column<int>(type: "integer", nullable: true),
                    VehicleId = table.Column<int>(type: "integer", nullable: true),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: true),
                    ShiftStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ShiftEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KivoLifecycleEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KivoLifecycleEvents_KivoUnits_UnitId",
                        column: x => x.UnitId,
                        principalTable: "KivoUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KivoPlans",
                columns: table => new
                {
                    UnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    DriverId = table.Column<int>(type: "integer", nullable: false),
                    VehicleId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StartLat = table.Column<double>(type: "double precision", nullable: false),
                    StartLng = table.Column<double>(type: "double precision", nullable: false),
                    CostMode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    EstimatedCost = table.Column<double>(type: "double precision", nullable: false),
                    AreasJson = table.Column<string>(type: "jsonb", nullable: false),
                    LastObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    OutsideSince = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KivoPlans", x => new { x.UnitId, x.Revision });
                    table.ForeignKey(
                        name: "FK_KivoPlans_KivoUnits_UnitId",
                        column: x => x.UnitId,
                        principalTable: "KivoUnits",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PricingQuoteAdjustments",
                columns: table => new
                {
                    PricingQuoteAdjustmentId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PricingQuoteId = table.Column<long>(type: "bigint", nullable: false),
                    Type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Scope = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    SourceId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Code = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Priority = table.Column<int>(type: "integer", nullable: false),
                    RuleVersion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    MetadataJson = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PricingQuoteAdjustments", x => x.PricingQuoteAdjustmentId);
                    table.ForeignKey(
                        name: "FK_PricingQuoteAdjustments_PricingQuotes_PricingQuoteId",
                        column: x => x.PricingQuoteId,
                        principalTable: "PricingQuotes",
                        principalColumn: "PricingQuoteId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PricingQuoteLines",
                columns: table => new
                {
                    PricingQuoteLineId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PricingQuoteId = table.Column<long>(type: "bigint", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    ProductNameSnapshot = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    ProductSkuSnapshot = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    Unit = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    BaseUnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveUnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PriceListId = table.Column<int>(type: "integer", nullable: true),
                    PriceListVersion = table.Column<int>(type: "integer", nullable: true),
                    UnitPriceSource = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    CalculationDetailsJson = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PricingQuoteLines", x => x.PricingQuoteLineId);
                    table.ForeignKey(
                        name: "FK_PricingQuoteLines_PricingQuotes_PricingQuoteId",
                        column: x => x.PricingQuoteId,
                        principalTable: "PricingQuotes",
                        principalColumn: "PricingQuoteId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DriverServiceAreas",
                columns: table => new
                {
                    DriverId = table.Column<int>(type: "integer", nullable: false),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DriverServiceAreas", x => new { x.DriverId, x.ServiceAreaId });
                    table.ForeignKey(
                        name: "FK_DriverServiceAreas_Drivers_DriverId",
                        column: x => x.DriverId,
                        principalTable: "Drivers",
                        principalColumn: "DriverId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DriverServiceAreas_ServiceAreas_ServiceAreaId",
                        column: x => x.ServiceAreaId,
                        principalTable: "ServiceAreas",
                        principalColumn: "ServiceAreaId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ServiceAreaExceptionDates",
                columns: table => new
                {
                    ServiceAreaExceptionDateId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    IsClosed = table.Column<bool>(type: "boolean", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    Reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAreaExceptionDates", x => x.ServiceAreaExceptionDateId);
                    table.ForeignKey(
                        name: "FK_ServiceAreaExceptionDates_ServiceAreas_ServiceAreaId",
                        column: x => x.ServiceAreaId,
                        principalTable: "ServiceAreas",
                        principalColumn: "ServiceAreaId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ServiceAreaH3Cells",
                columns: table => new
                {
                    ServiceAreaH3CellId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false),
                    H3Index = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Resolution = table.Column<int>(type: "integer", nullable: false),
                    GeometryVersion = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAreaH3Cells", x => x.ServiceAreaH3CellId);
                    table.ForeignKey(
                        name: "FK_ServiceAreaH3Cells_ServiceAreas_ServiceAreaId",
                        column: x => x.ServiceAreaId,
                        principalTable: "ServiceAreas",
                        principalColumn: "ServiceAreaId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ServiceAreaOperatingHours",
                columns: table => new
                {
                    ServiceAreaOperatingHourId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false),
                    DayOfWeek = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    IsClosed = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceAreaOperatingHours", x => x.ServiceAreaOperatingHourId);
                    table.ForeignKey(
                        name: "FK_ServiceAreaOperatingHours_ServiceAreas_ServiceAreaId",
                        column: x => x.ServiceAreaId,
                        principalTable: "ServiceAreas",
                        principalColumn: "ServiceAreaId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Products",
                columns: table => new
                {
                    ProductId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SKU = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    NameFa = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    Description = table.Column<string>(type: "text", nullable: true),
                    CategoryId = table.Column<int>(type: "integer", nullable: false),
                    BrandId = table.Column<int>(type: "integer", nullable: true),
                    UnitId = table.Column<int>(type: "integer", nullable: false),
                    NetWeightValue = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    NetWeightUnit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    IsPerishable = table.Column<bool>(type: "boolean", nullable: false),
                    MinStockAlert = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    ShelfLifeDays = table.Column<int>(type: "integer", nullable: true),
                    IsQuickExpire = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    FulfillmentProductCode = table.Column<string>(type: "text", nullable: true),
                    IsSyncedWithFulfillment = table.Column<bool>(type: "boolean", nullable: false),
                    FulfillmentSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.ProductId);
                    table.ForeignKey(
                        name: "FK_Products_Brands_BrandId",
                        column: x => x.BrandId,
                        principalTable: "Brands",
                        principalColumn: "BrandId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Products_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Products_Units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "Units",
                        principalColumn: "UnitId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DriverVehicles",
                columns: table => new
                {
                    DriverId = table.Column<int>(type: "integer", nullable: false),
                    VehicleId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DriverVehicles", x => new { x.DriverId, x.VehicleId });
                    table.ForeignKey(
                        name: "FK_DriverVehicles_Drivers_DriverId",
                        column: x => x.DriverId,
                        principalTable: "Drivers",
                        principalColumn: "DriverId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DriverVehicles_Vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalTable: "Vehicles",
                        principalColumn: "VehicleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InventoryReservations",
                columns: table => new
                {
                    InventoryReservationId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReservationNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    BasketId = table.Column<int>(type: "integer", nullable: true),
                    CheckoutId = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    OrderId = table.Column<int>(type: "integer", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReleasedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReleaseReason = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    PayloadHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryReservations", x => x.InventoryReservationId);
                    table.CheckConstraint("CK_InventoryReservations_Status", "\"Status\" BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_InventoryReservations_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryReservations_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "CustomerOrders",
                        principalColumn: "CustomerOrderId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderDeliverySchedules",
                columns: table => new
                {
                    OrderDeliveryScheduleId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CustomerOrderId = table.Column<int>(type: "integer", nullable: false),
                    Mode = table.Column<int>(type: "integer", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IntervalDays = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderDeliverySchedules", x => x.OrderDeliveryScheduleId);
                    table.ForeignKey(
                        name: "FK_OrderDeliverySchedules_CustomerOrders_CustomerOrderId",
                        column: x => x.CustomerOrderId,
                        principalTable: "CustomerOrders",
                        principalColumn: "CustomerOrderId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderStatusHistories",
                columns: table => new
                {
                    OrderStatusHistoryId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    FromStatus = table.Column<int>(type: "integer", nullable: false),
                    ToStatus = table.Column<int>(type: "integer", nullable: false),
                    Trigger = table.Column<int>(type: "integer", nullable: false),
                    ActorType = table.Column<int>(type: "integer", nullable: false),
                    ActorUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    StateVersion = table.Column<int>(type: "integer", nullable: false),
                    IsAdministrativeOverride = table.Column<bool>(type: "boolean", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    ExternalReference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    MetadataJson = table.Column<string>(type: "text", nullable: true),
                    PaymentStatusBefore = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    PaymentStatusAfter = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    FulfillmentStatusBefore = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    FulfillmentStatusAfter = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    RefundStatusBefore = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    RefundStatusAfter = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    IpAddress = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderStatusHistories", x => x.OrderStatusHistoryId);
                    table.ForeignKey(
                        name: "FK_OrderStatusHistories_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "CustomerOrders",
                        principalColumn: "CustomerOrderId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentIntents",
                columns: table => new
                {
                    PaymentIntentId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Method = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentIntents", x => x.PaymentIntentId);
                    table.CheckConstraint("CK_PaymentIntents_Amount_Positive", "\"Amount\" > 0");
                    table.CheckConstraint("CK_PaymentIntents_Currency_Format", "\"Currency\" ~ '^[A-Z]{3,10}$'");
                    table.CheckConstraint("CK_PaymentIntents_Status_Range", "\"Status\" BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_PaymentIntents_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentIntents_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "CustomerOrders",
                        principalColumn: "CustomerOrderId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "KivoStops",
                columns: table => new
                {
                    UnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false),
                    WindowStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    WindowEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false),
                    Lat = table.Column<double>(type: "double precision", nullable: false),
                    Lng = table.Column<double>(type: "double precision", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KivoStops", x => new { x.UnitId, x.Revision, x.OrderId });
                    table.ForeignKey(
                        name: "FK_KivoStops_KivoPlans_UnitId_Revision",
                        columns: x => new { x.UnitId, x.Revision },
                        principalTable: "KivoPlans",
                        principalColumns: new[] { "UnitId", "Revision" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CustomerOrderItems",
                columns: table => new
                {
                    CustomerOrderItemId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CustomerOrderId = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    ProductCode = table.Column<string>(type: "text", nullable: false),
                    ProductName = table.Column<string>(type: "text", nullable: false),
                    Count = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    OrderItemValue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CodValue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ProductNameSnapshot = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    ProductSkuSnapshot = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    BaseUnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveUnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NetAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PriceListId = table.Column<int>(type: "integer", nullable: true),
                    PriceListVersion = table.Column<int>(type: "integer", nullable: true),
                    Unit = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    PriceSource = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    PricingDetailsJson = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrderItems", x => x.CustomerOrderItemId);
                    table.ForeignKey(
                        name: "FK_CustomerOrderItems_CustomerOrders_CustomerOrderId",
                        column: x => x.CustomerOrderId,
                        principalTable: "CustomerOrders",
                        principalColumn: "CustomerOrderId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CustomerOrderItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryLots",
                columns: table => new
                {
                    LotId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    StoreId = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    SupplierId = table.Column<int>(type: "integer", nullable: true),
                    LotNumber = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    ExpireDate = table.Column<DateOnly>(type: "date", nullable: true),
                    QtyOnHand = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    ReservedQuantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false, defaultValue: 0m),
                    CostIRR = table.Column<long>(type: "bigint", nullable: true),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryLots", x => x.LotId);
                    table.CheckConstraint("CK_InventoryLots_QtyOnHand_NonNegative", "\"QtyOnHand\" >= 0");
                    table.CheckConstraint("CK_InventoryLots_ReservedQuantity_NonNegative", "\"ReservedQuantity\" >= 0");
                    table.CheckConstraint("CK_InventoryLots_ReservedQuantity_NotAboveOnHand", "\"ReservedQuantity\" <= \"QtyOnHand\"");
                    table.ForeignKey(
                        name: "FK_InventoryLots_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryLots_Stores_StoreId",
                        column: x => x.StoreId,
                        principalTable: "Stores",
                        principalColumn: "StoreId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryLots_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "Suppliers",
                        principalColumn: "SupplierId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "PriceChangeLog",
                columns: table => new
                {
                    LogId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    PriceListId = table.Column<int>(type: "integer", nullable: false),
                    OldPriceIRR = table.Column<long>(type: "bigint", nullable: true),
                    NewPriceIRR = table.Column<long>(type: "bigint", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    ChangedBy = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceChangeLog", x => x.LogId);
                    table.ForeignKey(
                        name: "FK_PriceChangeLog_PriceLists_PriceListId",
                        column: x => x.PriceListId,
                        principalTable: "PriceLists",
                        principalColumn: "PriceListId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PriceChangeLog_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductBarcodes",
                columns: table => new
                {
                    BarcodeId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Barcode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    BarcodeType = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    IsPrimary = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductBarcodes", x => x.BarcodeId);
                    table.ForeignKey(
                        name: "FK_ProductBarcodes_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProductPrices",
                columns: table => new
                {
                    ProductPriceId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PriceListId = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    PriceIRR = table.Column<long>(type: "bigint", nullable: false),
                    ValidFrom = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    ValidTo = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductPrices", x => x.ProductPriceId);
                    table.CheckConstraint("CK_ProductPrices_PriceIRR_Positive", "\"PriceIRR\" > 0");
                    table.CheckConstraint("CK_ProductPrices_ValidRange", "\"ValidTo\" IS NULL OR \"ValidFrom\" <= \"ValidTo\"");
                    table.ForeignKey(
                        name: "FK_ProductPrices_PriceLists_PriceListId",
                        column: x => x.PriceListId,
                        principalTable: "PriceLists",
                        principalColumn: "PriceListId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductPrices_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "shoppingBasketItems",
                columns: table => new
                {
                    ShoppingBasketItemId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ShoppingBasketId = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsRequired = table.Column<bool>(type: "boolean", nullable: false),
                    AutoInclude = table.Column<bool>(type: "boolean", nullable: false),
                    MinAllowUnitPriceIRR = table.Column<long>(type: "bigint", nullable: true),
                    MaxAllowUnitPriceIRR = table.Column<long>(type: "bigint", nullable: true),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    MinAllowedUnitPriceIRR = table.Column<long>(type: "bigint", nullable: true),
                    MaxAllowedUnitPriceIRR = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shoppingBasketItems", x => x.ShoppingBasketItemId);
                    table.ForeignKey(
                        name: "FK_shoppingBasketItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_shoppingBasketItems_ShoppingBaskets_ShoppingBasketId",
                        column: x => x.ShoppingBasketId,
                        principalTable: "ShoppingBaskets",
                        principalColumn: "ShoppingBasketId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FleetMissions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    DriverId = table.Column<int>(type: "integer", nullable: true),
                    VehicleId = table.Column<int>(type: "integer", nullable: true),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: true),
                    ShiftId = table.Column<Guid>(type: "uuid", nullable: true),
                    ShiftStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ShiftEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PlanId = table.Column<Guid>(type: "uuid", nullable: true),
                    EventVersion = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FleetMissions", x => x.Id);
                    table.CheckConstraint("CK_FleetMissions_Assignment", "(\"Status\" = 'Released' AND \"DriverId\" IS NULL AND \"VehicleId\" IS NULL AND \"ServiceAreaId\" IS NULL\n    AND \"ShiftStart\" IS NULL AND \"ShiftEnd\" IS NULL)\nOR (\"Status\" IN ('Configured','Active','Inactive') AND \"DriverId\" IS NOT NULL\n    AND \"VehicleId\" IS NOT NULL AND \"ServiceAreaId\" IS NOT NULL\n    AND \"ShiftStart\" IS NOT NULL AND \"ShiftEnd\" IS NOT NULL AND \"ShiftEnd\" > \"ShiftStart\")");
                    table.ForeignKey(
                        name: "FK_FleetMissions_DriverServiceAreas_DriverId_ServiceAreaId",
                        columns: x => new { x.DriverId, x.ServiceAreaId },
                        principalTable: "DriverServiceAreas",
                        principalColumns: new[] { "DriverId", "ServiceAreaId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FleetMissions_DriverVehicles_DriverId_VehicleId",
                        columns: x => new { x.DriverId, x.VehicleId },
                        principalTable: "DriverVehicles",
                        principalColumns: new[] { "DriverId", "VehicleId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FleetMissions_Drivers_DriverId",
                        column: x => x.DriverId,
                        principalTable: "Drivers",
                        principalColumn: "DriverId");
                    table.ForeignKey(
                        name: "FK_FleetMissions_ServiceAreas_ServiceAreaId",
                        column: x => x.ServiceAreaId,
                        principalTable: "ServiceAreas",
                        principalColumn: "ServiceAreaId");
                    table.ForeignKey(
                        name: "FK_FleetMissions_Vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalTable: "Vehicles",
                        principalColumn: "VehicleId");
                });

            migrationBuilder.CreateTable(
                name: "InventoryReservationItems",
                columns: table => new
                {
                    InventoryReservationItemId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InventoryReservationId = table.Column<long>(type: "bigint", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    ProductSkuSnapshot = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ProductNameSnapshot = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryReservationItems", x => x.InventoryReservationItemId);
                    table.CheckConstraint("CK_InventoryReservationItems_Quantity_Positive", "\"Quantity\" > 0");
                    table.CheckConstraint("CK_InventoryReservationItems_Status", "\"Status\" BETWEEN 0 AND 5");
                    table.ForeignKey(
                        name: "FK_InventoryReservationItems_InventoryReservations_InventoryRe~",
                        column: x => x.InventoryReservationId,
                        principalTable: "InventoryReservations",
                        principalColumn: "InventoryReservationId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InventoryReservationItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "ProductId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PaymentAttempts",
                columns: table => new
                {
                    PaymentAttemptId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentIntentId = table.Column<Guid>(type: "uuid", nullable: false),
                    AttemptNumber = table.Column<int>(type: "integer", nullable: false),
                    Provider = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ProviderAttemptReference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentAttempts", x => x.PaymentAttemptId);
                    table.CheckConstraint("CK_PaymentAttempts_Amount_Positive", "\"Amount\" > 0");
                    table.CheckConstraint("CK_PaymentAttempts_AttemptNumber_Positive", "\"AttemptNumber\" > 0");
                    table.CheckConstraint("CK_PaymentAttempts_Currency_Format", "\"Currency\" ~ '^[A-Z]{3,10}$'");
                    table.CheckConstraint("CK_PaymentAttempts_Status_Range", "\"Status\" BETWEEN 1 AND 4");
                    table.ForeignKey(
                        name: "FK_PaymentAttempts_PaymentIntents_PaymentIntentId",
                        column: x => x.PaymentIntentId,
                        principalTable: "PaymentIntents",
                        principalColumn: "PaymentIntentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FleetMissionEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Action = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    DriverId = table.Column<int>(type: "integer", nullable: true),
                    VehicleId = table.Column<int>(type: "integer", nullable: true),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: true),
                    ShiftStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ShiftEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FleetMissionEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FleetMissionEvents_FleetMissions_MissionId",
                        column: x => x.MissionId,
                        principalTable: "FleetMissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FleetMissionPlans",
                columns: table => new
                {
                    MissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    DriverId = table.Column<int>(type: "integer", nullable: false),
                    VehicleId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StartLat = table.Column<double>(type: "double precision", nullable: false),
                    StartLng = table.Column<double>(type: "double precision", nullable: false),
                    CostMode = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    EstimatedCost = table.Column<double>(type: "double precision", nullable: false),
                    AreasJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FleetMissionPlans", x => new { x.MissionId, x.Revision });
                    table.ForeignKey(
                        name: "FK_FleetMissionPlans_FleetMissions_MissionId",
                        column: x => x.MissionId,
                        principalTable: "FleetMissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaymentTransactions",
                columns: table => new
                {
                    PaymentTransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentIntentId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentAttemptId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    WalletId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    Method = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveRefundAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RefundedAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    ProviderReference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    VerifiedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentTransactions", x => x.PaymentTransactionId);
                    table.CheckConstraint("CK_PaymentTransactions_Amount_Positive", "\"Amount\" > 0");
                    table.CheckConstraint("CK_PaymentTransactions_Currency_Format", "\"Currency\" ~ '^[A-Z]{3,10}$'");
                    table.CheckConstraint("CK_PaymentTransactions_EffectiveRefundAmount_Range", "\"EffectiveRefundAmount\" >= \"RefundedAmount\" AND \"EffectiveRefundAmount\" <= \"Amount\"");
                    table.CheckConstraint("CK_PaymentTransactions_RefundStatus_Coherent", "(\"Status\" = 4 AND \"RefundedAmount\" > 0 AND \"RefundedAmount\" < \"Amount\") OR (\"Status\" = 5 AND \"RefundedAmount\" = \"Amount\") OR (\"Status\" NOT IN (4, 5) AND \"RefundedAmount\" = 0)");
                    table.CheckConstraint("CK_PaymentTransactions_RefundedAmount_Range", "\"RefundedAmount\" >= 0 AND \"RefundedAmount\" <= \"Amount\"");
                    table.CheckConstraint("CK_PaymentTransactions_Status_Range", "\"Status\" BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "CustomerOrders",
                        principalColumn: "CustomerOrderId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_PaymentAttempts_PaymentAttemptId",
                        column: x => x.PaymentAttemptId,
                        principalTable: "PaymentAttempts",
                        principalColumn: "PaymentAttemptId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_PaymentIntents_PaymentIntentId",
                        column: x => x.PaymentIntentId,
                        principalTable: "PaymentIntents",
                        principalColumn: "PaymentIntentId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_Wallets_WalletId",
                        column: x => x.WalletId,
                        principalTable: "Wallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FleetMissionStops",
                columns: table => new
                {
                    MissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    Sequence = table.Column<int>(type: "integer", nullable: false),
                    ServiceAreaId = table.Column<int>(type: "integer", nullable: false),
                    Lat = table.Column<double>(type: "double precision", nullable: false),
                    Lng = table.Column<double>(type: "double precision", nullable: false),
                    WindowStart = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    WindowEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsCurrent = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FleetMissionStops", x => new { x.MissionId, x.Revision, x.OrderId });
                    table.ForeignKey(
                        name: "FK_FleetMissionStops_FleetMissionPlans_MissionId_Revision",
                        columns: x => new { x.MissionId, x.Revision },
                        principalTable: "FleetMissionPlans",
                        principalColumns: new[] { "MissionId", "Revision" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrderRefunds",
                columns: table => new
                {
                    OrderRefundId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, defaultValue: "IRR"),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ActorUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CompletionIdempotencyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    PaymentTransactionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalReference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    FailureCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    FailureReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderRefunds", x => x.OrderRefundId);
                    table.CheckConstraint("CK_OrderRefunds_Amount_Positive", "\"Amount\" > 0");
                    table.CheckConstraint("CK_OrderRefunds_Currency_Format", "\"Currency\" ~ '^[A-Z]{3,10}$'");
                    table.CheckConstraint("CK_OrderRefunds_Status_Range", "\"Status\" BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_OrderRefunds_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "CustomerOrders",
                        principalColumn: "CustomerOrderId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderRefunds_PaymentTransactions_PaymentTransactionId",
                        column: x => x.PaymentTransactionId,
                        principalTable: "PaymentTransactions",
                        principalColumn: "PaymentTransactionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WalletLedgerEntries",
                columns: table => new
                {
                    WalletLedgerEntryId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WalletId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    PaymentTransactionId = table.Column<Guid>(type: "uuid", nullable: true),
                    OrderRefundId = table.Column<long>(type: "bigint", nullable: true),
                    Direction = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    BalanceAfter = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    EntryType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ReferenceType = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ReferenceId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WalletLedgerEntries", x => x.WalletLedgerEntryId);
                    table.CheckConstraint("CK_WalletLedgerEntries_Amount_Positive", "\"Amount\" > 0");
                    table.CheckConstraint("CK_WalletLedgerEntries_Balance_NonNegative", "\"BalanceAfter\" >= 0");
                    table.CheckConstraint("CK_WalletLedgerEntries_Currency_Format", "\"Currency\" ~ '^[A-Z]{3,10}$'");
                    table.CheckConstraint("CK_WalletLedgerEntries_Direction_Range", "\"Direction\" IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_WalletLedgerEntries_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WalletLedgerEntries_OrderRefunds_OrderRefundId",
                        column: x => x.OrderRefundId,
                        principalTable: "OrderRefunds",
                        principalColumn: "OrderRefundId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WalletLedgerEntries_PaymentTransactions_PaymentTransactionId",
                        column: x => x.PaymentTransactionId,
                        principalTable: "PaymentTransactions",
                        principalColumn: "PaymentTransactionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WalletLedgerEntries_Wallets_WalletId",
                        column: x => x.WalletId,
                        principalTable: "Wallets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliverySlotReservations",
                columns: table => new
                {
                    DeliverySlotReservationId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DeliveryDaySlotId = table.Column<int>(type: "integer", nullable: false),
                    CustomerOrderId = table.Column<int>(type: "integer", nullable: true),
                    OrderDeliveryScheduleItemId = table.Column<int>(type: "integer", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    HoldExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP"),
                    ConfirmedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReleasedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliverySlotReservations", x => x.DeliverySlotReservationId);
                    table.CheckConstraint("CK_DeliverySlotReservations_Status_Range", "\"Status\" BETWEEN 1 AND 4");
                    table.ForeignKey(
                        name: "FK_DeliverySlotReservations_CustomerOrders_CustomerOrderId",
                        column: x => x.CustomerOrderId,
                        principalTable: "CustomerOrders",
                        principalColumn: "CustomerOrderId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliverySlotReservations_DeliveryDaySlots_DeliveryDaySlotId",
                        column: x => x.DeliveryDaySlotId,
                        principalTable: "DeliveryDaySlots",
                        principalColumn: "DeliveryDaySlotId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderDeliveryScheduleItems",
                columns: table => new
                {
                    OrderDeliveryScheduleItemId = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderDeliveryScheduleId = table.Column<int>(type: "integer", nullable: false),
                    DeliveryDaySlotId = table.Column<int>(type: "integer", nullable: false),
                    DeliverySlotReservationId = table.Column<int>(type: "integer", nullable: true),
                    DeliveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    SequenceNumber = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderDeliveryScheduleItems", x => x.OrderDeliveryScheduleItemId);
                    table.ForeignKey(
                        name: "FK_OrderDeliveryScheduleItems_DeliveryDaySlots_DeliveryDaySlot~",
                        column: x => x.DeliveryDaySlotId,
                        principalTable: "DeliveryDaySlots",
                        principalColumn: "DeliveryDaySlotId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderDeliveryScheduleItems_DeliverySlotReservations_Deliver~",
                        column: x => x.DeliverySlotReservationId,
                        principalTable: "DeliverySlotReservations",
                        principalColumn: "DeliverySlotReservationId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_OrderDeliveryScheduleItems_OrderDeliverySchedules_OrderDeli~",
                        column: x => x.OrderDeliveryScheduleId,
                        principalTable: "OrderDeliverySchedules",
                        principalColumn: "OrderDeliveryScheduleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "Banks",
                columns: new[] { "Id", "Name", "SwiftCode" },
                values: new object[,]
                {
                    { 1, "بانک ملی ایران", "BKAB12" },
                    { 2, "بانک سپه", "BKB123" },
                    { 3, "بانک اقتصاد نوین", "BKEN34" },
                    { 4, "بانک سامان", "BKSAM56" },
                    { 5, "بانک ملت", "BKML78" },
                    { 6, "بانک صادرات ایران", "BKEX90" },
                    { 7, "بانک کشاورزی", "BKAG12" },
                    { 8, "بانک مسکن", "BKHS34" },
                    { 9, "بانک پاسارگاد", "BKPS56" },
                    { 10, "بانک پارسیان", "BKPR78" }
                });

            migrationBuilder.InsertData(
                table: "CardPrefixes",
                columns: new[] { "Id", "BankId", "BankName", "Prefix" },
                values: new object[,]
                {
                    { 1, 1, "بانک ملی ایران", "603799" },
                    { 2, 2, "بانک سپه", "589210" },
                    { 3, 3, "بانک اقتصاد نوین", "627412" },
                    { 4, 4, "بانک سامان", "621986" },
                    { 5, 5, "بانک ملت", "610433" },
                    { 6, 6, "بانک صادرات ایران", "603769" },
                    { 7, 7, "بانک کشاورزی", "639217" },
                    { 8, 8, "بانک مسکن", "628023" },
                    { 9, 9, "بانک پاسارگاد", "502229" },
                    { 10, 10, "بانک پارسیان", "622106" },
                    { 11, 9, "بانک پاسارگاد", "639347" },
                    { 12, 10, "بانک پارسیان", "627884" },
                    { 13, 6, "بانک ایران‌زمین", "505785" },
                    { 14, 8, "بانک قرض‌الحسنه مهر ایران", "606373" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuthSessions_FamilyId_TokenVersion",
                table: "AuthSessions",
                columns: new[] { "FamilyId", "TokenVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuthSessions_RefreshTokenHash",
                table: "AuthSessions",
                column: "RefreshTokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuthSessions_ReplacedBySessionId",
                table: "AuthSessions",
                column: "ReplacedBySessionId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthSessions_UserId_CreatedAtUtc",
                table: "AuthSessions",
                columns: new[] { "UserId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BasketCategories_Name",
                table: "BasketCategories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Brands_Name",
                table: "Brands",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CardDetails_BankId",
                table: "CardDetails",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "UX_CardDetails_UserId_Fingerprint",
                table: "CardDetails",
                columns: new[] { "UserId", "Fingerprint" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CardPrefixes_BankId",
                table: "CardPrefixes",
                column: "BankId");

            migrationBuilder.CreateIndex(
                name: "IX_CardPrefixes_Prefix",
                table: "CardPrefixes",
                column: "Prefix",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Categories_ParentCategoryId",
                table: "Categories",
                column: "ParentCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Contacts_UserId_Name_Id",
                table: "Contacts",
                columns: new[] { "UserId", "Name", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderItems_CustomerOrderId",
                table: "CustomerOrderItems",
                column: "CustomerOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderItems_ProductId",
                table: "CustomerOrderItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_CreatedAt_Id",
                table: "CustomerOrders",
                columns: new[] { "CreatedAt", "CustomerOrderId" },
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_ExpiresAtUtc",
                table: "CustomerOrders",
                column: "ExpiresAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_PaymentTransactionId",
                table: "CustomerOrders",
                column: "PaymentTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_PricingQuoteId",
                table: "CustomerOrders",
                column: "PricingQuoteId",
                unique: true,
                filter: "\"PricingQuoteId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_ServiceAreaId",
                table: "CustomerOrders",
                column: "ServiceAreaId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_Status",
                table: "CustomerOrders",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_User_CreatedAt_Id",
                table: "CustomerOrders",
                columns: new[] { "UserId", "CreatedAt", "CustomerOrderId" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryAuditLogs_CreatedAt",
                table: "DeliveryAuditLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryAuditLogs_EntityType_EntityId",
                table: "DeliveryAuditLogs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryBlackoutDates_Date",
                table: "DeliveryBlackoutDates",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryDaySlots_DeliveryDate",
                table: "DeliveryDaySlots",
                column: "DeliveryDate");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryDaySlots_DeliveryDate_StartTime_EndTime",
                table: "DeliveryDaySlots",
                columns: new[] { "DeliveryDate", "StartTime", "EndTime" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryDaySlots_DeliveryTimeWindowId",
                table: "DeliveryDaySlots",
                column: "DeliveryTimeWindowId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliverySlotReservations_DeliveryDaySlotId",
                table: "DeliverySlotReservations",
                column: "DeliveryDaySlotId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliverySlotReservations_OrderDeliveryScheduleItemId",
                table: "DeliverySlotReservations",
                column: "OrderDeliveryScheduleItemId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliverySlotReservations_Status_HoldExpiresAt",
                table: "DeliverySlotReservations",
                columns: new[] { "Status", "HoldExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "UX_DeliverySlotReservations_Active_Order_Slot",
                table: "DeliverySlotReservations",
                columns: new[] { "CustomerOrderId", "DeliveryDaySlotId" },
                unique: true,
                filter: "\"CustomerOrderId\" IS NOT NULL AND \"Status\" IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryTimeWindows_SortOrder",
                table: "DeliveryTimeWindows",
                column: "SortOrder");

            migrationBuilder.CreateIndex(
                name: "IX_DeviceConfigurations_GatewayId",
                table: "DeviceConfigurations",
                column: "GatewayId");

            migrationBuilder.CreateIndex(
                name: "IX_DriverServiceAreas_ServiceAreaId",
                table: "DriverServiceAreas",
                column: "ServiceAreaId");

            migrationBuilder.CreateIndex(
                name: "IX_DriverVehicles_VehicleId",
                table: "DriverVehicles",
                column: "VehicleId");

            migrationBuilder.CreateIndex(
                name: "IX_Drivers_LicenseNumber",
                table: "Drivers",
                column: "LicenseNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FleetMissionEvents_MissionId_At",
                table: "FleetMissionEvents",
                columns: new[] { "MissionId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_FleetMissionStops_CurrentOrder",
                table: "FleetMissionStops",
                column: "OrderId",
                unique: true,
                filter: "\"IsCurrent\" AND \"CompletedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FleetMissionStops_OrderId",
                table: "FleetMissionStops",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_FleetMissions_DriverId",
                table: "FleetMissions",
                column: "DriverId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FleetMissions_DriverId_ServiceAreaId",
                table: "FleetMissions",
                columns: new[] { "DriverId", "ServiceAreaId" });

            migrationBuilder.CreateIndex(
                name: "IX_FleetMissions_DriverId_VehicleId",
                table: "FleetMissions",
                columns: new[] { "DriverId", "VehicleId" });

            migrationBuilder.CreateIndex(
                name: "IX_FleetMissions_ServiceAreaId",
                table: "FleetMissions",
                column: "ServiceAreaId");

            migrationBuilder.CreateIndex(
                name: "IX_FleetMissions_VehicleId",
                table: "FleetMissions",
                column: "VehicleId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GatewayConfigurations_PublishAfterUtc_Id",
                table: "GatewayConfigurations",
                columns: new[] { "PublishAfterUtc", "Id" },
                filter: "\"Version\" > \"PublishedVersion\"");

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessages_CorrelationId",
                table: "InboxMessages",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessages_EventId_Consumer",
                table: "InboxMessages",
                columns: new[] { "EventId", "Consumer" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InboxMessages_IdempotencyKey",
                table: "InboxMessages",
                column: "IdempotencyKey");

            migrationBuilder.CreateIndex(
                name: "IX_InstalledModules_ModuleKey",
                table: "InstalledModules",
                column: "ModuleKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLots_ExpireDate",
                table: "InventoryLots",
                column: "ExpireDate");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLots_ProductId_ExpireDate",
                table: "InventoryLots",
                columns: new[] { "ProductId", "ExpireDate" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLots_StoreId",
                table: "InventoryLots",
                column: "StoreId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLots_SupplierId",
                table: "InventoryLots",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservationAuditLogs_Action_CreatedAt",
                table: "InventoryReservationAuditLogs",
                columns: new[] { "Action", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservationAuditLogs_CreatedAt",
                table: "InventoryReservationAuditLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservationAuditLogs_InventoryReservationId",
                table: "InventoryReservationAuditLogs",
                column: "InventoryReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservationItems_InventoryReservationId",
                table: "InventoryReservationItems",
                column: "InventoryReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservationItems_ProductId_Status",
                table: "InventoryReservationItems",
                columns: new[] { "ProductId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_BasketId",
                table: "InventoryReservations",
                column: "BasketId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_CheckoutId",
                table: "InventoryReservations",
                column: "CheckoutId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_CreatedAt",
                table: "InventoryReservations",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_OrderId",
                table: "InventoryReservations",
                column: "OrderId",
                unique: true,
                filter: "\"OrderId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_ReservationNumber",
                table: "InventoryReservations",
                column: "ReservationNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_Status_ExpiresAt",
                table: "InventoryReservations",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryReservations_UserId_IdempotencyKey",
                table: "InventoryReservations",
                columns: new[] { "UserId", "IdempotencyKey" },
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_KivoAlerts_ReportedAt",
                table: "KivoAlerts",
                column: "ReportedAt");

            migrationBuilder.CreateIndex(
                name: "IX_KivoAlerts_UnitId_Revision_OutsideSince",
                table: "KivoAlerts",
                columns: new[] { "UnitId", "Revision", "OutsideSince" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KivoEvents_UnitId_At",
                table: "KivoEvents",
                columns: new[] { "UnitId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_KivoEvents_UnitId_Boot_Sequence",
                table: "KivoEvents",
                columns: new[] { "UnitId", "Boot", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KivoLifecycleEvents_UnitId_At",
                table: "KivoLifecycleEvents",
                columns: new[] { "UnitId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_KivoStops_CurrentOrder",
                table: "KivoStops",
                column: "OrderId",
                unique: true,
                filter: "\"IsCurrent\" AND \"CompletedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_KivoStops_OrderId",
                table: "KivoStops",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_KivoUnits_DriverId",
                table: "KivoUnits",
                column: "DriverId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KivoUnits_DriverId_ServiceAreaId",
                table: "KivoUnits",
                columns: new[] { "DriverId", "ServiceAreaId" });

            migrationBuilder.CreateIndex(
                name: "IX_KivoUnits_DriverId_VehicleId",
                table: "KivoUnits",
                columns: new[] { "DriverId", "VehicleId" });

            migrationBuilder.CreateIndex(
                name: "IX_KivoUnits_VehicleId",
                table: "KivoUnits",
                column: "VehicleId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModuleInstallationRequests_ModuleId_Revision",
                table: "ModuleInstallationRequests",
                columns: new[] { "ModuleId", "Revision" });

            migrationBuilder.CreateIndex(
                name: "IX_ModuleInstallationRequests_RequestId",
                table: "ModuleInstallationRequests",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModuleMigrations_InstalledModuleId_MigrationId",
                table: "ModuleMigrations",
                columns: new[] { "InstalledModuleId", "MigrationId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationRequests_UserId_Id",
                table: "NotificationRequests",
                columns: new[] { "UserId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveryScheduleItems_DeliveryDaySlotId",
                table: "OrderDeliveryScheduleItems",
                column: "DeliveryDaySlotId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveryScheduleItems_DeliverySlotReservationId",
                table: "OrderDeliveryScheduleItems",
                column: "DeliverySlotReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliveryScheduleItems_OrderDeliveryScheduleId",
                table: "OrderDeliveryScheduleItems",
                column: "OrderDeliveryScheduleId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderDeliverySchedules_CustomerOrderId",
                table: "OrderDeliverySchedules",
                column: "CustomerOrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderRefunds_CompletionIdempotencyKey",
                table: "OrderRefunds",
                column: "CompletionIdempotencyKey",
                unique: true,
                filter: "\"CompletionIdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRefunds_ExternalReference",
                table: "OrderRefunds",
                column: "ExternalReference");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRefunds_OrderId_IdempotencyKey",
                table: "OrderRefunds",
                columns: new[] { "OrderId", "IdempotencyKey" },
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRefunds_OrderId_Status",
                table: "OrderRefunds",
                columns: new[] { "OrderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderRefunds_PaymentTransactionId",
                table: "OrderRefunds",
                column: "PaymentTransactionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_CorrelationId",
                table: "OrderStatusHistories",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_ExternalReference",
                table: "OrderStatusHistories",
                column: "ExternalReference");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_OrderId_CreatedAtUtc",
                table: "OrderStatusHistories",
                columns: new[] { "OrderId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_OrderId_IdempotencyKey",
                table: "OrderStatusHistories",
                columns: new[] { "OrderId", "IdempotencyKey" },
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusHistories_OrderId_StateVersion",
                table: "OrderStatusHistories",
                columns: new[] { "OrderId", "StateVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Otps_PhoneNumber_Code",
                table: "Otps",
                columns: new[] { "PhoneNumber", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxAdminAuditLogs_CreatedAtUtc",
                table: "OutboxAdminAuditLogs",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxAdminAuditLogs_OutboxMessageId",
                table: "OutboxAdminAuditLogs",
                column: "OutboxMessageId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_AggregateType_AggregateId",
                table: "OutboxMessages",
                columns: new[] { "AggregateType", "AggregateId" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_CorrelationId",
                table: "OutboxMessages",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_EventId",
                table: "OutboxMessages",
                column: "EventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_IdempotencyKey",
                table: "OutboxMessages",
                column: "IdempotencyKey",
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_LockedBy_Status",
                table: "OutboxMessages",
                columns: new[] { "LockedBy", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Status_AvailableAtUtc_NextAttemptAtUtc_Prior~",
                table: "OutboxMessages",
                columns: new[] { "Status", "AvailableAtUtc", "NextAttemptAtUtc", "Priority", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAttempts_IdempotencyKey",
                table: "PaymentAttempts",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAttempts_PaymentIntentId_AttemptNumber",
                table: "PaymentAttempts",
                columns: new[] { "PaymentIntentId", "AttemptNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAttempts_Provider_ProviderAttemptReference",
                table: "PaymentAttempts",
                columns: new[] { "Provider", "ProviderAttemptReference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentAttempts_Status_CreatedAtUtc",
                table: "PaymentAttempts",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntents_IdempotencyKey",
                table: "PaymentIntents",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntents_OrderId",
                table: "PaymentIntents",
                column: "OrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntents_Status_CreatedAtUtc",
                table: "PaymentIntents",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentIntents_UserId_CreatedAtUtc",
                table: "PaymentIntents",
                columns: new[] { "UserId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_IdempotencyKey",
                table: "PaymentTransactions",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_OrderId",
                table: "PaymentTransactions",
                column: "OrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_PaymentAttemptId",
                table: "PaymentTransactions",
                column: "PaymentAttemptId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_PaymentIntentId",
                table: "PaymentTransactions",
                column: "PaymentIntentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_ProviderReference",
                table: "PaymentTransactions",
                column: "ProviderReference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_Status_CreatedAtUtc",
                table: "PaymentTransactions",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_UserId_CreatedAtUtc",
                table: "PaymentTransactions",
                columns: new[] { "UserId", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_WalletId",
                table: "PaymentTransactions",
                column: "WalletId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceChangeLog_PriceListId",
                table: "PriceChangeLog",
                column: "PriceListId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceChangeLog_ProductId",
                table: "PriceChangeLog",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PriceLists_IsActive_Currency_Priority",
                table: "PriceLists",
                columns: new[] { "IsActive", "Currency", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_PricingDiscrepancyAudits_CustomerOrderId",
                table: "PricingDiscrepancyAudits",
                column: "CustomerOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PricingDiscrepancyAudits_FinalizedAtUtc",
                table: "PricingDiscrepancyAudits",
                column: "FinalizedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_PricingDiscrepancyAudits_PricingQuoteId",
                table: "PricingDiscrepancyAudits",
                column: "PricingQuoteId");

            migrationBuilder.CreateIndex(
                name: "IX_PricingQuoteAdjustments_PricingQuoteId_Type",
                table: "PricingQuoteAdjustments",
                columns: new[] { "PricingQuoteId", "Type" });

            migrationBuilder.CreateIndex(
                name: "IX_PricingQuoteLines_PricingQuoteId_ProductId",
                table: "PricingQuoteLines",
                columns: new[] { "PricingQuoteId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_PricingQuotes_CustomerId_ShoppingBasketId_Status",
                table: "PricingQuotes",
                columns: new[] { "CustomerId", "ShoppingBasketId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PricingQuotes_CustomerOrderId",
                table: "PricingQuotes",
                column: "CustomerOrderId",
                unique: true,
                filter: "\"CustomerOrderId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PricingQuotes_QuoteNumber",
                table: "PricingQuotes",
                column: "QuoteNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PricingQuotes_Status_ValidUntilUtc",
                table: "PricingQuotes",
                columns: new[] { "Status", "ValidUntilUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PricingQuotes_ValidUntilUtc",
                table: "PricingQuotes",
                column: "ValidUntilUtc");

            migrationBuilder.CreateIndex(
                name: "IX_PricingRuleSets_Currency_Version",
                table: "PricingRuleSets",
                columns: new[] { "Currency", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PricingRuleSets_Status_Currency_Version",
                table: "PricingRuleSets",
                columns: new[] { "Status", "Currency", "Version" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductBarcodes_ProductId_Barcode",
                table: "ProductBarcodes",
                columns: new[] { "ProductId", "Barcode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_PriceListId_ProductId_ValidFrom",
                table: "ProductPrices",
                columns: new[] { "PriceListId", "ProductId", "ValidFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProductPrices_ProductId",
                table: "ProductPrices",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_BrandId",
                table: "Products",
                column: "BrandId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId",
                table: "Products",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_SKU",
                table: "Products",
                column: "SKU",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_UnitId",
                table: "Products",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreaAuditLogs_CreatedAt",
                table: "ServiceAreaAuditLogs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreaAuditLogs_ServiceAreaId_Action",
                table: "ServiceAreaAuditLogs",
                columns: new[] { "ServiceAreaId", "Action" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreaExceptionDates_ServiceAreaId_Date",
                table: "ServiceAreaExceptionDates",
                columns: new[] { "ServiceAreaId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreaGeometryHistories_ServiceAreaId_GeometryVersion",
                table: "ServiceAreaGeometryHistories",
                columns: new[] { "ServiceAreaId", "GeometryVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreaH3Cells_H3Index_Resolution",
                table: "ServiceAreaH3Cells",
                columns: new[] { "H3Index", "Resolution" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreaH3Cells_ServiceAreaId_H3Index",
                table: "ServiceAreaH3Cells",
                columns: new[] { "ServiceAreaId", "H3Index" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreaH3RebuildLogs_ServiceAreaId_GeometryVersion_Reso~",
                table: "ServiceAreaH3RebuildLogs",
                columns: new[] { "ServiceAreaId", "GeometryVersion", "Resolution", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreaOperatingHours_ServiceAreaId_DayOfWeek_SortOrder",
                table: "ServiceAreaOperatingHours",
                columns: new[] { "ServiceAreaId", "DayOfWeek", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreas_Code",
                table: "ServiceAreas",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreas_Geometry_Gist",
                table: "ServiceAreas",
                column: "Geometry")
                .Annotation("Npgsql:IndexMethod", "GIST");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceAreas_IsActive_Priority",
                table: "ServiceAreas",
                columns: new[] { "IsActive", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingBaskets_BasketCategoryId_IsPublished_IsActive",
                table: "ShoppingBaskets",
                columns: new[] { "BasketCategoryId", "IsPublished", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ShoppingBaskets_Tier_IsPublished_IsActive",
                table: "ShoppingBaskets",
                columns: new[] { "Tier", "IsPublished", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_UserAddresses_UserId",
                table: "UserAddresses",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Vehicles_RegistrationPlate",
                table: "Vehicles",
                column: "RegistrationPlate",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VerifiedModuleInstallationAuthorizations_InstallationReques~",
                table: "VerifiedModuleInstallationAuthorizations",
                column: "InstallationRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VerifiedModuleInstallationAuthorizations_ModuleId_Revoked_E~",
                table: "VerifiedModuleInstallationAuthorizations",
                columns: new[] { "ModuleId", "Revoked", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_WalletLedgerEntries_IdempotencyKey",
                table: "WalletLedgerEntries",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WalletLedgerEntries_UserId_WalletLedgerEntryId",
                table: "WalletLedgerEntries",
                columns: new[] { "UserId", "WalletLedgerEntryId" });

            migrationBuilder.CreateIndex(
                name: "IX_WalletLedgerEntries_WalletId_WalletLedgerEntryId",
                table: "WalletLedgerEntries",
                columns: new[] { "WalletId", "WalletLedgerEntryId" });

            migrationBuilder.CreateIndex(
                name: "UX_WalletLedgerEntries_PaymentDebit",
                table: "WalletLedgerEntries",
                column: "PaymentTransactionId",
                unique: true,
                filter: "\"Direction\" = 1");

            migrationBuilder.CreateIndex(
                name: "UX_WalletLedgerEntries_RefundCredit",
                table: "WalletLedgerEntries",
                column: "OrderRefundId",
                unique: true,
                filter: "\"OrderRefundId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Wallets_UserId",
                table: "Wallets",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_operational_assignment_ready_AssignmentId",
                table: "operational_assignment_ready",
                column: "AssignmentId");

            migrationBuilder.CreateIndex(
                name: "IX_operational_assignment_ready_AssignmentId_AssignmentVersion",
                table: "operational_assignment_ready",
                columns: new[] { "AssignmentId", "AssignmentVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_operational_assignment_ready_MissionId",
                table: "operational_assignment_ready",
                column: "MissionId");

            migrationBuilder.CreateIndex(
                name: "IX_shoppingBasketItems_ProductId",
                table: "shoppingBasketItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_shoppingBasketItems_ShoppingBasketId_ProductId",
                table: "shoppingBasketItems",
                columns: new[] { "ShoppingBasketId", "ProductId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_DeliverySlotReservations_OrderDeliveryScheduleItems_OrderDe~",
                table: "DeliverySlotReservations",
                column: "OrderDeliveryScheduleItemId",
                principalTable: "OrderDeliveryScheduleItems",
                principalColumn: "OrderDeliveryScheduleItemId",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CustomerOrders_AspNetUsers_UserId",
                table: "CustomerOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_DeliverySlotReservations_CustomerOrders_CustomerOrderId",
                table: "DeliverySlotReservations");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderDeliverySchedules_CustomerOrders_CustomerOrderId",
                table: "OrderDeliverySchedules");

            migrationBuilder.DropForeignKey(
                name: "FK_DeliveryDaySlots_DeliveryTimeWindows_DeliveryTimeWindowId",
                table: "DeliveryDaySlots");

            migrationBuilder.DropForeignKey(
                name: "FK_DeliverySlotReservations_DeliveryDaySlots_DeliveryDaySlotId",
                table: "DeliverySlotReservations");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderDeliveryScheduleItems_DeliveryDaySlots_DeliveryDaySlot~",
                table: "OrderDeliveryScheduleItems");

            migrationBuilder.DropForeignKey(
                name: "FK_DeliverySlotReservations_OrderDeliveryScheduleItems_OrderDe~",
                table: "DeliverySlotReservations");

            migrationBuilder.DropTable(
                name: "AspNetRoleClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens");

            migrationBuilder.DropTable(
                name: "AuthSessions");

            migrationBuilder.DropTable(
                name: "CardDetails");

            migrationBuilder.DropTable(
                name: "CardPrefixes");

            migrationBuilder.DropTable(
                name: "Contacts");

            migrationBuilder.DropTable(
                name: "CustomerOrderItems");

            migrationBuilder.DropTable(
                name: "DeliveryAuditLogs");

            migrationBuilder.DropTable(
                name: "DeliveryBlackoutDates");

            migrationBuilder.DropTable(
                name: "DeliveryPlanningPolicies");

            migrationBuilder.DropTable(
                name: "DeviceConfigurations");

            migrationBuilder.DropTable(
                name: "Fees");

            migrationBuilder.DropTable(
                name: "FleetMissionEvents");

            migrationBuilder.DropTable(
                name: "FleetMissionStops");

            migrationBuilder.DropTable(
                name: "InboxMessages");

            migrationBuilder.DropTable(
                name: "InventoryLots");

            migrationBuilder.DropTable(
                name: "InventoryReservationAuditLogs");

            migrationBuilder.DropTable(
                name: "InventoryReservationItems");

            migrationBuilder.DropTable(
                name: "JobRequests");

            migrationBuilder.DropTable(
                name: "KivoAlerts");

            migrationBuilder.DropTable(
                name: "KivoEvents");

            migrationBuilder.DropTable(
                name: "KivoLifecycleEvents");

            migrationBuilder.DropTable(
                name: "KivoStops");

            migrationBuilder.DropTable(
                name: "ModuleInstallationRequests");

            migrationBuilder.DropTable(
                name: "ModuleMigrations");

            migrationBuilder.DropTable(
                name: "NotificationRequests");

            migrationBuilder.DropTable(
                name: "OrderStatusHistories");

            migrationBuilder.DropTable(
                name: "Otps");

            migrationBuilder.DropTable(
                name: "OutboxAdminAuditLogs");

            migrationBuilder.DropTable(
                name: "OutboxMessages");

            migrationBuilder.DropTable(
                name: "PriceChangeLog");

            migrationBuilder.DropTable(
                name: "PricingDiscrepancyAudits");

            migrationBuilder.DropTable(
                name: "PricingQuoteAdjustments");

            migrationBuilder.DropTable(
                name: "PricingQuoteLines");

            migrationBuilder.DropTable(
                name: "PricingRuleSets");

            migrationBuilder.DropTable(
                name: "ProductBarcodes");

            migrationBuilder.DropTable(
                name: "ProductPrices");

            migrationBuilder.DropTable(
                name: "ServiceAreaAuditLogs");

            migrationBuilder.DropTable(
                name: "ServiceAreaExceptionDates");

            migrationBuilder.DropTable(
                name: "ServiceAreaGeometryHistories");

            migrationBuilder.DropTable(
                name: "ServiceAreaH3Cells");

            migrationBuilder.DropTable(
                name: "ServiceAreaH3RebuildLogs");

            migrationBuilder.DropTable(
                name: "ServiceAreaOperatingHours");

            migrationBuilder.DropTable(
                name: "UserAddresses");

            migrationBuilder.DropTable(
                name: "VerifiedModuleInstallationAuthorizations");

            migrationBuilder.DropTable(
                name: "WalletLedgerEntries");

            migrationBuilder.DropTable(
                name: "operational_assignment_ready");

            migrationBuilder.DropTable(
                name: "shoppingBasketItems");

            migrationBuilder.DropTable(
                name: "AspNetRoles");

            migrationBuilder.DropTable(
                name: "Banks");

            migrationBuilder.DropTable(
                name: "GatewayConfigurations");

            migrationBuilder.DropTable(
                name: "FleetMissionPlans");

            migrationBuilder.DropTable(
                name: "Stores");

            migrationBuilder.DropTable(
                name: "Suppliers");

            migrationBuilder.DropTable(
                name: "InventoryReservations");

            migrationBuilder.DropTable(
                name: "KivoPlans");

            migrationBuilder.DropTable(
                name: "InstalledModules");

            migrationBuilder.DropTable(
                name: "PricingQuotes");

            migrationBuilder.DropTable(
                name: "PriceLists");

            migrationBuilder.DropTable(
                name: "OrderRefunds");

            migrationBuilder.DropTable(
                name: "Products");

            migrationBuilder.DropTable(
                name: "ShoppingBaskets");

            migrationBuilder.DropTable(
                name: "FleetMissions");

            migrationBuilder.DropTable(
                name: "KivoUnits");

            migrationBuilder.DropTable(
                name: "PaymentTransactions");

            migrationBuilder.DropTable(
                name: "Brands");

            migrationBuilder.DropTable(
                name: "Categories");

            migrationBuilder.DropTable(
                name: "Units");

            migrationBuilder.DropTable(
                name: "BasketCategories");

            migrationBuilder.DropTable(
                name: "DriverServiceAreas");

            migrationBuilder.DropTable(
                name: "DriverVehicles");

            migrationBuilder.DropTable(
                name: "PaymentAttempts");

            migrationBuilder.DropTable(
                name: "Wallets");

            migrationBuilder.DropTable(
                name: "ServiceAreas");

            migrationBuilder.DropTable(
                name: "Drivers");

            migrationBuilder.DropTable(
                name: "Vehicles");

            migrationBuilder.DropTable(
                name: "PaymentIntents");

            migrationBuilder.DropTable(
                name: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "CustomerOrders");

            migrationBuilder.DropTable(
                name: "DeliveryTimeWindows");

            migrationBuilder.DropTable(
                name: "DeliveryDaySlots");

            migrationBuilder.DropTable(
                name: "OrderDeliveryScheduleItems");

            migrationBuilder.DropTable(
                name: "DeliverySlotReservations");

            migrationBuilder.DropTable(
                name: "OrderDeliverySchedules");
        }
    }
}
