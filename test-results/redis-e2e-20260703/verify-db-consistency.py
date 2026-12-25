import json
import subprocess
import urllib.request

BASE = "http://localhost:5224"
PASSWORD = "aA12345"

def get(path, token=None):
    req = urllib.request.Request(BASE + path)
    if token:
        req.add_header("Authorization", "Bearer " + token)
    with urllib.request.urlopen(req) as response:
        return json.load(response)

def rows(sql):
    result = subprocess.check_output(
        ["psql", "-h", "localhost", "-U", "postgres", "-d", "RotinioMarket",
         "-At", "-F", "\t", "-c", sql],
        env={**__import__("os").environ, "PGPASSWORD": PASSWORD},
        text=True,
    )
    return [line.split("\t") for line in result.splitlines() if line]

token = json.load(open("/tmp/login.json"))["token"]
results = []

categories = get("/api/catalog/categories")
flat = []
def flatten(items):
    for item in items:
        flat.append(item)
        flatten(item.get("children", []))
flatten(categories)
db_categories = rows('SELECT "CategoryId","Name",COALESCE("Name_fa",\'\') FROM "Categories" ORDER BY 1')
api_categories = sorted((str(x["categoryId"]), x["name"], x.get("name_fa") or "") for x in flat)
results.append(("categories", api_categories == [tuple(x) for x in db_categories], len(api_categories), len(db_categories)))

products = get("/api/catalog/products")["items"]
db_products = rows('SELECT "ProductId","SKU","NameFa" FROM "Products" WHERE "IsActive" ORDER BY 1')
api_products = sorted((str(x["productId"]), x["sku"], x["nameFa"]) for x in products)
results.append(("product_list", api_products == [tuple(x) for x in db_products], len(api_products), len(db_products)))

product = get("/api/catalog/products/1")
db_product = rows('SELECT "ProductId","SKU","NameFa",COALESCE("NameEn",\'\') FROM "Products" WHERE "ProductId"=1')[0]
api_product = (str(product["productId"]), product["sku"], product["nameFa"], product.get("nameEn") or "")
results.append(("product_detail", api_product == tuple(db_product), 1, 1))

baskets = get("/api/catalog/baskets")
db_baskets = rows('SELECT "ShoppingBasketId","Title","IsActive"::text FROM "ShoppingBaskets" ORDER BY 1')
api_baskets = sorted((str(x["shoppingBasketId"]), x["title"], str(x["isActive"]).lower()) for x in baskets)
results.append(("basket_list", api_baskets == [tuple(x) for x in db_baskets], len(api_baskets), len(db_baskets)))

basket = get("/api/catalog/baskets/1")
db_basket = rows('SELECT "ShoppingBasketId","Title","IsActive"::text FROM "ShoppingBaskets" WHERE "ShoppingBasketId"=1')[0]
api_basket = (str(basket["shoppingBasketId"]), basket["title"], str(basket["isActive"]).lower())
results.append(("basket_detail", api_basket == tuple(db_basket), 1, 1))

lookups = get("/api/admin/catalog/lookups", token)
tables = {
    "categories": "Categories", "brands": "Brands", "units": "Units",
    "suppliers": "Suppliers", "stores": "Stores", "priceLists": "PriceLists",
}
for field, table in tables.items():
    count = int(rows(f'SELECT count(*) FROM "{table}"')[0][0])
    results.append(("admin_lookup_" + field, len(lookups[field]) == count, len(lookups[field]), count))

print("endpoint\tidentical\tapi_count\tdb_count")
for result in results:
    print("\t".join(map(str, result)))
if not all(result[1] for result in results):
    raise SystemExit(1)
