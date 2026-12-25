using System.ComponentModel.DataAnnotations;

namespace UserApi.Core.Models
{
    public class UserAddress
    {
        [Key]
        public int Id { get; set; }

        public string UserId { get; set; } = null!;
        public ApplicationUser User { get; set; } = null!;

        [MaxLength(100)]
        public string Title { get; set; } = "";

        [MaxLength(100)]
        public string ReceiverName { get; set; } = "";

        [MaxLength(100)]
        public string ReceiverLastName { get; set; } = "";

        [MaxLength(20)]
        public string ReceiverCellNumber { get; set; } = "";

        [MaxLength(500)]
        public string ReceiverAddress { get; set; } = "";

        [MaxLength(20)]
        public string? ReceiverPlate { get; set; }

        [MaxLength(20)]
        public string? ReceiverFloor { get; set; }

        [MaxLength(20)]
        public string? ReceiverUnit { get; set; }

        [MaxLength(20)]
        public string ReceiverZipCode { get; set; } = "";

        [MaxLength(50)]
        public string GeoNameId { get; set; } = "";

        public decimal Latitude { get; set; }

        public decimal Longitude { get; set; }

        public bool IsDefault { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
