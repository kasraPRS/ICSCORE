# 09 Cache

Status: Conditionally Ready for abstraction; Not Ready for live Redis operations.

Tests added:

- `NullCacheService.GetOrSetAsync` always invokes factory.
- `RedisCacheService` serializes, deserializes, and removes values against fake `IDistributedCache`.

Remaining gaps:

- live Redis opt-in integration test
- health endpoint authorization
- timeout and unavailable Redis behavior
- malformed cached data
- TTL and stampede tests
- cache key isolation
- sensitive configuration exposure review
