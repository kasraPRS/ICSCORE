using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Domain.Fleet;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Core.Models.Auth;
using UserApi.Core.Models.Devices;
using UserApi.Core.Models.Kivo;
using UserApi.Core.Models.Inventory;
using UserApi.Core.Models.Orders;
using UserApi.Core.Models.Outbox;
using UserApi.Core.Models.Payments;
using UserApi.Core.Models.Pricing;
using UserApi.Core.Models.ServiceAreas;
using UserApi.Core.Models.Icsco;

namespace UserApi.Data
{
    public class ApiDbContext : IdentityDbContext<ApplicationUser>
    {
        // public DbSet<OperationalAssignmentReady> OperationalAssignmentReady { get; set; }
        public DbSet<CardDetail> CardDetails { get; set; }
        public DbSet<Otp> Otps { get; set; }
        public DbSet<CardPrefix> CardPrefixes { get; set; }
        public DbSet<Bank> Banks { get; set; }
        //public DbSet<TransactionLog> TransactionLogs { get; set; } // درست کردن نام DbSet
        public DbSet<Fee> Fees { get; set; }
        public DbSet<Wallet> Wallets { get; set; }
        public DbSet<PaymentIntent> PaymentIntents => Set<PaymentIntent>();
        public DbSet<PaymentAttempt> PaymentAttempts => Set<PaymentAttempt>();
        public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
        public DbSet<WalletLedgerEntry> WalletLedgerEntries => Set<WalletLedgerEntry>();
        public DbSet<AuthSession> AuthSessions => Set<AuthSession>();
        public DbSet<DeviceConfiguration> DeviceConfigurations => Set<DeviceConfiguration>();
        public DbSet<GatewayConfiguration> GatewayConfigurations => Set<GatewayConfiguration>();

        public DbSet<Contact> Contacts { get; set; }
        public DbSet<UserAddress> UserAddresses { get; set; }
        public DbSet<Category> Categories => Set<Category>();
        public DbSet<Brand> Brands => Set<Brand>();
        public DbSet<Unit> Units => Set<Unit>();
        public DbSet<Supplier> Suppliers => Set<Supplier>();
        public DbSet<Store> Stores => Set<Store>();

        public DbSet<Product> Products => Set<Product>();
        public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();

        public DbSet<PriceList> PriceLists => Set<PriceList>();
        public DbSet<ProductPrice> ProductPrices => Set<ProductPrice>();
        public DbSet<PriceChangeLog> PriceChangeLogs => Set<PriceChangeLog>();
        public DbSet<PricingRuleSet> PricingRuleSets => Set<PricingRuleSet>();
        public DbSet<PricingQuote> PricingQuotes => Set<PricingQuote>();
        public DbSet<PricingQuoteLine> PricingQuoteLines => Set<PricingQuoteLine>();
        public DbSet<PricingQuoteAdjustment> PricingQuoteAdjustments => Set<PricingQuoteAdjustment>();
        public DbSet<PricingDiscrepancyAudit> PricingDiscrepancyAudits => Set<PricingDiscrepancyAudit>();

        public DbSet<InventoryLot> InventoryLots => Set<InventoryLot>();
        public DbSet<InventoryReservation> InventoryReservations => Set<InventoryReservation>();
        public DbSet<InventoryReservationItem> InventoryReservationItems => Set<InventoryReservationItem>();
        public DbSet<InventoryReservationAuditLog> InventoryReservationAuditLogs => Set<InventoryReservationAuditLog>();
        public DbSet<BasketCategory> BasketCategories => Set<BasketCategory>();
        public DbSet<ShoppingBasket> ShoppingBaskets => Set<ShoppingBasket>();
        public DbSet<ShoppingBasketItem> shoppingBasketItems => Set<ShoppingBasketItem>();
        public DbSet<CustomerOrder> CustomerOrders { get; set; }
        public DbSet<CustomerOrderItem> CustomerOrderItems { get; set; }
        public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
        public DbSet<OrderRefund> OrderRefunds => Set<OrderRefund>();
        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
        public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
        public DbSet<OutboxAdminAuditLog> OutboxAdminAuditLogs => Set<OutboxAdminAuditLog>();
        public DbSet<JobRequest> JobRequests { get; set; }
        public DbSet<NotificationRequest> NotificationRequests { get; set; }

        public DbSet<DeliveryPlanningPolicy> DeliveryPlanningPolicies => Set<DeliveryPlanningPolicy>();
        public DbSet<DeliveryTimeWindow> DeliveryTimeWindows => Set<DeliveryTimeWindow>();
        public DbSet<DeliveryDaySlot> DeliveryDaySlots => Set<DeliveryDaySlot>();
        public DbSet<DeliverySlotReservation> DeliverySlotReservations => Set<DeliverySlotReservation>();
        public DbSet<OrderDeliverySchedule> OrderDeliverySchedules => Set<OrderDeliverySchedule>();
        public DbSet<OrderDeliveryScheduleItem> OrderDeliveryScheduleItems => Set<OrderDeliveryScheduleItem>();
        public DbSet<DeliveryBlackoutDate> DeliveryBlackoutDates => Set<DeliveryBlackoutDate>();
        public DbSet<DeliveryAuditLog> DeliveryAuditLogs => Set<DeliveryAuditLog>();
        public DbSet<Driver> Drivers => Set<Driver>();
        public DbSet<Vehicle> Vehicles => Set<Vehicle>();
        public DbSet<DriverVehicle> DriverVehicles => Set<DriverVehicle>();
        public DbSet<DriverServiceArea> DriverServiceAreas => Set<DriverServiceArea>();
        public DbSet<FleetMission> FleetMissions => Set<FleetMission>();
        public DbSet<FleetMissionEvent> FleetMissionEvents => Set<FleetMissionEvent>();
        public DbSet<FleetMissionPlan> FleetMissionPlans => Set<FleetMissionPlan>();
        public DbSet<FleetMissionStop> FleetMissionStops => Set<FleetMissionStop>();
        public DbSet<KivoLifecycleEvent> KivoLifecycleEvents => Set<KivoLifecycleEvent>();
        public DbSet<KivoUnit> KivoUnits => Set<KivoUnit>();
        public DbSet<KivoPlan> KivoPlans => Set<KivoPlan>();
        public DbSet<KivoStop> KivoStops => Set<KivoStop>();
        public DbSet<KivoEvent> KivoEvents => Set<KivoEvent>();
        public DbSet<KivoAlert> KivoAlerts => Set<KivoAlert>();
        public DbSet<ServiceArea> ServiceAreas => Set<ServiceArea>();
        public DbSet<ServiceAreaOperatingHour> ServiceAreaOperatingHours => Set<ServiceAreaOperatingHour>();
        public DbSet<ServiceAreaExceptionDate> ServiceAreaExceptionDates => Set<ServiceAreaExceptionDate>();
        public DbSet<ServiceAreaH3Cell> ServiceAreaH3Cells => Set<ServiceAreaH3Cell>();
        public DbSet<ServiceAreaGeometryHistory> ServiceAreaGeometryHistories => Set<ServiceAreaGeometryHistory>();
        public DbSet<ServiceAreaAuditLog> ServiceAreaAuditLogs => Set<ServiceAreaAuditLog>();
        public DbSet<ServiceAreaH3RebuildLog> ServiceAreaH3RebuildLogs => Set<ServiceAreaH3RebuildLog>();
        public DbSet<InstalledModule> InstalledModules => Set<InstalledModule>();
        public DbSet<ModuleMigration> ModuleMigrations => Set<ModuleMigration>();
        public DbSet<ModuleInstallationRequest> ModuleInstallationRequests => Set<ModuleInstallationRequest>();
        public DbSet<VerifiedModuleInstallationAuthorization> VerifiedModuleInstallationAuthorizations => Set<VerifiedModuleInstallationAuthorization>();

