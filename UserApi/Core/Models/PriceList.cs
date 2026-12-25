namespace UserApi.Core.Models
{
    public class PriceList
    {
        public int PriceListId { get; set; }
        public string Name { get; set; } = null!;     // Regular, VIP, Promo
        public string Currency { get; set; } = "IRR";
        public bool IsActive { get; set; } = true;
        public int Priority { get; set; }
        public int Version { get; set; } = 1;
        public DateTime? ValidFromUtc { get; set; }
        public DateTime? ValidToUtc { get; set; }
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAtUtc { get; set; }

        public ICollection<ProductPrice> ProductPrices { get; set; } = new List<ProductPrice>();
    }
}
