# ICSCORE UserApi

## Local Docker setup

With Docker running, start PostgreSQL/PostGIS, migrations and the API from this directory.

```sh
./scripts/docker-up.sh
```

Open [Swagger](http://localhost:5224/swagger). See the [local Docker guide](docs/local-docker.md)
for configuration, login and health checks.

## ICSCO integration

ICSCORE is being migrated to consume the independently deployed ICSCO provider. The registered
`IIcscoProviderClient` exposes the fifteen ICSCO business-service resources over OAuth2 client credentials; it is
disabled until deployment injects its URL, credential and scopes.

Configuration and cutover guidance: [UserApi/Docs/icsco-provider-integration.md](UserApi/Docs/icsco-provider-integration.md).
