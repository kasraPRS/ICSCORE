#!/bin/sh
set -eu

cd "$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)"

if [ ! -e .env ]; then
    umask 077
    env_template_output=$(mktemp .env.tmp.XXXXXX)
    trap 'rm -f "$env_template_output"' EXIT

    db_password=$(openssl rand -hex 24)
    jwt_secret=$(openssl rand -hex 32)
    card_key=$(openssl rand -hex 32)
    admin_password=$(openssl rand -hex 24)
    rabbitmq_password=$(openssl rand -hex 24)
    sed -e "s/^ICSCORE_DB_PASSWORD=$/ICSCORE_DB_PASSWORD=$db_password/" \
        -e "s/^ICSCORE_JWT_SECRET=$/ICSCORE_JWT_SECRET=$jwt_secret/" \
        -e "s/^ICSCORE_CARD_FINGERPRINT_KEY=$/ICSCORE_CARD_FINGERPRINT_KEY=$card_key/" \
        -e "s/^ICSCORE_ADMIN_PASSWORD=$/ICSCORE_ADMIN_PASSWORD=ICSCORE!1-$admin_password/" \
        -e "s/^RABBITMQ_PASSWORD=$/RABBITMQ_PASSWORD=$rabbitmq_password/" \
        .env.example > "$env_template_output"

    if ln "$env_template_output" .env 2>/dev/null; then
        printf '%s\n' 'Created .env with local credentials.'
    elif [ ! -f .env ]; then
        printf '%s\n' 'Could not create .env.' >&2
        exit 1
    fi

    rm -f "$env_template_output"
    trap - EXIT
fi

exec docker compose up -d --build --wait
