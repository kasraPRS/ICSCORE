using Microsoft.AspNetCore.Identity;

namespace UserApi.Core.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? ReferralCode { get; set; }
        public ICollection<CardDetail> Cards { get; set; }
        public ICollection<Contact> Contacts { get; set; }
        public ICollection<UserAddress> Addresses { get; set; }
        public Wallet Wallet { get; set; }
        public string WalletId => Wallet?.Id;
    }
}
