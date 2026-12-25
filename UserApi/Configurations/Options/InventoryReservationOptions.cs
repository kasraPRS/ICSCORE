namespace UserApi.Configurations.Options;

public sealed class InventoryReservationOptions
{
    public const string SectionName = "InventoryReservation";

    public bool Enabled { get; set; } = true;
    public int DefaultExpirationMinutes { get; set; } = 15;
    public string ExpirationJobCron { get; set; } = "*/1 * * * *";
    public int ExpirationBatchSize { get; set; } = 100;
    public int MaxRetryCount { get; set; } = 3;
}
