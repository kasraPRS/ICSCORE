using H3;
using H3.Algorithms;
using H3.Model;
using NetTopologySuite.Geometries;
using UserApi.Core.Interfaces.ServiceAreas;

namespace UserApi.Services.ServiceAreas;

public class H3IndexService : IH3IndexService
{
    public string GetCell(decimal latitude, decimal longitude, int resolution)
    {
        var index = H3Index.FromLatLng(new LatLng((double)latitude, (double)longitude), resolution);
        return ((ulong)index).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public IReadOnlyCollection<string> GetCoveringCells(Geometry geometry, int resolution)
    {
        var cells = new HashSet<ulong>();

        foreach (var index in Polyfill.Fill(geometry, resolution, VertexTestMode.Any))
        {
            cells.Add((ulong)index);
            foreach (var neighbour in Rings.GridDiskDistances(index, 1))
                cells.Add((ulong)neighbour.Index);
        }

        foreach (var coordinate in geometry.Coordinates)
        {
            var index = H3Index.FromLatLng(LatLng.FromCoordinate(coordinate), resolution);
            cells.Add((ulong)index);
            foreach (var neighbour in Rings.GridDiskDistances(index, 1))
                cells.Add((ulong)neighbour.Index);
        }

        return cells.Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
    }
}
