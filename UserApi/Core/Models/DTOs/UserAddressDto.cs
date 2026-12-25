using System.ComponentModel.DataAnnotations;

namespace UserApi.Core.Models.DTOs
{
    public class UserAddressDto
    {
        public int? Id { get; set; }

        [MaxLength(100)]
        public string Title { get; set; } = "";

        [Required]
        [MaxLength(100)]
        public string ReceiverName { get; set; } = "";

        [Required]
        [MaxLength(100)]
        public string ReceiverLastName { get; set; } = "";

        [Required]
        [MaxLength(20)]
        public string ReceiverCellNumber { get; set; } = "";

        [Required]
        [MaxLength(500)]
        public string ReceiverAddress { get; set; } = "";

        [MaxLength(20)]
        public string? ReceiverPlate { get; set; }

        [MaxLength(20)]
        public string? ReceiverFloor { get; set; }

        [MaxLength(20)]
        public string? ReceiverUnit { get; set; }

        [Required]
        [MaxLength(20)]
        public string ReceiverZipCode { get; set; } = "";

        [Required]
        [MaxLength(50)]
        public string GeoNameId { get; set; } = "";

        [Required]
        [Range(-90, 90)]
        public decimal Latitude { get; set; }

        [Required]
        [Range(-180, 180)]
        public decimal Longitude { get; set; }

        public bool IsDefault { get; set; }
    }
}
