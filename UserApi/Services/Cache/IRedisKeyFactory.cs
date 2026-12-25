namespace UserApi.Services.Cache;

public interface IRedisKeyFactory
{
    string Qualify(string logicalKey);
    string Create(string module, string entity, string scope, string id, int version = 1);
    string HashScope(params object?[] values);
    string Fingerprint(string qualifiedKey);
}
