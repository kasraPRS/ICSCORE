namespace UserApi.Core.Models
{
    public class Category
    {
        public int CategoryId { get; set; }
        public int? ParentCategoryId { get; set; }
        public string Name { get; set; } = null!;
        public string Name_fa { get; set; } = null!;
        public string? IconName { get; set; } = null;
        public string? Description { get; set; }
        public Category? ParentCategory { get; set; }
        public ICollection<Category> Children { get; set; } = new List<Category>();
        public ICollection<Product> Products { get; set; } = new List<Product>();
    }


    public class CreateCategoryDTO
    {
        public int CategoryId { get; set; }
        public int? ParentCategoryId { get; set; }
        public string Name { get; set; } = null!;
        public string Name_fa { get; set; } = null!;
        public string? IconName { get; set; } = null;

        public string? Description { get; set; }
    }
}
