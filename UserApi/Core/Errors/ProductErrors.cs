namespace UserApi.Core.Errors;

public static class ProductErrors
{
    public static readonly ErrorDefinition SkuRequired =
        new("PRODUCT_SKU_REQUIRED", "کد کالا الزامی است.");

    public static readonly ErrorDefinition NameFaRequired =
        new("PRODUCT_NAME_FA_REQUIRED", "نام فارسی کالا الزامی است.");

    public static readonly ErrorDefinition CategoryRequired =
        new("PRODUCT_CATEGORY_REQUIRED", "دسته‌بندی کالا الزامی است.");

    public static readonly ErrorDefinition UnitRequired =
        new("PRODUCT_UNIT_REQUIRED", "واحد کالا الزامی است.");

    public static readonly ErrorDefinition DuplicateSku =
        new("PRODUCT_DUPLICATE_SKU", "کد کالا تکراری است.");

    public static readonly ErrorDefinition CategoryNotFound =
        new("PRODUCT_CATEGORY_NOT_FOUND", "دسته‌بندی کالا یافت نشد.");

    public static readonly ErrorDefinition UnitNotFound =
        new("PRODUCT_UNIT_NOT_FOUND", "واحد کالا یافت نشد.");

    public static readonly ErrorDefinition BrandNotFound =
        new("PRODUCT_BRAND_NOT_FOUND", "برند کالا یافت نشد.");

    public static readonly ErrorDefinition PriceListPairRequired =
        new("PRODUCT_PRICE_PAIR_REQUIRED", "لیست قیمت و قیمت باید با هم ارسال شوند.");

    public static readonly ErrorDefinition PriceListNotFound =
        new("PRODUCT_PRICE_LIST_NOT_FOUND", "لیست قیمت یافت نشد.");

    public static readonly ErrorDefinition InvalidPrice =
        new("PRODUCT_INVALID_PRICE", "قیمت کالا باید بزرگتر از صفر باشد.");

    public static readonly ErrorDefinition InitialInventoryRequired =
        new("PRODUCT_INITIAL_INVENTORY_REQUIRED", "برای موجودی اولیه، فروشگاه و تعداد الزامی است.");

    public static readonly ErrorDefinition StoreNotFound =
        new("PRODUCT_STORE_NOT_FOUND", "فروشگاه یافت نشد.");

    public static readonly ErrorDefinition SupplierNotFound =
        new("PRODUCT_SUPPLIER_NOT_FOUND", "تأمین‌کننده یافت نشد.");
    
    public static readonly ErrorDefinition InvalidProductId =
        new("PRODUCT_INVALID_ID", "شناسه محصول معتبر نیست.");

    public static readonly ErrorDefinition NotFound =
        new("PRODUCT_NOT_FOUND", "محصول یافت نشد.");
}