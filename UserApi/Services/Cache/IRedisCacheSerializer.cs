namespace UserApi.Services.Cache;

public interface IRedisCacheSerializer
{
    byte[] Serialize<T>(T value);
    T? Deserialize<T>(byte[] payload);
}
