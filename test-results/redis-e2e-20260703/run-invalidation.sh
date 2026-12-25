#!/usr/bin/env bash
set -u
base="http://localhost:5224"
token="$(python3 -c "import json;print(json.load(open('/tmp/login.json'))['token'])")"
auth=(-H "Authorization: Bearer $token")
json=(-H "Content-Type: application/json")
out="test-results/redis-e2e-20260703/phase7-invalidation.txt"
: > "$out"

section() { printf '\n[%s]\n' "$1" | tee -a "$out"; }
keys() { redis-cli --scan --pattern 'rotinio:*' | sort | tee -a "$out"; }

section product
redis-cli FLUSHDB >/dev/null
curl -sS -o /tmp/product-before.json "$base/api/catalog/products/1"
curl -sS -o /dev/null "$base/api/catalog/products"
echo "keys before update:" | tee -a "$out"; keys
curl -sS -o /tmp/product-update-result -w 'update HTTP %{http_code}\n' \
  -X PUT "${auth[@]}" "${json[@]}" "$base/api/admin/products/1" \
  -d '{"sku":"45","nameFa":"شیر","nameEn":"Milk Redis E2E","categoryId":1,"brandId":1,"unitId":1,"netWeightValue":1.0,"netWeightUnit":"لیتر","isPerishable":true,"isQuickExpire":true,"shelfLifeDays":7,"minStockAlert":3}' | tee -a "$out"
echo "keys after update:" | tee -a "$out"; keys
curl -sS -o /tmp/product-after.json -w 'GET after update HTTP %{http_code}\n' "$base/api/catalog/products/1" | tee -a "$out"
python3 - <<'PY' | tee -a "$out"
import json
a=json.load(open('/tmp/product-before.json')); b=json.load(open('/tmp/product-after.json'))
print("old_name=",a["nameEn"],"new_name=",b["nameEn"],"changed=",a["nameEn"] != b["nameEn"])
PY
curl -sS -o /dev/null -X PUT "${auth[@]}" "${json[@]}" "$base/api/admin/products/1" \
  -d '{"sku":"45","nameFa":"شیر","nameEn":"Milk","categoryId":1,"brandId":1,"unitId":1,"netWeightValue":1.0,"netWeightUnit":"لیتر","isPerishable":true,"isQuickExpire":true,"shelfLifeDays":7,"minStockAlert":3}'

section category
redis-cli FLUSHDB >/dev/null
curl -sS -o /tmp/category-before.json "$base/api/catalog/categories"
old_version=$(redis-cli --raw GET rotinio:category:tree:version)
curl -sS -o /tmp/category-update-result -w 'update HTTP %{http_code}\n' \
  -X PUT "${auth[@]}" "${json[@]}" "$base/api/category/1" \
  -d '{"name":"Dairy Redis E2E","name_fa":"لبنیات","parentCategoryId":null,"iconName":null,"description":null}' | tee -a "$out"
new_version=$(redis-cli --raw GET rotinio:category:tree:version)
echo "version rotated=$([[ \"$old_version\" != \"$new_version\" ]] && echo true || echo false)" | tee -a "$out"
curl -sS -o /tmp/category-after.json -w 'GET after update HTTP %{http_code}\n' "$base/api/catalog/categories" | tee -a "$out"
python3 - <<'PY' | tee -a "$out"
import json
a=json.load(open('/tmp/category-before.json')); b=json.load(open('/tmp/category-after.json'))
print("old_name=",a[0]["name"],"new_name=",b[0]["name"],"changed=",a[0]["name"] != b[0]["name"])
PY
curl -sS -o /dev/null -X PUT "${auth[@]}" "${json[@]}" "$base/api/category/1" \
  -d '{"name":"Dairy","name_fa":"لبنیات","parentCategoryId":null,"iconName":null,"description":null}'

section basket
redis-cli FLUSHDB >/dev/null
curl -sS -o /tmp/basket-before.json "$base/api/catalog/baskets/1"
curl -sS -o /dev/null "$base/api/catalog/baskets"
old_version=$(redis-cli --raw GET rotinio:baskets:list:version)
echo "keys before update:" | tee -a "$out"; keys
curl -sS -o /tmp/basket-update-result -w 'update HTTP %{http_code}\n' \
  -X PATCH "${auth[@]}" "${json[@]}" "$base/api/admin/baskets/1/active" \
  -d '{"isActive":false}' | tee -a "$out"
new_version=$(redis-cli --raw GET rotinio:baskets:list:version)
echo "detail key exists after update=$(redis-cli EXISTS rotinio:basket:1)" | tee -a "$out"
echo "version rotated=$([[ \"$old_version\" != \"$new_version\" ]] && echo true || echo false)" | tee -a "$out"
curl -sS -o /tmp/basket-after.json -w 'GET after update HTTP %{http_code}\n' "$base/api/catalog/baskets/1" | tee -a "$out"
python3 - <<'PY' | tee -a "$out"
import json
a=json.load(open('/tmp/basket-before.json')); b=json.load(open('/tmp/basket-after.json'))
print("old_active=",a["isActive"],"new_active=",b["isActive"],"changed=",a["isActive"] != b["isActive"])
PY
curl -sS -o /dev/null -X PATCH "${auth[@]}" "${json[@]}" "$base/api/admin/baskets/1/active" \
  -d '{"isActive":true}'

section offers
echo "NOT TESTABLE: no cached Offer endpoint or Offer mutation endpoint exists in the application." | tee -a "$out"
