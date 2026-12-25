#!/usr/bin/env bash
set -u

base="http://localhost:5224"
log="test-results/redis-e2e-20260703/api-cache-debug.log"
out="test-results/redis-e2e-20260703/phase4-functional.tsv"
token="$(python3 -c "import json;print(json.load(open('/tmp/login.json'))['token'])")"

printf 'endpoint\trequest\thttp\tseconds\tbytes\tef_queries\tcache_miss\tcache_hit\tcache_set\tsha256\n' > "$out"

run_request() {
  local name="$1" url="$2" auth="$3" number="$4"
  local before after segment response metrics
  before=$(stat -f%z "$log")
  response="/tmp/redis-e2e-${name//[^a-zA-Z0-9]/_}-${number}.json"
  if [[ "$auth" == "auth" ]]; then
    metrics=$(curl -sS -H "Authorization: Bearer $token" -o "$response" \
      -w '%{http_code}\t%{time_total}\t%{size_download}' "$base$url")
  else
    metrics=$(curl -sS -o "$response" \
      -w '%{http_code}\t%{time_total}\t%{size_download}' "$base$url")
  fi
  sleep 0.15
  after=$(stat -f%z "$log")
  segment="/tmp/redis-e2e-${name//[^a-zA-Z0-9]/_}-${number}.log"
  dd if="$log" of="$segment" bs=1 skip="$before" count="$((after-before))" 2>/dev/null
  printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\n' \
    "$name" "$number" "$metrics" \
    "$(rg -c 'Executed DbCommand' "$segment" 2>/dev/null || echo 0)" \
    "$(rg -c 'Cache miss' "$segment" 2>/dev/null || echo 0)" \
    "$(rg -c 'Cache hit' "$segment" 2>/dev/null || echo 0)" \
    "$(rg -c 'Cache set' "$segment" 2>/dev/null || echo 0)" \
    "$(shasum -a 256 "$response" | awk '{print $1}')" >> "$out"
}

while IFS='|' read -r name url auth; do
  redis-cli FLUSHDB >/dev/null
  run_request "$name" "$url" "$auth" cold
  for n in 1 2 3 4 5; do run_request "$name" "$url" "$auth" "warm$n"; done
done <<'EOF'
catalog_categories|/api/catalog/categories|public
catalog_baskets|/api/catalog/baskets|public
catalog_basket_1|/api/catalog/baskets/1|public
catalog_products|/api/catalog/products|public
catalog_product_1|/api/catalog/products/1|public
admin_categories|/api/categories|auth
admin_catalog_lookups|/api/admin/catalog/lookups|auth
EOF

column -t -s $'\t' "$out"
