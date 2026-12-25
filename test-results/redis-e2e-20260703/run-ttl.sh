#!/usr/bin/env bash
set -u
base="http://localhost:5224"
token="$(python3 -c "import json;print(json.load(open('/tmp/login.json'))['token'])")"
out="test-results/redis-e2e-20260703/phase6-ttl.tsv"
printf 'endpoint\tkey\tconfigured_ttl\tforced_ttl\texists_after_wait\trecreated_ttl\thttp\n' > "$out"

while IFS='|' read -r name url auth pattern; do
  redis-cli FLUSHDB >/dev/null
  if [[ "$auth" == auth ]]; then
    curl -sS -H "Authorization: Bearer $token" -o /dev/null "$base$url"
  else
    curl -sS -o /dev/null "$base$url"
  fi
  key=$(redis-cli --scan --pattern "$pattern" | head -1)
  original=$(redis-cli TTL "$key")
  redis-cli EXPIRE "$key" 2 >/dev/null
  forced=$(redis-cli TTL "$key")
  sleep 3
  exists=$(redis-cli EXISTS "$key")
  if [[ "$auth" == auth ]]; then
    http=$(curl -sS -H "Authorization: Bearer $token" -o /dev/null -w '%{http_code}' "$base$url")
  else
    http=$(curl -sS -o /dev/null -w '%{http_code}' "$base$url")
  fi
  newkey=$(redis-cli --scan --pattern "$pattern" | head -1)
  recreated=$(redis-cli TTL "$newkey")
  printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\n' "$name" "$key" "$original" "$forced" "$exists" "$recreated" "$http" >> "$out"
done <<'EOF'
categories|/api/catalog/categories|public|rotinio:category:tree:v*
basket_list|/api/catalog/baskets|public|rotinio:baskets:list:v*
basket_detail|/api/catalog/baskets/1|public|rotinio:basket:1
product_list|/api/catalog/products|public|rotinio:products:list:v*
product_detail|/api/catalog/products/1|public|rotinio:product:1
admin_lookups|/api/admin/catalog/lookups|auth|rotinio:admin:catalog:lookups:v*
EOF
column -t -s $'\t' "$out"
