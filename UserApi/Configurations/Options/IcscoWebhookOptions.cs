using System.ComponentModel.DataAnnotations;

namespace UserApi.Configurations.Options;

public sealed class IcscoWebhookOptions
{
    public const string SectionName = "IcscoWebhook";

    public bool Enabled { get; set; }
    public string SigningSecret { get; set; } = "";

    [Range(60, 3600)]
    public int MaximumClockSkewSeconds { get; set; } = 300;
}