        public ApiDbContext(DbContextOptions<ApiDbContext> options)
            : base(options)
        {
        }


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ConfigureFleet();
            modelBuilder.ConfigureFleetMissions();
            modelBuilder.ConfigureKivo();
            modelBuilder.Entity<GatewayConfiguration>(gateway =>
            {
                gateway.Property(item => item.Name).HasMaxLength(100);
                gateway.HasIndex(item => new { item.PublishAfterUtc, item.Id })
                    .HasFilter("\"Version\" > \"PublishedVersion\"");
            });
            modelBuilder.Entity<DeviceConfiguration>(device =>
            {
                device.Property(item => item.Name).HasMaxLength(100);
                device.Property(item => item.Description).HasMaxLength(500);
                device.Property(item => item.Metric).HasMaxLength(20);
                device.HasOne<GatewayConfiguration>().WithMany().HasForeignKey(item => item.GatewayId);
            });
            modelBuilder.Entity<Otp>()
            .HasIndex(o => new { o.PhoneNumber, o.Code })
            .IsUnique(); // جلوگیری از ایجاد OTPهای تکراری
            modelBuilder.Entity<Otp>()
                .Property(o => o.Salt)
                .HasMaxLength(128)
                .IsRequired();
            modelBuilder.Entity<Otp>()
                .Property(o => o.AttemptCount)
                .HasDefaultValue(0);
            modelBuilder.Entity<CardDetail>(b =>
            {
                b.ToTable("CardDetails", table =>
                {
                    table.HasCheckConstraint(
                        "CK_CardDetails_Bin_Digits",
                        "\"Bin\" ~ '^[0-9]{6}$'");
                    table.HasCheckConstraint(
                        "CK_CardDetails_LastFour_Digits",
                        "\"LastFour\" ~ '^[0-9]{4}$'");
                    table.HasCheckConstraint(
                        "CK_CardDetails_Fingerprint_Hex",
                        "\"Fingerprint\" ~ '^[0-9a-f]{64}$'");
                    table.HasCheckConstraint(
                        "CK_CardDetails_ExpirationDate_Format",
                        "\"ExpirationDate\" ~ '^(0[1-9]|1[0-2])/[0-9]{2}$'");
                });
                b.HasKey(card => card.Id);
                b.Property(card => card.Bin).HasMaxLength(6).IsRequired();
                b.Property(card => card.LastFour).HasMaxLength(4).IsRequired();
                b.Property(card => card.Fingerprint).HasMaxLength(64).IsRequired();
                b.Property(card => card.ExpirationDate).HasMaxLength(5).IsRequired();
                b.Property(card => card.UserId).HasMaxLength(450).IsRequired();
                b.HasIndex(card => new { card.UserId, card.Fingerprint })
                    .IsUnique()
                    .HasDatabaseName("UX_CardDetails_UserId_Fingerprint");

                b.HasOne(card => card.User)
                    .WithMany(user => user.Cards)
                    .HasForeignKey(card => card.UserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Cascade);

                b.HasOne(card => card.Bank)
                    .WithMany(bank => bank.CardDetails)
                    .HasForeignKey(card => card.BankId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });


            modelBuilder.Entity<CardPrefix>()
                .HasOne(p => p.Bank)
                .WithMany(b => b.CardPrefixes)
                .HasForeignKey(p => p.BankId);
            modelBuilder.Entity<Contact>(b =>
            {
                b.ToTable("Contacts", table =>
                {
                    table.HasCheckConstraint(
                        "CK_Contacts_Phone_Format",
                        "\"Phone\" ~ '^09[0-9]{9}$'");
                    table.HasCheckConstraint(
                        "CK_Contacts_DestinationCardBin_Digits",
                        "\"DestinationCardBin\" ~ '^[0-9]{6}$'");
                    table.HasCheckConstraint(
                        "CK_Contacts_DestinationCardLastFour_Digits",
                        "\"DestinationCardLastFour\" ~ '^[0-9]{4}$'");
                    table.HasCheckConstraint(
                        "CK_Contacts_DestinationCardFingerprint_Hex",
                        "\"DestinationCardFingerprint\" ~ '^[0-9a-f]{64}$'");
                });
                b.HasKey(contact => contact.Id);
                b.Property(contact => contact.Name).HasMaxLength(100).IsRequired();
                b.Property(contact => contact.Phone).HasMaxLength(11).IsRequired();
                b.Property(contact => contact.Mail).HasMaxLength(254);
                b.Property(contact => contact.DestinationCardBin).HasMaxLength(6).IsRequired();
                b.Property(contact => contact.DestinationCardLastFour).HasMaxLength(4).IsRequired();
                b.Property(contact => contact.DestinationCardFingerprint).HasMaxLength(64).IsRequired();
                b.Property(contact => contact.UserId).HasMaxLength(450).IsRequired();
                b.HasIndex(contact => new { contact.UserId, contact.Name, contact.Id })
                    .HasDatabaseName("IX_Contacts_UserId_Name_Id");

                b.HasOne(contact => contact.User)
                    .WithMany(user => user.Contacts)
                    .HasForeignKey(contact => contact.UserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<UserAddress>(b =>
            {
                b.ToTable("UserAddresses");
                b.HasKey(x => x.Id);

                b.Property(x => x.Title).HasMaxLength(100);
                b.Property(x => x.ReceiverName).HasMaxLength(100).IsRequired();
                b.Property(x => x.ReceiverLastName).HasMaxLength(100).IsRequired();
                b.Property(x => x.ReceiverCellNumber).HasMaxLength(20).IsRequired();
                b.Property(x => x.ReceiverAddress).HasMaxLength(500).IsRequired();
                b.Property(x => x.ReceiverPlate).HasMaxLength(20);
                b.Property(x => x.ReceiverFloor).HasMaxLength(20);
                b.Property(x => x.ReceiverUnit).HasMaxLength(20);
                b.Property(x => x.ReceiverZipCode).HasMaxLength(20).IsRequired();
                b.Property(x => x.GeoNameId).HasMaxLength(50).IsRequired();
                b.Property(x => x.Latitude).HasPrecision(9, 6);
                b.Property(x => x.Longitude).HasPrecision(9, 6);
                b.Property(x => x.IsDefault).HasDefaultValue(false);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

                b.HasOne(x => x.User)
                 .WithMany(u => u.Addresses)
                 .HasForeignKey(x => x.UserId)
                 .IsRequired()
                 .OnDelete(DeleteBehavior.Cascade);

                b.HasIndex(x => x.UserId);
            });

            modelBuilder.Entity<NotificationRequest>(b =>
            {
                b.ToTable("NotificationRequests");
                b.HasKey(notification => notification.Id);
                b.Property(notification => notification.UserId)
                    .HasMaxLength(450)
                    .IsRequired();
                b.Property(notification => notification.Message)
                    .HasMaxLength(500)
                    .IsRequired();
                b.HasIndex(notification => new { notification.UserId, notification.Id })
                    .HasDatabaseName("IX_NotificationRequests_UserId_Id");
                b.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(notification => notification.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<Bank>().HasData(
                 new Bank { Id = 1, Name = "بانک ملی ایران", SwiftCode = "BKAB12" },
                 new Bank { Id = 2, Name = "بانک سپه", SwiftCode = "BKB123" },
                 new Bank { Id = 3, Name = "بانک اقتصاد نوین", SwiftCode = "BKEN34" },
                 new Bank { Id = 4, Name = "بانک سامان", SwiftCode = "BKSAM56" },
                 new Bank { Id = 5, Name = "بانک ملت", SwiftCode = "BKML78" },
                 new Bank { Id = 6, Name = "بانک صادرات ایران", SwiftCode = "BKEX90" },
                 new Bank { Id = 7, Name = "بانک کشاورزی", SwiftCode = "BKAG12" },
                 new Bank { Id = 8, Name = "بانک مسکن", SwiftCode = "BKHS34" },
                 new Bank { Id = 9, Name = "بانک پاسارگاد", SwiftCode = "BKPS56" },
                 new Bank { Id = 10, Name = "بانک پارسیان", SwiftCode = "BKPR78" }
             );
            modelBuilder.Entity<CardPrefix>()
                .HasIndex(c => c.Prefix)
                    .IsUnique();
            modelBuilder.Entity<CardPrefix>().HasData(
              new CardPrefix { Id = 1, Prefix = "603799", BankName = "بانک ملی ایران", BankId = 1 },
              new CardPrefix { Id = 2, Prefix = "589210", BankName = "بانک سپه", BankId = 2 },
              new CardPrefix { Id = 3, Prefix = "627412", BankName = "بانک اقتصاد نوین", BankId = 3 },
              new CardPrefix { Id = 4, Prefix = "621986", BankName = "بانک سامان", BankId = 4 },
              new CardPrefix { Id = 5, Prefix = "610433", BankName = "بانک ملت", BankId = 5 },
              new CardPrefix { Id = 6, Prefix = "603769", BankName = "بانک صادرات ایران", BankId = 6 },
              new CardPrefix { Id = 7, Prefix = "639217", BankName = "بانک کشاورزی", BankId = 7 },
              new CardPrefix { Id = 8, Prefix = "628023", BankName = "بانک مسکن", BankId = 8 },
              new CardPrefix { Id = 9, Prefix = "502229", BankName = "بانک پاسارگاد", BankId = 9 },
              new CardPrefix { Id = 10, Prefix = "622106", BankName = "بانک پارسیان", BankId = 10 },
              new CardPrefix { Id = 11, Prefix = "639347", BankName = "بانک پاسارگاد", BankId = 9 },
              new CardPrefix { Id = 12, Prefix = "627884", BankName = "بانک پارسیان", BankId = 10 },
              new CardPrefix { Id = 13, Prefix = "505785", BankName = "بانک ایران‌زمین", BankId = 6 },
              new CardPrefix { Id = 14, Prefix = "606373", BankName = "بانک قرض‌الحسنه مهر ایران", BankId = 8 }
          );

            // تنظیمات بیشتر برای TransactionLog
            // =======================
            // Luxury Market Mapping
            // =======================

            // Category self-reference
            modelBuilder.Entity<Category>(b =>
            {
                b.ToTable("Categories");
                b.HasKey(x => x.CategoryId);

                b.Property(x => x.Name).HasMaxLength(150).IsRequired();

                b.HasOne(x => x.ParentCategory)
                 .WithMany(x => x.Children)
                 .HasForeignKey(x => x.ParentCategoryId)
                 .OnDelete(DeleteBehavior.NoAction);
            });

            modelBuilder.Entity<Brand>(b =>
            {
                b.ToTable("Brands");
                b.HasKey(x => x.BrandId);

                b.Property(x => x.Name).HasMaxLength(150).IsRequired();
                b.HasIndex(x => x.Name).IsUnique();

                b.Property(x => x.Country).HasMaxLength(80);
                b.Property(x => x.IsPremium).HasDefaultValue(true);
            });

            modelBuilder.Entity<Unit>(b =>
            {
                b.ToTable("Units");
                b.HasKey(x => x.UnitId);

                b.Property(x => x.Name).HasMaxLength(50).IsRequired();
                b.Property(x => x.Symbol).HasMaxLength(20);
            });

            modelBuilder.Entity<Supplier>(b =>
            {
                b.ToTable("Suppliers");
                b.HasKey(x => x.SupplierId);
                b.Property(x => x.Name).HasMaxLength(200).IsRequired();
                b.Property(x => x.Name_fa).HasMaxLength(200).IsRequired();
                b.Property(x => x.Phone).HasMaxLength(30);
                b.Property(x => x.IsImporter).HasDefaultValue(false);
                b.Property(x => x.City).HasMaxLength(100);
                b.Property(x => x.Address).HasMaxLength(256);
            });

            modelBuilder.Entity<Store>(b =>
            {
                b.ToTable("Stores");
                b.HasKey(x => x.StoreId);

                b.Property(x => x.Name).HasMaxLength(200).IsRequired();
                b.Property(x => x.Name_fa).HasMaxLength(200).IsRequired();
                b.Property(x => x.Area).HasMaxLength(120);
                b.Property(x => x.Address).HasMaxLength(400);
            });

            modelBuilder.Entity<Product>(b =>
            {
                b.ToTable("Products");
                b.HasKey(x => x.ProductId);

                b.Property(x => x.SKU).HasMaxLength(40).IsRequired();
                b.HasIndex(x => x.SKU).IsUnique();
                b.Property(x => x.IsQuickExpire).HasDefaultValue(false);

                b.Property(x => x.ShelfLifeDays);

                b.Property(x => x.NameFa).HasMaxLength(250).IsRequired();
                b.Property(x => x.NameEn).HasMaxLength(250);

                b.Property(x => x.NetWeightValue).HasPrecision(12, 3);
                b.Property(x => x.NetWeightUnit).HasMaxLength(20);

                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.Property(x => x.IsActive).HasDefaultValue(true);

                b.HasOne(x => x.Category)
                 .WithMany(c => c.Products)
                 .HasForeignKey(x => x.CategoryId)
                 .OnDelete(DeleteBehavior.Restrict);

                b.HasOne(x => x.Brand)
                 .WithMany(br => br.Products)
                 .HasForeignKey(x => x.BrandId)
                 .OnDelete(DeleteBehavior.SetNull);

                b.HasOne(x => x.Unit)
                 .WithMany(u => u.Products)
                 .HasForeignKey(x => x.UnitId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<ProductBarcode>(b =>
            {
                b.ToTable("ProductBarcodes");
                b.HasKey(x => x.BarcodeId);

                b.Property(x => x.Barcode).HasMaxLength(30).IsRequired();
                b.Property(x => x.BarcodeType).HasMaxLength(10).IsRequired();
                b.Property(x => x.IsPrimary).HasDefaultValue(false);

                b.HasIndex(x => new { x.ProductId, x.Barcode }).IsUnique();

                b.HasOne(x => x.Product)
                 .WithMany(p => p.Barcodes)
                 .HasForeignKey(x => x.ProductId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PriceList>(b =>
            {
                b.ToTable("PriceLists", table =>
                {
                    table.HasCheckConstraint(
                        "CK_PriceLists_Currency_Format",
                        "\"Currency\" ~ '^[A-Z]{3,10}$'");
                });
                b.HasKey(x => x.PriceListId);

                b.Property(x => x.Name).HasMaxLength(120).IsRequired();
                b.Property(x => x.Currency).HasMaxLength(10).HasDefaultValue("IRR");
                b.Property(x => x.IsActive).HasDefaultValue(true);
                b.Property(x => x.Priority).HasDefaultValue(0);
                b.Property(x => x.Version).HasDefaultValue(1);
                b.Property(x => x.CreatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => new { x.IsActive, x.Currency, x.Priority });
            });

            modelBuilder.Entity<ProductPrice>(b =>
            {
                b.ToTable("ProductPrices", table =>
                {
                    table.HasCheckConstraint("CK_ProductPrices_PriceIRR_Positive", "\"PriceIRR\" > 0");
                    table.HasCheckConstraint(
                        "CK_ProductPrices_ValidRange",
                        "\"ValidTo\" IS NULL OR \"ValidFrom\" <= \"ValidTo\"");
                });
                b.HasKey(x => x.ProductPriceId);

                b.Property(x => x.PriceIRR).IsRequired();
                b.Property(x => x.ValidFrom).HasDefaultValueSql("CURRENT_TIMESTAMP");

                b.HasIndex(x => new { x.PriceListId, x.ProductId, x.ValidFrom }).IsUnique();

                b.HasOne(x => x.PriceList)
                 .WithMany(x => x.ProductPrices)
                 .HasForeignKey(x => x.PriceListId)
                 .OnDelete(DeleteBehavior.Restrict);

                b.HasOne(x => x.Product)
                 .WithMany(x => x.Prices)
                 .HasForeignKey(x => x.ProductId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PriceChangeLog>(b =>
            {
                b.ToTable("PriceChangeLog");
                b.HasKey(x => x.LogId);

                b.Property(x => x.ChangedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.Property(x => x.ChangedBy).HasMaxLength(120);
                b.Property(x => x.Reason).HasMaxLength(300);

                b.HasOne(x => x.Product)
                 .WithMany()
                 .HasForeignKey(x => x.ProductId)
                 .OnDelete(DeleteBehavior.Restrict);

                b.HasOne(x => x.PriceList)
                 .WithMany()
                 .HasForeignKey(x => x.PriceListId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<InventoryLot>(b =>
            {
                b.ToTable("InventoryLots", table =>
                {
                    table.HasCheckConstraint("CK_InventoryLots_QtyOnHand_NonNegative", "\"QtyOnHand\" >= 0");
                    table.HasCheckConstraint("CK_InventoryLots_ReservedQuantity_NonNegative", "\"ReservedQuantity\" >= 0");
                    table.HasCheckConstraint("CK_InventoryLots_ReservedQuantity_NotAboveOnHand", "\"ReservedQuantity\" <= \"QtyOnHand\"");
                });

                // ✅ این خط مشکل اصلی تو را حل می‌کند
                b.HasKey(x => x.LotId);

                b.Property(x => x.QtyOnHand).HasPrecision(18, 3);
                b.Property(x => x.ReservedQuantity).HasPrecision(18, 3).HasDefaultValue(0m);
                b.Property(x => x.ReceivedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.Property(x => x.LotNumber).HasMaxLength(60);

                // DateOnly -> SQL type date
                b.Property(x => x.ExpireDate).HasColumnType("date");

                b.HasOne(x => x.Store)
                 .WithMany(s => s.InventoryLots)
                 .HasForeignKey(x => x.StoreId)
                 .OnDelete(DeleteBehavior.Restrict);

                b.HasOne(x => x.Product)
                 .WithMany(p => p.InventoryLots)
                 .HasForeignKey(x => x.ProductId)
                 .OnDelete(DeleteBehavior.Restrict);

                b.HasOne(x => x.Supplier)
                 .WithMany(su => su.InventoryLots)
                 .HasForeignKey(x => x.SupplierId)
                 .OnDelete(DeleteBehavior.SetNull);

                b.HasIndex(x => x.ExpireDate).HasDatabaseName("IX_InventoryLots_ExpireDate");
                b.HasIndex(x => new { x.ProductId, x.ExpireDate }).HasDatabaseName("IX_InventoryLots_ProductId_ExpireDate");
            });

            modelBuilder.Entity<InventoryReservation>(b =>
            {
                b.ToTable("InventoryReservations", table =>
                {
                    table.HasCheckConstraint(
                        "CK_InventoryReservations_Status",
                        "\"Status\" BETWEEN 0 AND 5");
                });
                b.HasKey(x => x.InventoryReservationId);
                b.Property(x => x.ReservationNumber).HasMaxLength(40).IsRequired();
                b.Property(x => x.UserId).HasMaxLength(450);
                b.Property(x => x.CheckoutId).HasMaxLength(120);
                b.Property(x => x.ReleaseReason).HasMaxLength(200);
                b.Property(x => x.IdempotencyKey).HasMaxLength(160);
                b.Property(x => x.PayloadHash).HasMaxLength(64).IsRequired();
                b.Property(x => x.CreatedBy).HasMaxLength(450);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.Property(x => x.Status).HasConversion<int>();
                b.Property(x => x.Version).IsRowVersion();

                b.HasIndex(x => x.ReservationNumber).IsUnique();
                b.HasIndex(x => new { x.UserId, x.IdempotencyKey })
                    .IsUnique()
                    .HasFilter("\"IdempotencyKey\" IS NOT NULL");
                b.HasIndex(x => new { x.Status, x.ExpiresAt });
                b.HasIndex(x => x.OrderId).IsUnique().HasFilter("\"OrderId\" IS NOT NULL");
                b.HasIndex(x => x.BasketId);
                b.HasIndex(x => x.CheckoutId);
                b.HasIndex(x => x.CreatedAt);

                b.HasMany(x => x.Items)
                 .WithOne(x => x.Reservation)
                 .HasForeignKey(x => x.InventoryReservationId)
                 .OnDelete(DeleteBehavior.Cascade);

                b.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                b.HasOne<CustomerOrder>()
                    .WithMany()
                    .HasForeignKey(x => x.OrderId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<InventoryReservationItem>(b =>
            {
                b.ToTable("InventoryReservationItems", table =>
                {
                    table.HasCheckConstraint("CK_InventoryReservationItems_Quantity_Positive", "\"Quantity\" > 0");
                    table.HasCheckConstraint(
                        "CK_InventoryReservationItems_Status",
                        "\"Status\" BETWEEN 0 AND 5");
                });
                b.HasKey(x => x.InventoryReservationItemId);
                b.Property(x => x.ProductSkuSnapshot).HasMaxLength(40).IsRequired();
                b.Property(x => x.ProductNameSnapshot).HasMaxLength(250).IsRequired();
                b.Property(x => x.Quantity).HasPrecision(18, 3);
                b.Property(x => x.Status).HasConversion<int>();
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => new { x.ProductId, x.Status });
                b.HasIndex(x => x.InventoryReservationId);

                b.HasOne(x => x.Product)
                 .WithMany()
                 .HasForeignKey(x => x.ProductId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<InventoryReservationAuditLog>(b =>
            {
                b.ToTable("InventoryReservationAuditLogs");
                b.HasKey(x => x.InventoryReservationAuditLogId);
                b.Property(x => x.Action).HasMaxLength(120).IsRequired();
                b.Property(x => x.PreviousStatus).HasMaxLength(40);
                b.Property(x => x.NewStatus).HasMaxLength(40);
                b.Property(x => x.UserId).HasMaxLength(450);
                b.Property(x => x.Reason).HasMaxLength(200);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => x.CreatedAt);
                b.HasIndex(x => x.InventoryReservationId);
                b.HasIndex(x => new { x.Action, x.CreatedAt });
            });

            modelBuilder.Entity<BasketCategory>(b =>
            {
                b.HasKey(x => x.BasketCategoryId);
                b.Property(x => x.Name).HasMaxLength(200)
                .IsRequired();
                b.Property(x => x.Description).HasMaxLength(1000);
                b.HasIndex(x => x.Name).IsUnique();
            });

            modelBuilder.Entity<ShoppingBasket>(b =>
            {
                b.HasKey(x => x.ShoppingBasketId);
                b.Property(x => x.Title).HasMaxLength(300).IsRequired();
                b.Property(x => x.Description).HasMaxLength(2000);
                b.HasOne(x => x.BasketCategory).WithMany(x => x.Baskets)
                .HasForeignKey(x => x.BasketCategoryId)
                .OnDelete(DeleteBehavior.Restrict);
                b.HasIndex(x => new { x.BasketCategoryId, x.IsPublished, x.IsActive });
                b.HasIndex(x => new { x.Tier, x.IsPublished, x.IsActive });
            });

            modelBuilder.Entity<ShoppingBasketItem>(b =>
            {
                b.HasKey(x => x.ShoppingBasketItemId);
                b.Property(x => x.Quantity).HasPrecision(18, 3);
                b.Property(x => x.Note).HasMaxLength(1000);
                b.HasOne(x => x.ShoppingBasket)
                .WithMany(x => x.Items)
                .HasForeignKey(x => x.ShoppingBasketId)
                .OnDelete(DeleteBehavior.Cascade);
                b.HasIndex(x => new { x.ShoppingBasketId, x.ProductId }).IsUnique();
            });

            modelBuilder.Entity<CustomerOrder>()
                .HasMany(x => x.Items)
                .WithOne(x => x.CustomerOrder)
                .HasForeignKey(x => x.CustomerOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CustomerOrderItem>()
                .HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CustomerOrderItem>(b =>
            {
                b.Property(x => x.UnitPrice).HasPrecision(18, 2);
                b.Property(x => x.TotalPrice).HasPrecision(18, 2);
                b.Property(x => x.OrderItemValue).HasPrecision(18, 2);
                b.Property(x => x.CodValue).HasPrecision(18, 2);
                b.Property(x => x.Count).HasPrecision(18, 3);
                b.Property(x => x.BaseUnitPrice).HasPrecision(18, 2);
                b.Property(x => x.EffectiveUnitPrice).HasPrecision(18, 2);
                b.Property(x => x.GrossAmount).HasPrecision(18, 2);
                b.Property(x => x.DiscountAmount).HasPrecision(18, 2);
                b.Property(x => x.TaxAmount).HasPrecision(18, 2);
                b.Property(x => x.NetAmount).HasPrecision(18, 2);
                b.Property(x => x.ProductNameSnapshot).HasMaxLength(250);
                b.Property(x => x.ProductSkuSnapshot).HasMaxLength(40);
                b.Property(x => x.Unit).HasMaxLength(40);
                b.Property(x => x.PriceSource).HasMaxLength(120);
            });

            modelBuilder.Entity<CustomerOrder>()
                .HasOne(x => x.DeliverySchedule)
                .WithOne()
                .HasForeignKey<OrderDeliverySchedule>(x => x.CustomerOrderId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CustomerOrder>(b =>
            {
                b.Property(x => x.Status).HasConversion<int>();
                b.Property(x => x.PaymentStatus).HasMaxLength(40);
                b.Property(x => x.PaymentTransactionId).HasMaxLength(160);
                b.Property(x => x.CancellationReason).HasMaxLength(500);
                b.Property(x => x.ManualReviewReason).HasMaxLength(500);
                b.Property(x => x.LastFulfillmentFailureCode).HasMaxLength(80);
                b.Property(x => x.LastFulfillmentFailureReason).HasMaxLength(500);
                b.Property(x => x.Latitude).HasPrecision(9, 6);
                b.Property(x => x.Longitude).HasPrecision(9, 6);
                b.Property(x => x.Currency).HasMaxLength(10).HasDefaultValue("IRR");
                b.Property(x => x.TotalAmount).HasPrecision(18, 2);
                b.Property(x => x.TotalValue).HasPrecision(18, 2);
                b.Property(x => x.ItemsGrossAmount).HasPrecision(18, 2);
                b.Property(x => x.ItemDiscountAmount).HasPrecision(18, 2);
                b.Property(x => x.OrderDiscountAmount).HasPrecision(18, 2);
                b.Property(x => x.SubtotalAmount).HasPrecision(18, 2);
                b.Property(x => x.DeliveryFee).HasPrecision(18, 2).HasDefaultValue(0m);
                b.Property(x => x.DeliveryDiscountAmount).HasPrecision(18, 2);
                b.Property(x => x.ServiceFee).HasPrecision(18, 2);
                b.Property(x => x.TaxAmount).HasPrecision(18, 2);
                b.Property(x => x.RoundingAdjustment).HasPrecision(18, 2);
                b.Property(x => x.GrandTotal).HasPrecision(18, 2);
                b.Property(x => x.AppliedCouponCode).HasMaxLength(120);
                b.Property(x => x.PricingConfigurationHash).HasMaxLength(64);
                b.Property(x => x.PricingResultHash).HasMaxLength(64);
                b.Property(x => x.ServiceAreaMinimumOrderAmount).HasPrecision(18, 2);
                b.Property(x => x.ServiceAreaEvaluatedLatitude).HasPrecision(9, 6);
                b.Property(x => x.ServiceAreaEvaluatedLongitude).HasPrecision(9, 6);
                b.Property(x => x.ServiceAreaName).HasMaxLength(200);
                b.HasIndex(x => x.Status);
                b.HasIndex(x => x.ExpiresAtUtc);
                b.HasIndex(x => x.PaymentTransactionId);
                b.HasIndex(x => x.ServiceAreaId);
                b.HasIndex(x => x.PricingQuoteId).IsUnique().HasFilter("\"PricingQuoteId\" IS NOT NULL");
                b.HasIndex(x => new { x.UserId, x.CreatedAt, x.CustomerOrderId })
                    .IsDescending(false, true, true)
                    .HasDatabaseName("IX_CustomerOrders_User_CreatedAt_Id");
                b.HasIndex(x => new { x.CreatedAt, x.CustomerOrderId })
                    .IsDescending(true, true)
                    .HasDatabaseName("IX_CustomerOrders_CreatedAt_Id");

                b.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                b.HasMany(x => x.StatusHistory)
                    .WithOne(x => x.Order)
                    .HasForeignKey(x => x.OrderId)
                    .OnDelete(DeleteBehavior.Restrict);

                b.HasMany(x => x.Refunds)
                    .WithOne(x => x.Order)
                    .HasForeignKey(x => x.OrderId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PricingRuleSet>(b =>
            {
                b.ToTable("PricingRuleSets");
                b.HasKey(x => x.PricingRuleSetId);
                b.Property(x => x.Status).HasMaxLength(40).IsRequired();
                b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
                b.Property(x => x.RoundingPolicyCode).HasMaxLength(80).IsRequired();
                b.Property(x => x.TaxPolicyCode).HasMaxLength(80).IsRequired();
                b.Property(x => x.ServiceFeePolicyCode).HasMaxLength(80).IsRequired();
                b.Property(x => x.DiscountPolicyCode).HasMaxLength(80).IsRequired();
                b.Property(x => x.ConfigurationHash).HasMaxLength(64).IsRequired();
                b.HasIndex(x => new { x.Status, x.Currency, x.Version });
                b.HasIndex(x => new { x.Currency, x.Version }).IsUnique();
            });

            modelBuilder.Entity<PricingQuote>(b =>
            {
                b.ToTable("PricingQuotes");
                b.HasKey(x => x.PricingQuoteId);
                b.Property(x => x.QuoteNumber).HasMaxLength(60).IsRequired();
                b.Property(x => x.CustomerId).HasMaxLength(450);
                b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
                b.Property(x => x.Status).HasMaxLength(40).IsRequired();
                b.Property(x => x.ConfigurationHash).HasMaxLength(64).IsRequired();
                b.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
                b.Property(x => x.ResultHash).HasMaxLength(64).IsRequired();
                b.Property(x => x.RoundingPolicyCode).HasMaxLength(80).IsRequired();
                b.Property(x => x.ServiceAreaName).HasMaxLength(200);
                b.Property(x => x.AppliedCouponCode).HasMaxLength(120);
                b.Property(x => x.ApproximationReasonsJson).HasColumnType("text");
                b.Property(x => x.ItemsGrossAmount).HasPrecision(18, 2);
                b.Property(x => x.ItemDiscountAmount).HasPrecision(18, 2);
                b.Property(x => x.OrderDiscountAmount).HasPrecision(18, 2);
                b.Property(x => x.SubtotalAmount).HasPrecision(18, 2);
                b.Property(x => x.DeliveryFee).HasPrecision(18, 2);
                b.Property(x => x.DeliveryDiscountAmount).HasPrecision(18, 2);
                b.Property(x => x.ServiceFee).HasPrecision(18, 2);
                b.Property(x => x.TaxAmount).HasPrecision(18, 2);
                b.Property(x => x.RoundingAdjustment).HasPrecision(18, 2);
                b.Property(x => x.GrandTotal).HasPrecision(18, 2);
                b.Property(x => x.ServiceAreaMinimumOrderAmount).HasPrecision(18, 2);
                b.HasIndex(x => x.QuoteNumber).IsUnique();
                b.HasIndex(x => x.CustomerOrderId).IsUnique().HasFilter("\"CustomerOrderId\" IS NOT NULL");
                b.HasIndex(x => new { x.CustomerId, x.ShoppingBasketId, x.Status });
                b.HasIndex(x => new { x.Status, x.ValidUntilUtc });
                b.HasIndex(x => x.ValidUntilUtc);
                b.HasMany(x => x.Lines).WithOne(x => x.Quote).HasForeignKey(x => x.PricingQuoteId).OnDelete(DeleteBehavior.Cascade);
                b.HasMany(x => x.Adjustments).WithOne(x => x.Quote).HasForeignKey(x => x.PricingQuoteId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PricingQuoteLine>(b =>
            {
                b.ToTable("PricingQuoteLines");
                b.HasKey(x => x.PricingQuoteLineId);
                b.Property(x => x.ProductNameSnapshot).HasMaxLength(250).IsRequired();
                b.Property(x => x.ProductSkuSnapshot).HasMaxLength(40).IsRequired();
                b.Property(x => x.Quantity).HasPrecision(18, 3);
                b.Property(x => x.Unit).HasMaxLength(40);
                b.Property(x => x.BaseUnitPrice).HasPrecision(18, 2);
                b.Property(x => x.EffectiveUnitPrice).HasPrecision(18, 2);
                b.Property(x => x.GrossAmount).HasPrecision(18, 2);
                b.Property(x => x.DiscountAmount).HasPrecision(18, 2);
                b.Property(x => x.TaxAmount).HasPrecision(18, 2);
                b.Property(x => x.NetAmount).HasPrecision(18, 2);
                b.Property(x => x.UnitPriceSource).HasMaxLength(120).IsRequired();
                b.HasIndex(x => new { x.PricingQuoteId, x.ProductId });
            });

            modelBuilder.Entity<PricingQuoteAdjustment>(b =>
            {
                b.ToTable("PricingQuoteAdjustments");
                b.HasKey(x => x.PricingQuoteAdjustmentId);
                b.Property(x => x.Type).HasMaxLength(40).IsRequired();
                b.Property(x => x.Scope).HasMaxLength(40).IsRequired();
                b.Property(x => x.SourceId).HasMaxLength(120);
                b.Property(x => x.Code).HasMaxLength(120);
                b.Property(x => x.Description).HasMaxLength(500).IsRequired();
                b.Property(x => x.Amount).HasPrecision(18, 2);
                b.Property(x => x.RuleVersion).HasMaxLength(40).IsRequired();
                b.HasIndex(x => new { x.PricingQuoteId, x.Type });
            });

            modelBuilder.Entity<PricingDiscrepancyAudit>(b =>
            {
                b.ToTable("PricingDiscrepancyAudits");
                b.HasKey(x => x.PricingDiscrepancyAuditId);
                b.Property(x => x.PreviewAmount).HasPrecision(18, 2);
                b.Property(x => x.FinalAmount).HasPrecision(18, 2);
                b.Property(x => x.DifferenceAmount).HasPrecision(18, 2);
                b.Property(x => x.DifferencePercentage).HasPrecision(18, 4);
                b.Property(x => x.ReasonCode).HasMaxLength(80).IsRequired();
                b.Property(x => x.CorrelationId).HasMaxLength(160);
                b.HasIndex(x => x.PricingQuoteId);
                b.HasIndex(x => x.CustomerOrderId);
                b.HasIndex(x => x.FinalizedAtUtc);
            });

            modelBuilder.Entity<OrderStatusHistory>(b =>
            {
                b.ToTable("OrderStatusHistories");
                b.HasKey(x => x.OrderStatusHistoryId);
                b.Property(x => x.FromStatus).HasConversion<int>();
                b.Property(x => x.ToStatus).HasConversion<int>();
                b.Property(x => x.Trigger).HasConversion<int>();
                b.Property(x => x.ActorType).HasConversion<int>();
                b.Property(x => x.ActorUserId).HasMaxLength(450);
                b.Property(x => x.Reason).HasMaxLength(500);
                b.Property(x => x.IdempotencyKey).HasMaxLength(160);
                b.Property(x => x.CorrelationId).HasMaxLength(160);
                b.Property(x => x.ExternalReference).HasMaxLength(160);
                b.Property(x => x.PaymentStatusBefore).HasMaxLength(40);
                b.Property(x => x.PaymentStatusAfter).HasMaxLength(40);
                b.Property(x => x.FulfillmentStatusBefore).HasMaxLength(80);
                b.Property(x => x.FulfillmentStatusAfter).HasMaxLength(80);
                b.Property(x => x.RefundStatusBefore).HasMaxLength(40);
                b.Property(x => x.RefundStatusAfter).HasMaxLength(40);
                b.Property(x => x.IpAddress).HasMaxLength(80);
                b.Property(x => x.FailureCode).HasMaxLength(80);
                b.Property(x => x.CreatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => new { x.OrderId, x.CreatedAtUtc });
                b.HasIndex(x => new { x.OrderId, x.StateVersion }).IsUnique();
                b.HasIndex(x => new { x.OrderId, x.IdempotencyKey })
                    .IsUnique()
                    .HasFilter("\"IdempotencyKey\" IS NOT NULL");
                b.HasIndex(x => x.CorrelationId);
                b.HasIndex(x => x.ExternalReference);
            });

            modelBuilder.Entity<OrderRefund>(b =>
            {
                b.ToTable("OrderRefunds", table =>
                {
                    table.HasCheckConstraint(
                        "CK_OrderRefunds_Amount_Positive",
                        "\"Amount\" > 0");
                    table.HasCheckConstraint(
                        "CK_OrderRefunds_Status_Range",
                        "\"Status\" BETWEEN 1 AND 5");
                    table.HasCheckConstraint(
                        "CK_OrderRefunds_Currency_Format",
                        "\"Currency\" ~ '^[A-Z]{3,10}$'");
                });
                b.HasKey(x => x.OrderRefundId);
                b.Property(x => x.Amount).HasPrecision(18, 2);
                b.Property(x => x.Currency).HasMaxLength(10).HasDefaultValue("IRR");
                b.Property(x => x.Status).HasConversion<int>();
                b.Property(x => x.Reason).HasMaxLength(500);
                b.Property(x => x.ActorUserId).HasMaxLength(450);
                b.Property(x => x.IdempotencyKey).HasMaxLength(160);
                b.Property(x => x.CompletionIdempotencyKey).HasMaxLength(160);
                b.Property(x => x.ExternalReference).HasMaxLength(160);
                b.Property(x => x.FailureCode).HasMaxLength(80);
                b.Property(x => x.FailureReason).HasMaxLength(500);
                b.Property(x => x.CreatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => new { x.OrderId, x.Status });
                b.HasIndex(x => new { x.OrderId, x.IdempotencyKey })
                    .IsUnique()
                    .HasFilter("\"IdempotencyKey\" IS NOT NULL");
                b.HasIndex(x => x.ExternalReference);
                b.HasIndex(x => x.CompletionIdempotencyKey)
                    .IsUnique()
                    .HasFilter("\"CompletionIdempotencyKey\" IS NOT NULL");
                b.HasOne(x => x.PaymentTransaction)
                    .WithMany(x => x.Refunds)
                    .HasForeignKey(x => x.PaymentTransactionId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PaymentIntent>(b =>
            {
                b.ToTable("PaymentIntents", table =>
                {
                    table.HasCheckConstraint(
                        "CK_PaymentIntents_Amount_Positive",
                        "\"Amount\" > 0");
                    table.HasCheckConstraint(
                        "CK_PaymentIntents_Status_Range",
                        "\"Status\" BETWEEN 1 AND 5");
                    table.HasCheckConstraint(
                        "CK_PaymentIntents_Currency_Format",
                        "\"Currency\" ~ '^[A-Z]{3,10}$'");
                });
                b.HasKey(x => x.PaymentIntentId);
                b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
                b.Property(x => x.Method).HasMaxLength(40).IsRequired();
                b.Property(x => x.Amount).HasPrecision(18, 2);
                b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
                b.Property(x => x.Status).HasConversion<int>();
                b.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
                b.Property(x => x.CorrelationId).HasMaxLength(160);
                b.Property(x => x.FailureCode).HasMaxLength(80);
                b.Property(x => x.Version).IsRowVersion();
                b.HasIndex(x => x.OrderId).IsUnique();
                b.HasIndex(x => x.IdempotencyKey).IsUnique();
                b.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
                b.HasIndex(x => new { x.Status, x.CreatedAtUtc });
                b.HasOne(x => x.Order)
                    .WithOne()
                    .HasForeignKey<PaymentIntent>(x => x.OrderId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PaymentAttempt>(b =>
            {
                b.ToTable("PaymentAttempts", table =>
                {
                    table.HasCheckConstraint(
                        "CK_PaymentAttempts_Amount_Positive",
                        "\"Amount\" > 0");
                    table.HasCheckConstraint(
                        "CK_PaymentAttempts_AttemptNumber_Positive",
                        "\"AttemptNumber\" > 0");
                    table.HasCheckConstraint(
                        "CK_PaymentAttempts_Status_Range",
                        "\"Status\" BETWEEN 1 AND 4");
                    table.HasCheckConstraint(
                        "CK_PaymentAttempts_Currency_Format",
                        "\"Currency\" ~ '^[A-Z]{3,10}$'");
                });
                b.HasKey(x => x.PaymentAttemptId);
                b.Property(x => x.Provider).HasMaxLength(80).IsRequired();
                b.Property(x => x.ProviderAttemptReference).HasMaxLength(160).IsRequired();
                b.Property(x => x.Status).HasConversion<int>();
                b.Property(x => x.Amount).HasPrecision(18, 2);
                b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
                b.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
                b.Property(x => x.CorrelationId).HasMaxLength(160);
                b.Property(x => x.FailureCode).HasMaxLength(80);
                b.Property(x => x.Version).IsRowVersion();
                b.HasIndex(x => new { x.PaymentIntentId, x.AttemptNumber }).IsUnique();
                b.HasIndex(x => x.IdempotencyKey).IsUnique();
                b.HasIndex(x => new { x.Provider, x.ProviderAttemptReference }).IsUnique();
                b.HasIndex(x => new { x.Status, x.CreatedAtUtc });
                b.HasOne(x => x.PaymentIntent)
                    .WithMany(x => x.Attempts)
                    .HasForeignKey(x => x.PaymentIntentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PaymentTransaction>(b =>
            {
                b.ToTable("PaymentTransactions", table =>
                {
                    table.HasCheckConstraint(
                        "CK_PaymentTransactions_Amount_Positive",
                        "\"Amount\" > 0");
                    table.HasCheckConstraint(
                        "CK_PaymentTransactions_RefundedAmount_Range",
                        "\"RefundedAmount\" >= 0 AND \"RefundedAmount\" <= \"Amount\"");
                    table.HasCheckConstraint(
                        "CK_PaymentTransactions_EffectiveRefundAmount_Range",
                        "\"EffectiveRefundAmount\" >= \"RefundedAmount\" AND \"EffectiveRefundAmount\" <= \"Amount\"");
                    table.HasCheckConstraint(
                        "CK_PaymentTransactions_RefundStatus_Coherent",
                        "(\"Status\" = 4 AND \"RefundedAmount\" > 0 AND \"RefundedAmount\" < \"Amount\") OR " +
                        "(\"Status\" = 5 AND \"RefundedAmount\" = \"Amount\") OR " +
                        "(\"Status\" NOT IN (4, 5) AND \"RefundedAmount\" = 0)");
                    table.HasCheckConstraint(
                        "CK_PaymentTransactions_Status_Range",
                        "\"Status\" BETWEEN 1 AND 5");
                    table.HasCheckConstraint(
                        "CK_PaymentTransactions_Currency_Format",
                        "\"Currency\" ~ '^[A-Z]{3,10}$'");
                });
                b.HasKey(x => x.PaymentTransactionId);
                b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
                b.Property(x => x.WalletId).HasMaxLength(450).IsRequired();
                b.Property(x => x.Method).HasMaxLength(40).IsRequired();
                b.Property(x => x.Status).HasConversion<int>();
                b.Property(x => x.Amount).HasPrecision(18, 2);
                b.Property(x => x.EffectiveRefundAmount).HasPrecision(18, 2);
                b.Property(x => x.RefundedAmount).HasPrecision(18, 2);
                b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
                b.Property(x => x.IdempotencyKey).HasMaxLength(160).IsRequired();
                b.Property(x => x.ProviderReference).HasMaxLength(160).IsRequired();
                b.Property(x => x.CorrelationId).HasMaxLength(160);
                b.Property(x => x.FailureCode).HasMaxLength(80);
                b.Property(x => x.Version).IsRowVersion();
                b.HasIndex(x => x.OrderId).IsUnique();
                b.HasIndex(x => x.PaymentIntentId).IsUnique();
                b.HasIndex(x => x.PaymentAttemptId).IsUnique();
                b.HasIndex(x => x.IdempotencyKey).IsUnique();
                b.HasIndex(x => x.ProviderReference).IsUnique();
                b.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
                b.HasIndex(x => new { x.Status, x.CreatedAtUtc });
                b.HasOne(x => x.Order)
                    .WithMany()
                    .HasForeignKey(x => x.OrderId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(x => x.Wallet)
                    .WithMany()
                    .HasForeignKey(x => x.WalletId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(x => x.PaymentIntent)
                    .WithOne(x => x.Transaction)
                    .HasForeignKey<PaymentTransaction>(x => x.PaymentIntentId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(x => x.PaymentAttempt)
                    .WithOne(x => x.Transaction)
                    .HasForeignKey<PaymentTransaction>(x => x.PaymentAttemptId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<WalletLedgerEntry>(b =>
            {
                b.ToTable("WalletLedgerEntries", table =>
                {
                    table.HasCheckConstraint(
                        "CK_WalletLedgerEntries_Amount_Positive",
                        "\"Amount\" > 0");
                    table.HasCheckConstraint(
                        "CK_WalletLedgerEntries_Balance_NonNegative",
                        "\"BalanceAfter\" >= 0");
                    table.HasCheckConstraint(
                        "CK_WalletLedgerEntries_Direction_Range",
                        "\"Direction\" IN (1, 2)");
                    table.HasCheckConstraint(
                        "CK_WalletLedgerEntries_Currency_Format",
                        "\"Currency\" ~ '^[A-Z]{3,10}$'");
                });
                b.HasKey(x => x.WalletLedgerEntryId);
                b.Property(x => x.WalletId).HasMaxLength(450).IsRequired();
                b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
                b.Property(x => x.Direction).HasConversion<int>();
                b.Property(x => x.Amount).HasPrecision(18, 2);
                b.Property(x => x.BalanceAfter).HasPrecision(18, 2);
                b.Property(x => x.Currency).HasMaxLength(10).IsRequired();
                b.Property(x => x.EntryType).HasMaxLength(80).IsRequired();
                b.Property(x => x.ReferenceType).HasMaxLength(80).IsRequired();
                b.Property(x => x.ReferenceId).HasMaxLength(160).IsRequired();
                b.Property(x => x.IdempotencyKey).HasMaxLength(200).IsRequired();
                b.Property(x => x.CorrelationId).HasMaxLength(160);
                b.HasIndex(x => x.IdempotencyKey).IsUnique();
                b.HasIndex(x => new { x.WalletId, x.WalletLedgerEntryId });
                b.HasIndex(x => new { x.UserId, x.WalletLedgerEntryId });
                b.HasIndex(x => x.PaymentTransactionId);
                b.HasIndex(x => x.OrderRefundId);
                b.HasIndex(x => x.PaymentTransactionId)
                    .IsUnique()
                    .HasFilter("\"Direction\" = 1")
                    .HasDatabaseName("UX_WalletLedgerEntries_PaymentDebit");
                b.HasIndex(x => x.OrderRefundId)
                    .IsUnique()
                    .HasFilter("\"OrderRefundId\" IS NOT NULL")
                    .HasDatabaseName("UX_WalletLedgerEntries_RefundCredit");
                b.HasOne(x => x.Wallet)
                    .WithMany()
                    .HasForeignKey(x => x.WalletId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne<ApplicationUser>()
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(x => x.PaymentTransaction)
                    .WithMany()
                    .HasForeignKey(x => x.PaymentTransactionId)
                    .OnDelete(DeleteBehavior.Restrict);
                b.HasOne(x => x.OrderRefund)
                    .WithMany()
                    .HasForeignKey(x => x.OrderRefundId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<AuthSession>(b =>
            {
                b.ToTable("AuthSessions", table =>
                {
                    table.HasCheckConstraint(
                        "CK_AuthSessions_Expiry_After_Creation",
                        "\"ExpiresAtUtc\" > \"CreatedAtUtc\"");
                    table.HasCheckConstraint(
                        "CK_AuthSessions_TokenVersion_Positive",
                        "\"TokenVersion\" > 0");
                    table.HasCheckConstraint(
                        "CK_AuthSessions_RefreshTokenHash_Format",
                        "\"RefreshTokenHash\" ~ '^[0-9a-f]{64}$'");
                });
                b.HasKey(x => x.AuthSessionId);
                b.Property(x => x.UserId).HasMaxLength(450).IsRequired();
                b.Property(x => x.RefreshTokenHash).HasMaxLength(64).IsRequired();
                b.Property(x => x.UserAgent).HasMaxLength(500);
                b.Property(x => x.IpAddress).HasMaxLength(80);
                b.Property(x => x.RevocationReason).HasMaxLength(200);
                b.Property(x => x.Version).IsRowVersion();
                b.HasIndex(x => x.RefreshTokenHash).IsUnique();
                b.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
                b.HasIndex(x => new { x.FamilyId, x.TokenVersion }).IsUnique();
                b.HasOne(x => x.User)
                    .WithMany()
                    .HasForeignKey(x => x.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
                b.HasOne<AuthSession>()
                    .WithMany()
                    .HasForeignKey(x => x.ReplacedBySessionId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<OutboxMessage>(b =>
            {
                b.ToTable("OutboxMessages", table =>
                {
                    table.HasCheckConstraint(
                        "CK_OutboxMessages_EventIdentity",
                        "length(btrim(\"EventType\")) > 0 AND \"SchemaVersion\" > 0");
                    table.HasCheckConstraint(
                        "CK_OutboxMessages_Attempts",
                        "\"AttemptCount\" >= 0 AND \"MaxAttempts\" > 0 AND \"AttemptCount\" <= \"MaxAttempts\"");
                    table.HasCheckConstraint(
                        "CK_OutboxMessages_Status_Range",
                        "\"Status\" BETWEEN 0 AND 5");
                    table.HasCheckConstraint(
                        "CK_OutboxMessages_State_Coherence",
                        """
                        ("Status" <> 1 OR ("LockedBy" IS NOT NULL AND "LockExpiresAtUtc" IS NOT NULL))
                        AND ("Status" <> 2 OR "PublishedAtUtc" IS NOT NULL)
                        AND ("Status" <> 4 OR "DeadLetteredAtUtc" IS NOT NULL)
                        """);
                });
                b.HasKey(x => x.Id);
                b.Property(x => x.EventType).HasMaxLength(200).IsRequired();
                b.Property(x => x.Producer).HasMaxLength(120).IsRequired();
                b.Property(x => x.AggregateType).HasMaxLength(120).IsRequired();
                b.Property(x => x.AggregateId).HasMaxLength(160).IsRequired();
                b.Property(x => x.Destination).HasMaxLength(160).IsRequired();
                b.Property(x => x.PayloadJson).HasColumnType("jsonb").IsRequired();
                b.Property(x => x.HeadersJson).HasColumnType("jsonb");
                b.Property(x => x.ContentType).HasMaxLength(80).IsRequired();
                b.Property(x => x.Status).HasConversion<int>();
                b.Property(x => x.LastErrorCode).HasMaxLength(120);
                b.Property(x => x.LastErrorMessage).HasMaxLength(1000);
                b.Property(x => x.CorrelationId).HasMaxLength(160);
                b.Property(x => x.CausationId).HasMaxLength(160);
                b.Property(x => x.IdempotencyKey).HasMaxLength(240);
                b.Property(x => x.TraceId).HasMaxLength(80);
                b.Property(x => x.LockedBy).HasMaxLength(160);
                b.HasIndex(x => x.EventId).IsUnique();
                b.HasIndex(x => x.IdempotencyKey).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
                b.HasIndex(x => new { x.Status, x.AvailableAtUtc, x.NextAttemptAtUtc, x.Priority, x.CreatedAtUtc });
                b.HasIndex(x => new { x.LockedBy, x.Status });
                b.HasIndex(x => x.CorrelationId);
                b.HasIndex(x => new { x.AggregateType, x.AggregateId });
            });

            modelBuilder.Entity<InboxMessage>(b =>
            {
                b.ToTable("InboxMessages", table =>
                {
                    table.HasCheckConstraint(
                        "CK_InboxMessages_EventIdentity",
                        "length(btrim(\"EventType\")) > 0 AND length(btrim(\"Consumer\")) > 0");
                });
                b.HasKey(x => x.Id);
                b.Property(x => x.EventType).HasMaxLength(200).IsRequired();
                b.Property(x => x.Consumer).HasMaxLength(160).IsRequired();
                b.Property(x => x.IdempotencyKey).HasMaxLength(240);
                b.Property(x => x.CorrelationId).HasMaxLength(160);
                b.HasIndex(x => new { x.EventId, x.Consumer }).IsUnique();
                b.HasIndex(x => x.IdempotencyKey);
                b.HasIndex(x => x.CorrelationId);
            });

            modelBuilder.Entity<OutboxAdminAuditLog>(b =>
            {
                b.ToTable("OutboxAdminAuditLogs");
                b.HasKey(x => x.OutboxAdminAuditLogId);
                b.Property(x => x.Action).HasMaxLength(80).IsRequired();
                b.Property(x => x.ActorUserId).HasMaxLength(450);
                b.Property(x => x.CorrelationId).HasMaxLength(160);
                b.Property(x => x.Reason).HasMaxLength(500);
                b.Property(x => x.MetadataJson).HasColumnType("jsonb");
                b.HasIndex(x => x.OutboxMessageId);
                b.HasIndex(x => x.CreatedAtUtc);
            });


            modelBuilder.Entity<Fee>(b =>
            {
                b.ToTable("Fees", table =>
                {
                    table.HasCheckConstraint(
                        "CK_Fees_SourceCardLastFour_Digits",
                        "\"SourceCardLastFour\" IS NULL OR \"SourceCardLastFour\" ~ '^[0-9]{4}$'");
                    table.HasCheckConstraint(
                        "CK_Fees_DestinationCardLastFour_Digits",
                        "\"DestinationCardLastFour\" IS NULL OR \"DestinationCardLastFour\" ~ '^[0-9]{4}$'");
                });
                b.Property(x => x.FeeAmount).HasPrecision(18, 2);
                b.Property(x => x.SourceCardLastFour).HasMaxLength(4);
                b.Property(x => x.DestinationCardLastFour).HasMaxLength(4);
                b.Property(x => x.TransactionId).HasMaxLength(160).IsRequired();
            });

            modelBuilder.Entity<Wallet>(b =>
            {
                b.ToTable("Wallets", table =>
                    table.HasCheckConstraint(
                        "CK_Wallets_Balance_NonNegative",
                        "\"Balance\" >= 0"));
                b.Property(x => x.Balance).HasPrecision(18, 2);
            });

            modelBuilder.Entity<DeliveryPlanningPolicy>(b =>
            {
                b.ToTable("DeliveryPlanningPolicies");
                b.HasKey(x => x.DeliveryPlanningPolicyId);
                b.Property(x => x.DefaultDeliveryTime);
                b.Property(x => x.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            });

            modelBuilder.Entity<DeliveryTimeWindow>(b =>
            {
                b.ToTable("DeliveryTimeWindows");
                b.HasKey(x => x.DeliveryTimeWindowId);
                b.Property(x => x.LabelFa).HasMaxLength(100).IsRequired();
                b.Property(x => x.LabelEn).HasMaxLength(100);
                b.Property(x => x.StartTime);
                b.Property(x => x.EndTime);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => x.SortOrder);
            });

            modelBuilder.Entity<DeliveryDaySlot>(b =>
            {
                b.ToTable("DeliveryDaySlots", table =>
                {
                    table.HasCheckConstraint(
                        "CK_DeliveryDaySlots_MaxCapacity_Positive",
                        "\"MaxCapacity\" > 0");
                    table.HasCheckConstraint(
                        "CK_DeliveryDaySlots_ReservedCount_Range",
                        "\"ReservedCount\" >= 0 AND \"ReservedCount\" <= \"MaxCapacity\"");
                });
                b.HasKey(x => x.DeliveryDaySlotId);
                b.Property(x => x.DeliveryDate).HasColumnType("date");
                b.Property(x => x.StartTime);
                b.Property(x => x.EndTime);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => new { x.DeliveryDate, x.StartTime, x.EndTime }).IsUnique();
                b.HasIndex(x => x.DeliveryDate);

                b.HasOne(x => x.DeliveryTimeWindow)
                 .WithMany()
                 .HasForeignKey(x => x.DeliveryTimeWindowId)
                 .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<DeliverySlotReservation>(b =>
            {
                b.ToTable("DeliverySlotReservations", table =>
                {
                    table.HasCheckConstraint(
                        "CK_DeliverySlotReservations_Status_Range",
                        "\"Status\" BETWEEN 1 AND 4");
                });
                b.HasKey(x => x.DeliverySlotReservationId);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => new { x.Status, x.HoldExpiresAt });
                b.HasIndex(x => x.DeliveryDaySlotId);
                b.HasIndex(x => new { x.CustomerOrderId, x.DeliveryDaySlotId })
                    .IsUnique()
                    .HasFilter("\"CustomerOrderId\" IS NOT NULL AND \"Status\" IN (1, 2)")
                    .HasDatabaseName("UX_DeliverySlotReservations_Active_Order_Slot");

                b.HasOne(x => x.DeliveryDaySlot)
                 .WithMany(x => x.Reservations)
                 .HasForeignKey(x => x.DeliveryDaySlotId)
                 .OnDelete(DeleteBehavior.Restrict);

                b.HasOne<CustomerOrder>()
                 .WithMany()
                 .HasForeignKey(x => x.CustomerOrderId)
                 .OnDelete(DeleteBehavior.Restrict);

                b.HasOne<OrderDeliveryScheduleItem>()
                 .WithMany()
                 .HasForeignKey(x => x.OrderDeliveryScheduleItemId)
                 .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<OrderDeliverySchedule>(b =>
            {
                b.ToTable("OrderDeliverySchedules");
                b.HasKey(x => x.OrderDeliveryScheduleId);
                b.Property(x => x.StartDate).HasColumnType("date");
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => x.CustomerOrderId).IsUnique();

                b.HasMany(x => x.Items)
                 .WithOne(x => x.OrderDeliverySchedule)
                 .HasForeignKey(x => x.OrderDeliveryScheduleId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<OrderDeliveryScheduleItem>(b =>
            {
                b.ToTable("OrderDeliveryScheduleItems");
                b.HasKey(x => x.OrderDeliveryScheduleItemId);
                b.Property(x => x.DeliveryDate).HasColumnType("date");
                b.Property(x => x.StartTime);
                b.Property(x => x.EndTime);

                b.HasOne(x => x.DeliveryDaySlot)
                 .WithMany()
                 .HasForeignKey(x => x.DeliveryDaySlotId)
                 .OnDelete(DeleteBehavior.Restrict);

                b.HasOne(x => x.DeliverySlotReservation)
                 .WithMany()
                 .HasForeignKey(x => x.DeliverySlotReservationId)
                 .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<DeliveryBlackoutDate>(b =>
            {
                b.ToTable("DeliveryBlackoutDates");
                b.HasKey(x => x.DeliveryBlackoutDateId);
                b.Property(x => x.Date).HasColumnType("date");
                b.Property(x => x.Title).HasMaxLength(200).IsRequired();
                b.Property(x => x.Description).HasMaxLength(1000);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => x.Date);
            });

            modelBuilder.Entity<DeliveryAuditLog>(b =>
            {
                b.ToTable("DeliveryAuditLogs");
                b.HasKey(x => x.DeliveryAuditLogId);
                b.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
                b.Property(x => x.UserId).HasMaxLength(450);
                b.Property(x => x.UserEmail).HasMaxLength(256);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => x.CreatedAt);
                b.HasIndex(x => new { x.EntityType, x.EntityId });
            });

            modelBuilder.Entity<ServiceArea>(b =>
            {
                b.ToTable("ServiceAreas");
                b.HasKey(x => x.ServiceAreaId);
                b.Property(x => x.Name).HasMaxLength(200).IsRequired();
                b.Property(x => x.Code).HasMaxLength(80).IsRequired();
                b.Property(x => x.Description).HasMaxLength(1000);
                b.Property(x => x.Geometry).HasColumnType("geometry(Geometry,4326)").IsRequired();
                b.Property(x => x.DeliveryFee).HasPrecision(18, 2);
                b.Property(x => x.MinimumOrderAmount).HasPrecision(18, 2);
                b.Property(x => x.Currency).HasMaxLength(10).HasDefaultValue("IRR");
                b.Property(x => x.DisplayColor).HasMaxLength(20).IsRequired();
                b.Property(x => x.BorderColor).HasMaxLength(20);
                b.Property(x => x.TimeZoneId).HasMaxLength(80).HasDefaultValue("Asia/Tehran");
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.Property(x => x.Version).IsRowVersion();
                b.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
                b.HasIndex(x => new { x.IsActive, x.Priority });
                b.HasIndex(x => x.Geometry).HasMethod("GIST").HasDatabaseName("IX_ServiceAreas_Geometry_Gist");
            });

            modelBuilder.Entity<ServiceAreaOperatingHour>(b =>
            {
                b.ToTable("ServiceAreaOperatingHours");
                b.HasKey(x => x.ServiceAreaOperatingHourId);
                b.Property(x => x.DayOfWeek).HasConversion<int>();
                b.HasIndex(x => new { x.ServiceAreaId, x.DayOfWeek, x.SortOrder });
                b.HasOne(x => x.ServiceArea)
                    .WithMany(x => x.OperatingHours)
                    .HasForeignKey(x => x.ServiceAreaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ServiceAreaExceptionDate>(b =>
            {
                b.ToTable("ServiceAreaExceptionDates");
                b.HasKey(x => x.ServiceAreaExceptionDateId);
                b.Property(x => x.Date).HasColumnType("date");
                b.Property(x => x.Reason).HasMaxLength(300);
                b.HasIndex(x => new { x.ServiceAreaId, x.Date }).IsUnique();
                b.HasOne(x => x.ServiceArea)
                    .WithMany(x => x.ExceptionDates)
                    .HasForeignKey(x => x.ServiceAreaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ServiceAreaH3Cell>(b =>
            {
                b.ToTable("ServiceAreaH3Cells");
                b.HasKey(x => x.ServiceAreaH3CellId);
                b.Property(x => x.H3Index).HasMaxLength(32).IsRequired();
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => new { x.ServiceAreaId, x.H3Index }).IsUnique();
                b.HasIndex(x => new { x.H3Index, x.Resolution });
                b.HasOne(x => x.ServiceArea)
                    .WithMany(x => x.H3Cells)
                    .HasForeignKey(x => x.ServiceAreaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ServiceAreaGeometryHistory>(b =>
            {
                b.ToTable("ServiceAreaGeometryHistories");
                b.HasKey(x => x.ServiceAreaGeometryHistoryId);
                b.Property(x => x.GeoJson).IsRequired();
                b.Property(x => x.CreatedByUserId).HasMaxLength(450);
                b.Property(x => x.Reason).HasMaxLength(300);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => new { x.ServiceAreaId, x.GeometryVersion }).IsUnique();
            });

            modelBuilder.Entity<ServiceAreaAuditLog>(b =>
            {
                b.ToTable("ServiceAreaAuditLogs");
                b.HasKey(x => x.ServiceAreaAuditLogId);
                b.Property(x => x.Action).HasMaxLength(120).IsRequired();
                b.Property(x => x.UserId).HasMaxLength(450);
                b.Property(x => x.UserEmail).HasMaxLength(256);
                b.Property(x => x.IpAddress).HasMaxLength(80);
                b.Property(x => x.CorrelationId).HasMaxLength(120);
                b.Property(x => x.Status).HasMaxLength(40);
                b.Property(x => x.Message).HasMaxLength(1000);
                b.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
                b.HasIndex(x => x.CreatedAt);
                b.HasIndex(x => new { x.ServiceAreaId, x.Action });
            });

            modelBuilder.Entity<ServiceAreaH3RebuildLog>(b =>
            {
                b.ToTable("ServiceAreaH3RebuildLogs");
                b.HasKey(x => x.ServiceAreaH3RebuildLogId);
                b.Property(x => x.Status).HasMaxLength(40).IsRequired();
                b.Property(x => x.ErrorMessage).HasMaxLength(1000);
                b.HasIndex(x => new { x.ServiceAreaId, x.GeometryVersion, x.Resolution, x.Status });
            });

            modelBuilder.Entity<InstalledModule>(b =>
            {
                b.ToTable("InstalledModules"); b.HasKey(x => x.Id);
                b.Property(x => x.ModuleKey).HasMaxLength(100).IsRequired();
                b.Property(x => x.Version).HasMaxLength(64).IsRequired();
                b.Property(x => x.ArtifactSha256).HasMaxLength(64).IsRequired();
                b.Property(x => x.Status).HasMaxLength(32).IsRequired();
                b.Property(x => x.ActiveInstallationAuthorizationId);
                b.HasIndex(x => x.ModuleKey).IsUnique();
            });
            modelBuilder.Entity<ModuleMigration>(b =>
            {
                b.ToTable("ModuleMigrations"); b.HasKey(x => x.Id);
                b.Property(x => x.MigrationId).HasMaxLength(160).IsRequired();
                b.Property(x => x.Status).HasMaxLength(32).IsRequired();
                b.HasIndex(x => new { x.InstalledModuleId, x.MigrationId }).IsUnique();
                b.HasOne<InstalledModule>().WithMany().HasForeignKey(x => x.InstalledModuleId).OnDelete(DeleteBehavior.Cascade);
            });
            modelBuilder.Entity<ModuleInstallationRequest>(b =>
            {
                b.ToTable("ModuleInstallationRequests"); b.HasKey(x => x.Id);
                b.Property(x => x.RequestId).HasMaxLength(120).IsRequired();
                b.Property(x => x.ModuleId).HasMaxLength(100).IsRequired();
                b.Property(x => x.Version).HasMaxLength(64).IsRequired();
                b.Property(x => x.ArtifactDigest).HasMaxLength(71).IsRequired();
                b.Property(x => x.ManifestDigest).HasMaxLength(71);
                b.Property(x => x.SigningKeyId).HasMaxLength(160);
                b.Property(x => x.State).HasMaxLength(32).IsRequired();
                b.Property(x => x.FailureCode).HasMaxLength(120);
                b.Property(x => x.FailureDetail).HasMaxLength(1000);
                b.HasIndex(x => x.RequestId).IsUnique();
                b.HasIndex(x => new { x.ModuleId, x.Revision });
            });
            modelBuilder.Entity<VerifiedModuleInstallationAuthorization>(b =>
            {
                b.ToTable("VerifiedModuleInstallationAuthorizations"); b.HasKey(x => x.Id);
                b.Property(x => x.RequestId).HasMaxLength(128).IsRequired();
                b.Property(x => x.ModuleId).HasMaxLength(80).IsRequired(); b.Property(x => x.Version).HasMaxLength(80).IsRequired();
                b.Property(x => x.ArtifactDigest).HasMaxLength(71).IsRequired(); b.Property(x => x.ManifestDigest).HasMaxLength(71).IsRequired();
                b.Property(x => x.VerifiedSignerSetJson).IsRequired(); b.Property(x => x.ProvenanceIdentityJson).IsRequired();
                b.Property(x => x.EffectiveCapabilitiesJson).IsRequired(); b.Property(x => x.RuntimeProfile).HasMaxLength(80).IsRequired();
                b.Property(x => x.DatabaseScope).HasMaxLength(80).IsRequired(); b.Property(x => x.NetworkPolicy).HasMaxLength(160).IsRequired();
                b.Property(x => x.ModuleCredentialHash).HasMaxLength(64); b.Property(x => x.RuntimeInstanceId).HasMaxLength(160);
                b.HasIndex(x => x.InstallationRequestId).IsUnique(); b.HasIndex(x => new { x.ModuleId, x.Revoked, x.ExpiresAt });
            });

        }

    }
}
