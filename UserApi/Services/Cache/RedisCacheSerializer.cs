using System.Text.Json;

namespace UserApi.Services.Cache;

public sealed class RedisCacheSerializer : IRedisCacheSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        MaxDepth = 64
    };

    public byte[] Serialize<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);

    public T? Deserialize<T>(byte[] payload) => JsonSerializer.Deserialize<T>(payload, Options);
}
