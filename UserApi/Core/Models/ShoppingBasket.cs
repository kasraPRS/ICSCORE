using UserApi.Core.Models.Enums;

namespace UserApi.Core.Models
{
    public class ShoppingBasket
    {
        public int ShoppingBasketId { get; set; }
        public string Title { get; set; } = null!;
        public string? Description { get; set; }
        public int BasketCategoryId { get; set; }
        public BasketCategory BasketCategory { get; set; } = null!;
        public BasketTier Tier { get; set; }
        public int MinPersons { get; set; }
        public int MaxPersons { get; set; }
        public int? SuggestedPersons { get; set; }
        public bool IsDefault { get; set; }
        public bool IsPublished { get; set; }
        public bool IsActive { get; set; } = true;
        public long? MinTotalPriceIRR { get; set; }
        public long? MaxTotalPriceIRR { get; set; }
        public DateTime? PublishFrom { get; set; }
        public DateTime? PublishTo { get; set; }
        public DateTime CreatAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdateAt {  get; set; }
        public ICollection<ShoppingBasketItem> Items { get; set; } = new List<ShoppingBasketItem>();
        public DateTime UpdatedAt { get; internal set; }
        public bool IsQuickExpire { get; internal set; }
        public DateTime CreatedAt { get; internal set; }
    }
}
