namespace CleanArchitecture.Domain.Helpers;

public static class GeoHelper
{
    private const double EarthRadiusMeters = 6_371_000.0;

    /// <summary>
    /// Calcula distancia en metros entre dos coordenadas usando la fórmula de Haversine.
    /// </summary>
    public static double CalculateDistanceMeters(
        decimal lat1, decimal lng1,
        decimal lat2, decimal lng2)
    {
        var dLat = DegreesToRadians((double)(lat2 - lat1));
        var dLng = DegreesToRadians((double)(lng2 - lng1));

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(DegreesToRadians((double)lat1)) *
                Math.Cos(DegreesToRadians((double)lat2)) *
                Math.Sin(dLng / 2) * Math.Sin(dLng / 2);

        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

        return EarthRadiusMeters * c;
    }

    public static bool IsWithinRadius(
        decimal lat, decimal lng,
        decimal refLat, decimal refLng,
        int radiusMeters)
    {
        return CalculateDistanceMeters(lat, lng, refLat, refLng) <= radiusMeters;
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180.0;
}
