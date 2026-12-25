using System.Collections.Generic;

namespace UserApi.Core.Models.DTOs
{
    public class CategoryTreeDto
    {
        public int CategoryId { get; set; }
        public int? ParentCategoryId { get; set; } = null;
        public string Name { get; set; } = null!;
        public string Name_fa { get; set; } = null!;
        public string IconName { get; set; } = null!;
        public string? Description { get; set; }
        public List<CategoryTreeDto> Children { get; set; } = new();
    }
}
