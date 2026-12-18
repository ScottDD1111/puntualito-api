using CleanArchitecture.Domain.Helpers;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Domain.UnitTests.Helpers;

[TestFixture]
public class GeoHelperTests
{
    // Coordenadas de referencia: Montevideo, Uruguay (-34.9154947, -56.1488559)
    private const decimal RefLat = -34.9154947m;
    private const decimal RefLng = -56.1488559m;

    [Test]
    public void CalculateDistanceMeters_SamePoint_ShouldReturnZero()
    {
        var distance = GeoHelper.CalculateDistanceMeters(RefLat, RefLng, RefLat, RefLng);

        distance.Should().BeApproximately(0, 0.01);
    }

    [Test]
    public void CalculateDistanceMeters_KnownDistance_MontevideoToBuenosAires()
    {
        // Buenos Aires: -34.6037, -58.3816
        // Distancia conocida Montevideo-Buenos Aires: ~200km en línea recta
        var distance = GeoHelper.CalculateDistanceMeters(
            RefLat, RefLng,
            -34.6037m, -58.3816m);

        // Debe estar entre 190km y 210km
        distance.Should().BeInRange(190_000, 210_000);
    }

    [Test]
    public void CalculateDistanceMeters_ShortDistance_100MetersApprox()
    {
        // ~100m al norte de la referencia (1 grado de lat ≈ 111km, 0.001 ≈ 111m)
        var nearbyLat = RefLat + 0.0009m;
        var distance = GeoHelper.CalculateDistanceMeters(RefLat, RefLng, nearbyLat, RefLng);

        // Debe estar entre 80m y 120m
        distance.Should().BeInRange(80, 120);
    }

    [Test]
    public void CalculateDistanceMeters_ShortDistance_500MetersApprox()
    {
        // ~500m al este
        var nearbyLng = RefLng + 0.0055m;
        var distance = GeoHelper.CalculateDistanceMeters(RefLat, RefLng, RefLat, nearbyLng);

        // Debe estar entre 400m y 600m
        distance.Should().BeInRange(400, 600);
    }

    [Test]
    public void IsWithinRadius_InsideRadius_ShouldReturnTrue()
    {
        // Punto a ~50m de la referencia
        var nearbyLat = RefLat + 0.00045m;

        var result = GeoHelper.IsWithinRadius(nearbyLat, RefLng, RefLat, RefLng, 500);

        result.Should().BeTrue();
    }

    [Test]
    public void IsWithinRadius_OutsideRadius_ShouldReturnFalse()
    {
        // Punto a ~1km de la referencia
        var farLat = RefLat + 0.009m;

        var result = GeoHelper.IsWithinRadius(farLat, RefLng, RefLat, RefLng, 500);

        result.Should().BeFalse();
    }

    [Test]
    public void IsWithinRadius_ExactlyOnRadius_ShouldReturnTrue()
    {
        // Punto a ~100m (radio = 100m, debería estar justo en el borde)
        var borderLat = RefLat + 0.0009m;
        var distance = GeoHelper.CalculateDistanceMeters(RefLat, RefLng, borderLat, RefLng);

        // Usar el radio real calculado
        var result = GeoHelper.IsWithinRadius(borderLat, RefLng, RefLat, RefLng, (int)Math.Ceiling(distance));

        result.Should().BeTrue();
    }

    [Test]
    public void CalculateDistanceMeters_CrossEquator_ShouldWork()
    {
        // De hemisferio sur a hemisferio norte
        var distance = GeoHelper.CalculateDistanceMeters(
            -1.0m, -56.0m,  // Sur del ecuador
            1.0m, -56.0m);  // Norte del ecuador

        // ~222km (2 grados de latitud)
        distance.Should().BeInRange(220_000, 225_000);
    }

    [Test]
    public void CalculateDistanceMeters_Antipodal_ShouldBeMaxDistance()
    {
        // Puntos opuestos del planeta (~20,000 km)
        var distance = GeoHelper.CalculateDistanceMeters(
            90.0m, 0.0m,    // Polo norte
            -90.0m, 0.0m);  // Polo sur

        // Debe ser ~20,015 km (media circunferencia terrestre)
        distance.Should().BeInRange(19_500_000, 20_500_000);
    }
}
