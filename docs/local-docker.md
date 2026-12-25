# Run ICSCORE locally with Docker

Start Docker Desktop or Docker Engine with the Compose plugin. The startup script uses `openssl` to generate local credentials. Run these commands from the `icscore-webserver` directory.

```sh
./scripts/docker-up.sh
docker compose ps --all
curl --fail http://127.0.0.1:5224/health/ready
```

On first startup the script creates `.env` from `.env.example` and generates the database password, JWT signing secret, card fingerprint key, and password for the local admin. Keep the same `.env` when reusing the data volumes.

For manual setup, copy `.env.example` to `.env` and generate separate values for `ICSCORE_DB_PASSWORD`, `ICSCORE_JWT_SECRET`, and `ICSCORE_CARD_FINGERPRINT_KEY` with `openssl rand -hex 32`. Set `ICSCORE_ADMIN_PASSWORD` for the local admin, or leave `ICSCORE_ADMIN_EMAIL` empty to skip creating an admin. Run `docker compose up -d --build --wait`.

To rerun the seed job against a running Compose database, run `docker compose run --rm --no-deps migrate --seed`. Existing account passwords are preserved unless the corresponding `ICSCORE_RESET_ADMIN_PASSWORD` or `ICSCORE_RESET_OPERATOR_PASSWORD` setting is enabled.

Compose starts PostgreSQL 17 with PostGIS. The `migrate` service waits for PostgreSQL, applies EF migrations, seeds the default data, and exits. The API starts after migrations succeed. Docker builds the API and database images for the host architecture.

[Swagger](http://127.0.0.1:5224/swagger) is available on the default API port. Change `ICSCORE_API_PORT` in `.env` if needed. To sign in, use `POST /api/AuthManagement/login/email` with `ICSCORE_ADMIN_EMAIL` and `ICSCORE_ADMIN_PASSWORD` from `.env`. Enter `Bearer <token>` under **Authorize** to call `/api/admin/fleet/drivers`.

## Upgrade an existing Compose installation

The `icscore-local` project uses its own volumes and initializes PostgreSQL with database and role `icscore`. To carry existing data forward, stop writes to the previous installation, back up its database, and restore it into the new database as `icscore` before starting the API. For a single-owner local database, use `pg_dump --format=custom` and `pg_restore --no-owner --no-acl`. Start only PostgreSQL with `docker compose up -d --wait postgres` before restoring, then start the full stack so the `migrate` service upgrades the restored data. Keep the old volumes until the restored installation is verified.

Rename the existing `.env` keys to their `ICSCORE_` equivalents and carry forward the database password, JWT signing secret, and card fingerprint key. The default local admin address becomes `admin@icscore.local` and keeps its password when migrated from an existing database.

## HTTPS behind a reverse proxy

For a deployment that terminates TLS at a reverse proxy, set `ReverseProxy__TrustedAddress` to the immediate proxy IP address. The API accepts matching `X-Forwarded-For` and `X-Forwarded-Proto` headers from that address.

## Restart and diagnose

```sh
docker compose logs migrate
docker compose logs --tail=100 userapi
docker compose down
```

`docker compose down` keeps the PostgreSQL volume. To build updated code and apply pending migrations, run `docker compose up -d --build --wait` again.
