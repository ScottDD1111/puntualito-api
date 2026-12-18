using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Services;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;
using System.Linq.Expressions;

namespace CleanArchitecture.Application.UnitTests.Attendances;

[TestFixture]
public class GeoValidationServiceTests
{
    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<IAppLogger> _loggerMock = null!;
    private AttendanceValidationService _service = null!;

    private Guid _tenantId;
    private Guid _groupId;

    // Montevideo centro: -34.9154947, -56.1488559
    private const decimal OfficeLat = -34.9154947m;
    private const decimal OfficeLng = -56.1488559m;

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _loggerMock = new Mock<IAppLogger>();
        _tenantId = Guid.NewGuid();
        _groupId = Guid.NewGuid();

        _service = new AttendanceValidationService(_contextMock.Object, _loggerMock.Object);
    }

    #region Disabled / No Settings Tests

    [Test]
    public async Task ValidateGeolocation_NoSettings_ShouldReturnDisabled()
    {
        // Arrange: sin TenantGeolocationSettings en la BD
        SetupGeoSettings(null);

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, OfficeLat, OfficeLng, 10, CancellationToken.None);

        // Assert
        result.IsGeoValid.Should().BeTrue();
        result.GeoDistanceMeters.Should().Be(0);
        result.RequiresApproval.Should().BeFalse();
    }

    [Test]
    public async Task ValidateGeolocation_DisabledMode_ShouldReturnDisabled()
    {
        // Arrange
        SetupGeoSettings(new TenantGeolocationSettings
        {
            TenantId = _tenantId,
            ValidationMode = GeoValidationMode.Disabled
        });

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, OfficeLat, OfficeLng, 10, CancellationToken.None);

        // Assert
        result.IsGeoValid.Should().BeTrue();
        result.GeoDistanceMeters.Should().Be(0);
        result.LocationId.Should().BeNull();
    }

    #endregion

    #region No Locations Tests

    [Test]
    public async Task ValidateGeolocation_NoGroupLocations_ShouldReturnNoLocations()
    {
        // Arrange
        SetupGeoSettings(CreatePermissiveSettings());
        SetupGroupLocations(new List<GroupLocation>());

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, OfficeLat, OfficeLng, 10, CancellationToken.None);

        // Assert
        result.IsGeoValid.Should().BeTrue();
        result.GeoDistanceMeters.Should().Be(0);
        result.LocationId.Should().BeNull();
    }

    #endregion

    #region Permissive Mode Tests

    [Test]
    public async Task ValidateGeolocation_Permissive_WithinRadius_ShouldBeValid()
    {
        // Arrange
        var locationId = Guid.NewGuid();
        SetupGeoSettings(CreatePermissiveSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(locationId, "Oficina", OfficeLat, OfficeLng, 500)
        });

        // Punto a ~50m de la oficina
        var nearbyLat = OfficeLat + 0.00045m;

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, nearbyLat, OfficeLng, 10, CancellationToken.None);

        // Assert
        result.IsGeoValid.Should().BeTrue();
        result.GeoDistanceMeters.Should().BeGreaterThan(0);
        result.GeoDistanceMeters.Should().BeLessThan(500);
        result.GeoRadiusUsed.Should().Be(500);
        result.LocationId.Should().Be(locationId);
        result.RequiresApproval.Should().BeFalse();
    }

    [Test]
    public async Task ValidateGeolocation_Permissive_OutsideRadius_ShouldBeInvalidButNotRequireApproval()
    {
        // Arrange
        var locationId = Guid.NewGuid();
        SetupGeoSettings(CreatePermissiveSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(locationId, "Oficina", OfficeLat, OfficeLng, 500)
        });

        // Punto a ~5km de la oficina
        var farLat = OfficeLat + 0.045m;

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, farLat, OfficeLng, 10, CancellationToken.None);

        // Assert
        result.IsGeoValid.Should().BeFalse();
        result.GeoDistanceMeters.Should().BeGreaterThan(500);
        result.LocationId.Should().Be(locationId); // Closest location
        result.RequiresApproval.Should().BeFalse(); // Permissive = no approval needed
        result.ApprovalReason.Should().BeNull();
    }

    #endregion

    #region Strict Mode Tests

    [Test]
    public async Task ValidateGeolocation_Strict_WithinRadius_ShouldBeValidNoApproval()
    {
        // Arrange
        var locationId = Guid.NewGuid();
        SetupGeoSettings(CreateStrictSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(locationId, "Oficina", OfficeLat, OfficeLng, 500)
        });

        var nearbyLat = OfficeLat + 0.00045m;

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, nearbyLat, OfficeLng, 10, CancellationToken.None);

        // Assert
        result.IsGeoValid.Should().BeTrue();
        result.RequiresApproval.Should().BeFalse();
    }

    [Test]
    public async Task ValidateGeolocation_Strict_OutsideRadius_ShouldRequireApproval()
    {
        // Arrange
        var locationId = Guid.NewGuid();
        SetupGeoSettings(CreateStrictSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(locationId, "Oficina", OfficeLat, OfficeLng, 500)
        });

        // Punto a ~5km de la oficina
        var farLat = OfficeLat + 0.045m;

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, farLat, OfficeLng, 10, CancellationToken.None);

        // Assert
        result.IsGeoValid.Should().BeFalse();
        result.RequiresApproval.Should().BeTrue();
        result.ApprovalReason.Should().Contain("Fuera del radio permitido");
        result.ApprovalReason.Should().Contain("Oficina");
    }

    #endregion

    #region Precisión del GPS

    // La precisión NO es un portero: es la tolerancia con la que se mide la distancia.
    //
    // Antes, un margen mayor al umbral señalaba la marca SIN mirar dónde estaba la persona.
    // Con 50 m de umbral y un Android que adentro de un galpón reporta 30-80 m de rutina, el
    // empleado parado en la puerta quedaba señalado todos los días. Ahora solo se señala a
    // quien está afuera INCLUSO dándole todo el beneficio de la duda.

    [Test]
    public async Task ParadoEnLaPuertaConGpsFlojo_EsValida()
    {
        // El caso que rompía a diario: encima de la oficina, pero el teléfono informa 80 m
        // de margen. Antes: señalada. Ahora: está adentro con cualquier lectura razonable.
        SetupGeoSettings(CreatePermissiveSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(Guid.NewGuid(), "Oficina", OfficeLat, OfficeLng, 500)
        });

        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, OfficeLat, OfficeLng, 80, CancellationToken.None);

        result.IsGeoValid.Should().BeTrue(
            "estaba en la puerta: el margen del GPS no puede convertir eso en una marca sospechosa");
        result.RequiresApproval.Should().BeFalse();
    }

    [Test]
    public async Task LejosDeLaEmpresa_SigueSiendoInvalidaAunqueElGpsSeaFlojo()
    {
        // La contracara: el beneficio de la duda no puede servir para fichar desde la casa.
        // A ~2 km con 80 m de margen, sigue estando afuera en el mejor de los casos.
        SetupGeoSettings(CreateStrictSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(Guid.NewGuid(), "Oficina", OfficeLat, OfficeLng, 500)
        });

        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, OfficeLat + 0.018m, OfficeLng, 80, CancellationToken.None);

        result.IsGeoValid.Should().BeFalse();
        result.RequiresApproval.Should().BeTrue();
        result.ApprovalReason.Should().Contain("Fuera del radio permitido");
    }

    [Test]
    public async Task JustoEnElBorde_ElMargenDelGpsJuegaAFavor()
    {
        // A ~550 m con radio de 500: afuera por 50 m. Pero el margen es de 150 m, así que
        // pudo haber estado adentro. Se le da la duda a favor.
        SetupGeoSettings(CreatePermissiveSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(Guid.NewGuid(), "Oficina", OfficeLat, OfficeLng, 500)
        });

        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, OfficeLat + 0.005m, OfficeLng, 150, CancellationToken.None);

        result.IsGeoValid.Should().BeTrue(
            "con 150 m de incertidumbre no se puede afirmar que estuvo afuera por 50 m");
    }

    [Test]
    public async Task LecturaInservible_NoAfirmaQueEstuvoAfuera()
    {
        // Por encima del límite el dato no dice nada. Se señala, pero el motivo tiene que
        // decir que NO SE PUDO SABER, no que la persona estuvo fuera del área.
        SetupGeoSettings(CreateStrictSettings());

        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, OfficeLat, OfficeLng, 400, CancellationToken.None);

        result.IsGeoValid.Should().BeFalse();
        result.RequiresApproval.Should().BeTrue();
        result.ApprovalReason.Should().Contain("No se pudo determinar la ubicación");
        result.ApprovalReason.Should().NotContain("Fuera del radio",
            "no sabemos dónde estaba: afirmar que estuvo afuera seria inventar");
    }

    [Test]
    public void ElLimiteDeLecturaInservibleDejaPasarElUsoNormalEnInteriores()
    {
        // 50 m era la MITAD de lo que un teléfono reporta de rutina adentro de un galpón.
        TenantGeolocationSettings.SystemGeoAccuracyThreshold.Should().BeGreaterThan(80m,
            "un Android en interiores informa 30-80 m de rutina: por debajo de eso el límite " +
            "dispara en el uso normal, no en las lecturas rotas");
    }

    #endregion

    #region Multiple Locations Tests

    [Test]
    public async Task ValidateGeolocation_MultipleLocations_ShouldMatchClosest()
    {
        // Arrange
        var officeId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();

        SetupGeoSettings(CreatePermissiveSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(officeId, "Oficina", OfficeLat, OfficeLng, 500),
            // Warehouse 2km al norte
            CreateLocation(warehouseId, "Depósito", OfficeLat + 0.018m, OfficeLng, 500)
        });

        // Punto más cercano al depósito
        var nearWarehouse = OfficeLat + 0.017m;

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, nearWarehouse, OfficeLng, 10, CancellationToken.None);

        // Assert
        result.IsGeoValid.Should().BeTrue();
        result.LocationId.Should().Be(warehouseId);
    }

    [Test]
    public async Task ValidateGeolocation_MultipleLocations_OutsideAll_ShouldReturnClosest()
    {
        // Arrange
        var officeId = Guid.NewGuid();
        var warehouseId = Guid.NewGuid();

        SetupGeoSettings(CreatePermissiveSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(officeId, "Oficina", OfficeLat, OfficeLng, 100),
            CreateLocation(warehouseId, "Depósito", OfficeLat + 0.018m, OfficeLng, 100)
        });

        // Punto entre ambos, fuera de los dos radios
        var middlePoint = OfficeLat + 0.009m;

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, middlePoint, OfficeLng, 10, CancellationToken.None);

        // Assert
        result.IsGeoValid.Should().BeFalse();
        result.LocationId.Should().NotBeNull(); // Should still reference closest
        result.GeoDistanceMeters.Should().BeGreaterThan(100);
    }

    #endregion

    #region Real Distance Calculation Tests

    [Test]
    public async Task ValidateGeolocation_ShouldPopulateRealDistance()
    {
        // Arrange
        var locationId = Guid.NewGuid();
        SetupGeoSettings(CreatePermissiveSettings());
        SetupGroupLocations(new List<GroupLocation>
        {
            CreateLocation(locationId, "Oficina", OfficeLat, OfficeLng, 500)
        });

        // Punto a ~100m
        var nearbyLat = OfficeLat + 0.0009m;

        // Act
        var result = await _service.ValidateGeolocationAsync(
            _tenantId, _groupId, nearbyLat, OfficeLng, 10, CancellationToken.None);

        // Assert: distancia real debe estar entre 80 y 120m
        result.GeoDistanceMeters.Should().BeGreaterThan(80);
        result.GeoDistanceMeters.Should().BeLessThan(120);
    }

    #endregion

    #region Helper Methods

    private void SetupGeoSettings(TenantGeolocationSettings? settings)
    {
        var list = settings != null ? new List<TenantGeolocationSettings> { settings } : new List<TenantGeolocationSettings>();
        var mockDbSet = CreateMockDbSet(list);
        _contextMock.Setup(x => x.TenantGeolocationSettings).Returns(mockDbSet.Object);
    }

    private void SetupGroupLocations(List<GroupLocation> locations)
    {
        var mockDbSet = CreateMockDbSet(locations);
        _contextMock.Setup(x => x.GroupLocations).Returns(mockDbSet.Object);
    }

    private TenantGeolocationSettings CreatePermissiveSettings() => new()
    {
        TenantId = _tenantId,
        ValidationMode = GeoValidationMode.Permissive,
        DefaultRadiusMeters = 500,
        AllowCustomRadiusByGroup = true,
        GeoAccuracyThreshold = TenantGeolocationSettings.SystemGeoAccuracyThreshold
    };

    private TenantGeolocationSettings CreateStrictSettings() => new()
    {
        TenantId = _tenantId,
        ValidationMode = GeoValidationMode.Strict,
        DefaultRadiusMeters = 500,
        AllowCustomRadiusByGroup = true,
        GeoAccuracyThreshold = TenantGeolocationSettings.SystemGeoAccuracyThreshold
    };

    private GroupLocation CreateLocation(Guid id, string name, decimal lat, decimal lng, int radius) => new()
    {
        LocationId = id,
        TenantId = _tenantId,
        GroupId = _groupId,
        Name = name,
        Latitude = lat,
        Longitude = lng,
        RadiusMeters = radius,
        IsActive = true
    };

    private static Mock<DbSet<T>> CreateMockDbSet<T>(List<T> data) where T : class
    {
        var queryable = data.AsQueryable();
        var mockSet = new Mock<DbSet<T>>();

        mockSet.As<IAsyncEnumerable<T>>()
            .Setup(m => m.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(new TestAsyncEnumerator<T>(queryable.GetEnumerator()));

        mockSet.As<IQueryable<T>>()
            .Setup(m => m.Provider)
            .Returns(new TestAsyncQueryProvider<T>(queryable.Provider));

        mockSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(queryable.Expression);
        mockSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(queryable.ElementType);
        mockSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(queryable.GetEnumerator());

        return mockSet;
    }

    #endregion
}

