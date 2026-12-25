#!/usr/bin/env bash
set +u
mode="$1"
base="http://127.0.0.1:5224"
token="$(python3 -c "import json;print(json.load(open('/tmp/login.json'))['token'])")"
out="test-results/redis-e2e-20260703/benchmark-${mode}.tsv"
printf 'mode\tendpoint\tcold_ms\tavg_ms\tp95_ms\tp99_ms\trps\tfailed\n' > "$out"

while IFS='|' read -r name path auth; do
  [[ "$mode" == "cache" ]] && redis-cli FLUSHDB >/dev/null
  if [[ "$auth" == auth ]]; then
    cold=$(curl -sS -H "Authorization: Bearer $token" -o /dev/null -w '%{time_total}' "$base$path")
    header=(-H "Authorization: Bearer $token")
  else
    cold=$(curl -sS -o /dev/null -w '%{time_total}' "$base$path")
    header=()
  fi
  file="test-results/redis-e2e-20260703/ab-${mode}-${name}.txt"
  csv="/tmp/ab-${mode}-${name}.csv"
  ab -l -k -n 1000 -c 20 -e "$csv" "${header[@]}" "$base$path" > "$file" 2>&1
  avg=$(awk -F': *' '/Time per request/ && /\\(mean\\)$/{print $2}' "$file" | awk '{print $1}')
  rps=$(awk -F': *' '/Requests per second/{print $2}' "$file" | awk '{print $1}')
  failed=$(awk -F': *' '/Failed requests/{print $2}' "$file")
  p95=$(awk -F, 'NR>1 && $1>=95{print $2;exit}' "$csv")
  p99=$(awk -F, 'NR>1 && $1>=99{print $2;exit}' "$csv")
  coldms=$(awk -v s="$cold" 'BEGIN{printf "%.3f",s*1000}')
  printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\n' "$mode" "$name" "$coldms" "$avg" "$p95" "$p99" "$rps" "$failed" | tee -a "$out"
done <<'EOF'
categories|/api/catalog/categories|public
basket_list|/api/catalog/baskets|public
basket_detail|/api/catalog/baskets/1|public
product_list|/api/catalog/products|public
product_detail|/api/catalog/products/1|public
admin_categories|/api/categories|auth
admin_lookups|/api/admin/catalog/lookups|auth
EOF
