using System.ComponentModel.DataAnnotations;

namespace UserApi.Configurations.Options;

public class ServiceAreaOptions
{
    public const string SectionName = "ServiceArea";

    public bool H3Enabled { get; set; } = true;

    [Range(0, 15)]
    public int H3Resolution { get; set; } = 8;

    public bool H3FallbackToExactPolygon { get; set; } = true;

    [Range(4, 100_000)]
    public int MaxPolygonPoints { get; set; } = 10_000;

    [Range(512, 10_000_000)]
    public int MaxGeoJsonSizeBytes { get; set; } = 1_000_000;

    [Range(1, 86_400)]
    public int CacheTtlSeconds { get; set; } = 300;

    [Range(1, 10_000)]
    public int RebuildBatchSize { get; set; } = 100;

    [Range(0, 10)]
    public int RebuildRetryCount { get; set; } = 3;
}
