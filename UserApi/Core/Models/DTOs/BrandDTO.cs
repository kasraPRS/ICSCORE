using System.Collections.Generic;

namespace UserApi.Core.Models.DTOs
{
    public class BrandDTO
    {
        public int BrandId { get; set; }
        public int? Country { get; set; }
        public string Name { get; set; } = null!;
        public string Name_fa { get; set; } = null!;
        public bool IsPremium { get; set; }
    }
}
