\set ON_ERROR_STOP on

SELECT source, normalized_key, row_count
FROM (
    SELECT 'Brands.Name' AS source, lower(btrim("Name")) AS normalized_key, count(*) AS row_count
    FROM "Brands" GROUP BY lower(btrim("Name")) HAVING count(*) > 1
    UNION ALL
    SELECT 'Categories.Name', lower(btrim("Name")), count(*)
    FROM "Categories" GROUP BY lower(btrim("Name")) HAVING count(*) > 1
    UNION ALL
    SELECT 'Units.Name', lower(btrim("Name")), count(*)
    FROM "Units" GROUP BY lower(btrim("Name")) HAVING count(*) > 1
    UNION ALL
    SELECT 'Suppliers.Name', lower(btrim("Name")), count(*)
    FROM "Suppliers" GROUP BY lower(btrim("Name")) HAVING count(*) > 1
    UNION ALL
    SELECT 'Stores.Name', lower(btrim("Name")), count(*)
    FROM "Stores" GROUP BY lower(btrim("Name")) HAVING count(*) > 1
    UNION ALL
    SELECT 'PriceLists.Name', lower(btrim("Name")), count(*)
    FROM "PriceLists" GROUP BY lower(btrim("Name")) HAVING count(*) > 1
    UNION ALL
    SELECT 'Products.SKU', upper(btrim("SKU")), count(*)
    FROM "Products" GROUP BY upper(btrim("SKU")) HAVING count(*) > 1
    UNION ALL
    SELECT 'ProductBarcodes.Barcode', btrim("Barcode"), count(*)
    FROM "ProductBarcodes" GROUP BY btrim("Barcode") HAVING count(*) > 1
) duplicate_report
ORDER BY source, normalized_key;