#region Async Test Helpers

internal class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
{
    private readonly IQueryProvider _inner;

    internal TestAsyncQueryProvider(IQueryProvider inner) => _inner = inner;

    public IQueryable CreateQuery(Expression expression) => new TestAsyncEnumerable<TEntity>(expression);
    public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new TestAsyncEnumerable<TElement>(expression);
    public object? Execute(Expression expression) => _inner.Execute(expression);
    public TResult Execute<TResult>(Expression expression) => _inner.Execute<TResult>(expression);

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
    {
        var resultType = typeof(TResult).GetGenericArguments()[0];
        var executionResult = typeof(IQueryProvider)
            .GetMethod(nameof(IQueryProvider.Execute), genericParameterCount: 1, types: new[] { typeof(Expression) })!
            .MakeGenericMethod(resultType)
            .Invoke(this, new[] { expression });

        return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(resultType)
            .Invoke(null, new[] { executionResult })!;
    }
}

internal class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
{
    public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
    public TestAsyncEnumerable(Expression expression) : base(expression) { }

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        => new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());

    IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
}

internal class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
{
    private readonly IEnumerator<T> _inner;
    public TestAsyncEnumerator(IEnumerator<T> inner) => _inner = inner;
    public T Current => _inner.Current;
    public ValueTask<bool> MoveNextAsync() => new(_inner.MoveNext());
    public ValueTask DisposeAsync() { _inner.Dispose(); return new ValueTask(); }
}

#endregion
