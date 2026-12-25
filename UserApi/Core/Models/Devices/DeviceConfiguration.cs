namespace UserApi.Core.Models.Devices;

public sealed class DeviceConfiguration
{
    public Guid Id { get; set; }
    public Guid GatewayId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool Enabled { get; set; }
    public string SensorType => "ADXL345";
    public int SampleRateHz { get; set; }
    public double WindowSeconds { get; set; }
    public string Metric { get; set; } = "";
    public double WarningThreshold { get; set; }
    public double CriticalThreshold { get; set; }
    public string Unit => "m/s2";
}

public sealed class GatewayConfiguration
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public long Version { get; set; }
    public long PublishedVersion { get; set; }
    public DateTimeOffset PublishAfterUtc { get; set; }
}
