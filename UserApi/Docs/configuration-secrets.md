# Runtime secrets and configuration

Committed `appsettings*.json` files contain no credentials. Supply sensitive values through the deployment secret store, environment variables, or .NET User Secrets for local development.

## Required runtime variables

| Configuration key | Environment variable | Required when |
|---|---|---|
| `JwtConfig:Secret` | `JwtConfig__Secret` | Always; use at least 32 random bytes |
| `ConnectionStrings:DevConnection` | `ConnectionStrings__DevConnection` | API, migration, and seed processes |
| `ConnectionStrings:HangfireConnection` | `ConnectionStrings__HangfireConnection` | API and Hangfire workers |
| `CardSecurity:FingerprintKey` | `CardSecurity__FingerprintKey` | Always; use an independent key of at least 32 characters |
| `Redis:ConnectionString` | `Redis__ConnectionString` | Only when `Redis__Enabled=true` |
| `Redis:CoordinationConnectionString` | `Redis__CoordinationConnectionString` | When coordination uses a dedicated Redis service |
| `Redis:TlsCaCertificatePath` | `Redis__TlsCaCertificatePath` | When Redis TLS uses a private CA |
| `Fulfillment:Username` | `Fulfillment__Username` | When the real Fulfillment integration is enabled |
| `Fulfillment:Password` | `Fulfillment__Password` | When the real Fulfillment integration is enabled |
| `AdminSeed:AdminEmail` | `AdminSeed__AdminEmail` | Only for an explicit `--migrate-and-seed` run |
| `AdminSeed:AdminPassword` | `AdminSeed__AdminPassword` | Only for an explicit `--migrate-and-seed` run |
| `AdminSeed:OperatorEmail` | `AdminSeed__OperatorEmail` | Only for an explicit operator seed |
| `AdminSeed:OperatorPassword` | `AdminSeed__OperatorPassword` | Only for an explicit operator seed |

Do not put these values in shell history, CI logs, container images, Helm values committed to Git, or deployment manifests stored in the repository. Rotate any credential that was previously committed; removing it from the current tree does not erase it from Git history. Rewriting shared Git history is destructive and requires repository-owner coordination; do not delay revocation while waiting for a history rewrite.

For local development, prefer:

```bash
dotnet user-secrets set "JwtConfig:Secret" "<local-random-secret>" --project UserApi/UserApi.csproj
dotnet user-secrets set "ConnectionStrings:DevConnection" "<local-postgresql-connection>" --project UserApi/UserApi.csproj
dotnet user-secrets set "ConnectionStrings:HangfireConnection" "<local-hangfire-connection>" --project UserApi/UserApi.csproj
dotnet user-secrets set "CardSecurity:FingerprintKey" "<independent-local-random-key>" --project UserApi/UserApi.csproj
```

When Redis is enabled locally, also set `Redis:ConnectionString` through User Secrets. Production should source both Redis connection strings from its managed secret store, use named ACL users, and restrict access by workload identity.
