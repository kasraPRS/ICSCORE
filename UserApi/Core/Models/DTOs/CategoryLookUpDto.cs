namespace UserApi.Core.Models.DTOs
{
    public class CategoryLookUpDto
    {
        public List<CategoryTreeDto> Categories { get; set; } = new();
    }
}
