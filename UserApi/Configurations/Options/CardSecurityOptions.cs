using System.ComponentModel.DataAnnotations;

namespace UserApi.Configurations.Options;

public sealed class CardSecurityOptions
{
    public const string SectionName = "CardSecurity";

    [MinLength(32)]
    public string FingerprintKey { get; init; } = "";
}
