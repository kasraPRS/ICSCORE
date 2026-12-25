using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using UserApi.Core.Models;

public class Contact
{
    [Key]
    public int Id { get; set; }


    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(11)]
    public string Phone { get; set; } = "";

    [MaxLength(100)]
    public string Mail { get; set; } = "";

    [MaxLength(6)]
    public string DestinationCardBin { get; set; } = "";

    [MaxLength(4)]
    public string DestinationCardLastFour { get; set; } = "";

    [MaxLength(64)]
    public string DestinationCardFingerprint { get; set; } = "";

    public short DestinationCardFingerprintVersion { get; set; } = 1;

    public string UserId { get; set; } = null!; // کلید خارجی به ApplicationUser
    public ApplicationUser User { get; set; } = null!; // Navigation Property

    // Navigation Property برای TransactionLogs
    //public ICollection<TransactionLog> TransactionLogs { get; set; } // ارتباط یک Contact با چند تراکنش
}
