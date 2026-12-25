namespace UserApi.Core.Models
{
    public class Product
    {
        public int ProductId { get; set; }

        public string SKU { get; set; } = null!;
        public string NameFa { get; set; } = null!;
        public string? NameEn { get; set; }
        public string? Description { get; set; }

        public int CategoryId { get; set; }
        public int? BrandId { get; set; }
        public int UnitId { get; set; }

        public decimal? NetWeightValue { get; set; }
        public string? NetWeightUnit { get; set; } // "g", "kg", "ml"...

        public bool IsPerishable { get; set; }
        public int MinStockAlert { get; set; }
        public bool IsActive { get; set; } = true;
        public int? ShelfLifeDays { get; set; } // Applicable if
        public bool IsQuickExpire { get; set; } // Applicable if

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public Category Category { get; set; } = null!;
        public Brand? Brand { get; set; }
        public Unit Unit { get; set; } = null!;
        public string? FulfillmentProductCode { get; set; }
        public bool IsSyncedWithFulfillment { get; set; }
        public DateTime? FulfillmentSyncedAt { get; set; }

        public ICollection<ProductBarcode> Barcodes { get; set; } = new List<ProductBarcode>();
        public ICollection<ProductPrice> Prices { get; set; } = new List<ProductPrice>();
        public ICollection<InventoryLot> InventoryLots { get; set; } = new List<InventoryLot>();
    }
}
