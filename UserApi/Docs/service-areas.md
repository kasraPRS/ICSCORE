# Service Areas Backend

## Architecture

Service Area management is implemented in the backend only. The main flow is:

GeoJSON input -> NetTopologySuite validation -> PostgreSQL/PostGIS storage -> H3 candidate cells -> PostGIS `Covers` final lookup -> deterministic business selection.

Core files:

- `Core/Models/ServiceAreas/*`: domain models.
- `Core/Models/DTOs/ServiceAreas/ServiceAreaDtos.cs`: admin and lookup contracts.
- `Controllers/AdminServiceAreasController.cs`: protected admin APIs.
- `Controllers/ServiceAreasController.cs`: public lookup API.
- `Services/ServiceAreas/*`: geometry, H3 rebuild, lookup, admin management.
- `Data/ApiDbContext.cs`: EF Core mapping.

## Spatial Model

`ServiceAreas.Geometry` is stored as PostGIS `geometry(Geometry,4326)` with database constraints limiting the accepted runtime type to `Polygon` and `MultiPolygon`. SRID is 4326. The table has a GiST spatial index named `IX_ServiceAreas_Geometry_Gist`.

GeoJSON input and output use standard coordinate order: longitude, latitude. Internal point construction uses X = longitude and Y = latitude.

## Validation

Backend validation rejects invalid JSON, unsupported GeoJSON types, empty geometry, `Point`, `LineString`, `GeometryCollection`, zero-area polygons, self-intersections, out-of-range coordinates, non-finite coordinates, excessive payload size, and excessive vertex count. Rings are closed server-side when a valid open ring is supplied.

Business validation enforces required name/code, unique non-deleted code, non-negative priority and financial values, `#RRGGBB` colors, valid timezone id, valid effective date range, and non-overlapping operating-hour windows.

## Lookup

H3 is used only as a candidate filter. Final inclusion is always checked with PostGIS `Covers`, so points on polygon edges or vertices are inside the service area.

Selection is deterministic:

1. Active and valid at evaluation time.
2. Highest priority.
3. Smallest polygon area.
4. Newest geometry version.
5. Newest update/create timestamp.
6. Lowest service area id.

The selected service area supplies `DeliveryFee` and `MinimumOrderAmount`. Checkout/finalization uses `IServiceAreaLookupService.EnsureServiceableAsync` and stores a snapshot on `CustomerOrder`.

## Operating Hours

Operating hours are weekly local-time windows evaluated using `ServiceArea.TimeZoneId`. If no windows exist, the area is considered open subject to active/effective flags. Overnight windows are supported by lookup. Exception date models exist in the schema but are not operationally applied yet.

## Admin API

All admin endpoints require authentication and `Admin` or `Operator` roles, except write operations which require `Admin`.

- `GET /api/admin/service-areas`
- `GET /api/admin/service-areas/{id}`
- `POST /api/admin/service-areas`
- `PUT /api/admin/service-areas/{id}`
- `PUT /api/admin/service-areas/{id}/geometry`
- `POST /api/admin/service-areas/{id}/activate`
- `POST /api/admin/service-areas/{id}/deactivate`
- `DELETE /api/admin/service-areas/{id}`
- `GET /api/admin/service-areas/{id}/geojson`
- `GET /api/admin/service-areas/{id}/geometry-history?includeGeometry=false&page=1&pageSize=50`
- `GET /api/admin/service-areas/{id}/history` legacy route, defaults to `includeGeometry=true`
- `GET /api/admin/service-areas/{id}/audit?action=&actor=&fromUtc=&toUtc=&page=1&pageSize=50`
- `GET /api/admin/service-areas/{id}/overlaps?includeGeometry=false&page=1&pageSize=50`
- `POST /api/admin/service-areas/validate-geometry`
- `POST /api/admin/service-areas/test-location`
- `POST /api/admin/service-areas/{id}/h3/rebuild`
- `POST /api/admin/service-areas/h3/rebuild-all`
- `GET /api/admin/service-areas/{id}/h3/status`

There is no separate publish/unpublish state in the current domain model. Operational publication is represented by `IsActive`.

## Overlap Analysis

Overlaps are allowed. The report endpoint first narrows candidates with `Intersects`, then computes `Intersection` and ignores boundary-only contact by requiring positive intersection area. Percentages are reported relative to each polygon's native geometry area. They are suitable for relative overlap reporting, not square meters.

The response includes base/overlapping ids, priorities, active flags, intersection area, overlap percentages, winning service area id, and resolution reason. Intersection GeoJSON is omitted by default.

## Audit And History

Audit logs are written for create, update, geometry update, activation/deactivation, delete, H3 rebuild, and H3 rebuild failure. Audit stores compact before/after JSON and geometry version metadata, not full geometry on every audit event.

Geometry history stores GeoJSON by geometry version. The preferred admin endpoint returns metadata only unless `includeGeometry=true`.

## Concurrency

`ServiceArea.Version` is mapped as an EF row version backed by PostgreSQL `xmin`. Update and geometry update requests must include the current version. Conflicts return HTTP 409 through the shared exception middleware and do not rebuild H3 or write successful history.

## Configuration

`ServiceArea` configuration keys:

- `H3Enabled`
- `H3Resolution`
- `H3FallbackToExactPolygon`
- `MaxPolygonPoints`
- `MaxGeoJsonSizeBytes`
- `CacheTtlSeconds`
- `RebuildBatchSize`
- `RebuildRetryCount`

## Testing

Run backend build:

```bash
dotnet build UserApi/UserApi.csproj
```

Run tests:

```bash
dotnet test UserApi.Tests/UserApi.Tests.csproj
```

Spatial integration tests require PostgreSQL/PostGIS through `ICSCORE_TEST_POSTGRES` or the existing Docker-based fixture. When the fixture is unavailable, those tests are skipped by design.

## Known Limits

Exception dates are modeled and indexed but not yet applied in lookup. There is no rollback endpoint and no independent publish workflow in the current backend model.
