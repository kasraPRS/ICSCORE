

namespace UserApi.Core.Models.DTOs
{
    public class SupplierDTO
    {
        public int SupplierId { get; set; }
        public string? name { get; set; }
        public string? name_fa { get; set; }
        public string? Phone { get; set; }
        public string? City { get; set; }
        public string? Address { get; set; }
        public bool IsImporter { get; set; }
    }
}