using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Valid;
using UserApi.Configurations.Options;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.ServiceAreas;

namespace UserApi.Services.ServiceAreas;

public class ServiceAreaGeometryService : IServiceAreaGeometryService
{
    private const int Srid = 4326;
    private static readonly GeometryFactory GeometryFactory =
        NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory(Srid);

    private readonly ServiceAreaOptions _options;

    public ServiceAreaGeometryService(IOptions<ServiceAreaOptions> options)
    {
        _options = options.Value;
    }

    public Geometry ParseAndValidateGeoJson(string geoJson)
    {
        if (string.IsNullOrWhiteSpace(geoJson))
            throw new BusinessException(ServiceAreaErrors.InvalidGeoJson);

        if (System.Text.Encoding.UTF8.GetByteCount(geoJson) > _options.MaxGeoJsonSizeBytes)
            throw new BusinessException(ServiceAreaErrors.InvalidGeoJson, "GeoJSON size exceeds configured limit.");

        Geometry geometry;
        try
        {
            using var doc = JsonDocument.Parse(geoJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("type", out var typeProp) &&
                string.Equals(typeProp.GetString(), "Feature", StringComparison.OrdinalIgnoreCase))
            {
                root = root.GetProperty("geometry");
            }

            var type = root.GetProperty("type").GetString();
            geometry = type switch
            {
                "Polygon" => ParsePolygon(root.GetProperty("coordinates")),
                "MultiPolygon" => ParseMultiPolygon(root.GetProperty("coordinates")),
                _ => throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Only Polygon and MultiPolygon are allowed.")
            };
        }
        catch (BusinessException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new BusinessException(ServiceAreaErrors.InvalidGeoJson, ex.Message);
        }

        ValidateGeometry(geometry);
        return geometry;
    }

    public string ToGeoJson(Geometry geometry)
    {
        return geometry switch
        {
            Polygon polygon => $$"""{"type":"Polygon","coordinates":{{WritePolygonCoordinates(polygon)}}}""",
            MultiPolygon multiPolygon => $$"""{"type":"MultiPolygon","coordinates":[{{string.Join(",", Enumerable.Range(0, multiPolygon.NumGeometries).Select(i => WritePolygonCoordinates((Polygon)multiPolygon.GetGeometryN(i))))}}]}""",
            _ => throw new BusinessException(ServiceAreaErrors.InvalidPolygon)
        };
    }

    public int CountPoints(Geometry geometry)
    {
        return geometry.Coordinates.Length;
    }

    private static Polygon ParsePolygon(JsonElement coordinates)
    {
        var rings = coordinates.EnumerateArray().Select(ParseRing).ToList();
        if (rings.Count == 0)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Polygon must include an exterior ring.");

        var shell = GeometryFactory.CreateLinearRing(rings[0]);
        var holes = rings.Skip(1).Select(GeometryFactory.CreateLinearRing).ToArray();
        return GeometryFactory.CreatePolygon(shell, holes);
    }

    private static MultiPolygon ParseMultiPolygon(JsonElement coordinates)
    {
        var polygons = coordinates.EnumerateArray().Select(ParsePolygon).ToArray();
        if (polygons.Length == 0)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "MultiPolygon must include at least one polygon.");

        return GeometryFactory.CreateMultiPolygon(polygons);
    }

    private static Coordinate[] ParseRing(JsonElement ring)
    {
        var coordinates = new List<Coordinate>();
        foreach (var point in ring.EnumerateArray())
        {
            if (point.GetArrayLength() < 2)
                throw new BusinessException(ServiceAreaErrors.InvalidCoordinates);

            var longitude = point[0].GetDouble();
            var latitude = point[1].GetDouble();
            if (!double.IsFinite(longitude) || !double.IsFinite(latitude))
                throw new BusinessException(ServiceAreaErrors.InvalidCoordinates);

            if (longitude is < -180 or > 180 || latitude is < -90 or > 90)
                throw new BusinessException(ServiceAreaErrors.InvalidCoordinates);

            coordinates.Add(new Coordinate(longitude, latitude));
        }

        if (coordinates.Count < 3)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Ring must include at least three distinct points.");

        if (!coordinates[0].Equals2D(coordinates[^1]))
            coordinates.Add(new Coordinate(coordinates[0]));

        if (coordinates.LengthWithoutClosingPoint() < 3)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Ring must include at least three distinct points.");

        return coordinates.ToArray();
    }

    private void ValidateGeometry(Geometry geometry)
    {
        if (geometry.IsEmpty)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Geometry cannot be empty.");

        if (geometry.SRID != Srid)
            throw new BusinessException(ServiceAreaErrors.PolygonSridInvalid);

        if (geometry is not Polygon and not MultiPolygon)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Only Polygon and MultiPolygon are allowed.");

        if (CountPoints(geometry) > _options.MaxPolygonPoints)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Polygon point count exceeds configured limit.");

        if (geometry.Area <= 0)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Polygon area must be greater than zero.");

        var isValid = new IsValidOp(geometry).ValidationError;
        if (isValid is not null)
        {
            var message = $"{isValid.Message} at {isValid.Coordinate}";
            if (isValid.Message.Contains("Self-intersection", StringComparison.OrdinalIgnoreCase))
                throw new BusinessException(ServiceAreaErrors.PolygonSelfIntersection, message);

            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, message);
        }

        foreach (var coordinate in geometry.Coordinates)
        {
            if (!double.IsFinite(coordinate.X) || !double.IsFinite(coordinate.Y))
                throw new BusinessException(ServiceAreaErrors.InvalidCoordinates);

            if (coordinate.X is < -180 or > 180 || coordinate.Y is < -90 or > 90)
                throw new BusinessException(ServiceAreaErrors.InvalidCoordinates);
        }
    }

    private static string WritePolygonCoordinates(Polygon polygon)
    {
        var rings = new List<string> { WriteRing(polygon.ExteriorRing.Coordinates) };
        for (var i = 0; i < polygon.NumInteriorRings; i++)
            rings.Add(WriteRing(polygon.GetInteriorRingN(i).Coordinates));

        return $"[{string.Join(",", rings)}]";
    }

    private static string WriteRing(Coordinate[] coordinates)
    {
        return $"[{string.Join(",", coordinates.Select(c => $"[{Format(c.X)},{Format(c.Y)}]"))}]";
    }

    private static string Format(double value) =>
        value.ToString("0.###############", System.Globalization.CultureInfo.InvariantCulture);
}

internal static class CoordinateListExtensions
{
    public static int LengthWithoutClosingPoint(this List<Coordinate> coordinates)
    {
        if (coordinates.Count == 0)
            return 0;

        return coordinates[0].Equals2D(coordinates[^1]) ? coordinates.Count - 1 : coordinates.Count;
    }
}
