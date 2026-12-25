using NetTopologySuite.Geometries;

namespace UserApi.Core.Interfaces.ServiceAreas;

public interface IServiceAreaGeometryService
{
    Geometry ParseAndValidateGeoJson(string geoJson);
    string ToGeoJson(Geometry geometry);
    int CountPoints(Geometry geometry);
}
