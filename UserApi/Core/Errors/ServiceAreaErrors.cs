namespace UserApi.Core.Errors;

public static class ServiceAreaErrors
{
    public static readonly ErrorDefinition NotFound =
        new("SERVICE_AREA_NOT_FOUND", "محدوده سرویس‌دهی یافت نشد.");

    public static readonly ErrorDefinition Inactive =
        new("SERVICE_AREA_INACTIVE", "محدوده سرویس‌دهی غیرفعال است.");

    public static readonly ErrorDefinition LocationNotServiceable =
        new("LOCATION_NOT_SERVICEABLE", "این موقعیت در محدوده سرویس‌دهی نیست.");

    public static readonly ErrorDefinition OutsideServiceArea =
        new("LOCATION_OUTSIDE_SERVICE_AREA", "موقعیت خارج از محدوده سرویس‌دهی است.");

    public static readonly ErrorDefinition Closed =
        new("SERVICE_AREA_CLOSED", "محدوده سرویس‌دهی در زمان انتخاب‌شده فعال نیست.");

    public static readonly ErrorDefinition MinimumOrderNotMet =
        new("MINIMUM_ORDER_NOT_MET", "حداقل مبلغ سفارش برای این محدوده رعایت نشده است.");

    public static readonly ErrorDefinition InvalidCoordinates =
        new("INVALID_COORDINATES", "مختصات جغرافیایی نامعتبر است.");

    public static readonly ErrorDefinition InvalidGeoJson =
        new("INVALID_GEOJSON", "GeoJSON نامعتبر است.");

    public static readonly ErrorDefinition InvalidPolygon =
        new("INVALID_POLYGON", "Polygon نامعتبر است.");

    public static readonly ErrorDefinition PolygonSelfIntersection =
        new("POLYGON_SELF_INTERSECTION", "Polygon دارای self-intersection است.");

    public static readonly ErrorDefinition PolygonSridInvalid =
        new("POLYGON_SRID_INVALID", "SRID هندسه باید 4326 باشد.");

    public static readonly ErrorDefinition H3IndexNotReady =
        new("H3_INDEX_NOT_READY", "Index مکانی H3 آماده نیست.");

    public static readonly ErrorDefinition H3RebuildFailed =
        new("H3_REBUILD_FAILED", "بازسازی H3 ناموفق بود.");

    public static readonly ErrorDefinition ConcurrencyConflict =
        new("SERVICE_AREA_CONCURRENCY_CONFLICT", "محدوده سرویس‌دهی همزمان تغییر کرده است.");
}
