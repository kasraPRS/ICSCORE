using System.ComponentModel.DataAnnotations;

namespace UserApi.Configurations.Options;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    public bool Enabled { get; set; } = true;

    [Range(1, 500)]
    public int BatchSize { get; set; } = 50;

    [Range(5, 600)]
    public int LeaseSeconds { get; set; } = 60;

    [Range(1, 20)]
    public int MaxAttempts { get; set; } = 8;

    [Range(1, 1440)]
    public int RetentionDays { get; set; } = 30;

    public string DispatcherCron { get; set; } = "*/1 * * * *";
}
