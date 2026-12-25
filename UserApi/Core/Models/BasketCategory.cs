namespace UserApi.Core.Models
{
    public class BasketCategory
    {
        public int BasketCategoryId { get; set; }
        public string Name { get; set; } = null!;
        public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
        public int SortOrder { get; set; }
        public ICollection<ShoppingBasket> Baskets { get; set; } = new List<ShoppingBasket>();

    }
}
