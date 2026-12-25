using NetTopologySuite.Geometries;

namespace UserApi.Core.Interfaces.ServiceAreas;

public interface IH3IndexService
{
    string GetCell(decimal latitude, decimal longitude, int resolution);
    IReadOnlyCollection<string> GetCoveringCells(Geometry geometry, int resolution);
}
