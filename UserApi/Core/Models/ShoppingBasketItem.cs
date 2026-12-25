namespace UserApi.Core.Models
{
    public class ShoppingBasketItem
    {
        public int ShoppingBasketItemId { get; set; }
        public int ShoppingBasketId { get; set; }
        public ShoppingBasket ShoppingBasket { get; set; } = null!;
        public int ProductId { get; set; }
        public Product Product { get; set; } = null!;
        public decimal Quantity { get; set; }
        public int SortOrder { get; set; }
        public bool IsRequired { get; set; } = true;
        public bool AutoInclude { get; set; } = true;
        public long? MinAllowUnitPriceIRR { get; set; }
        public long? MaxAllowUnitPriceIRR { get;set; }
        public string? Note { get; set; }
        public long? MinAllowedUnitPriceIRR { get; internal set; }
        public long? MaxAllowedUnitPriceIRR { get; internal set; }
    }
}
