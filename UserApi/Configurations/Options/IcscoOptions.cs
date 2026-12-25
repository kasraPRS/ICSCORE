using System.ComponentModel.DataAnnotations;

namespace UserApi.Configurations.Options;

public sealed class IcscoOptions
{
    public const string SectionName = "Icsco";
    public bool Enabled { get; set; }
    [Url] public string BaseUrl { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string[] Scopes { get; set; } = [];
    [Range(1, 300)] public int RefreshBeforeExpirySeconds { get; set; } = 60;
}
