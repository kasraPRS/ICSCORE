using System.ComponentModel.DataAnnotations;

namespace UserApi.Core.Models;

public class CardDetail
{
    [Key]
    public int Id { get; set; }

    [MaxLength(6)]
    public string Bin { get; set; } = "";

    [MaxLength(4)]
    public string LastFour { get; set; } = "";

    [MaxLength(64)]
    public string Fingerprint { get; set; } = "";

    public short FingerprintVersion { get; set; } = 1;

    [MaxLength(5)]
    public string ExpirationDate { get; set; } = "";

    public string UserId { get; set; } = null!;
    public ApplicationUser User { get; set; } = null!;

    public int BankId { get; set; }
    public Bank Bank { get; set; } = null!;
}
