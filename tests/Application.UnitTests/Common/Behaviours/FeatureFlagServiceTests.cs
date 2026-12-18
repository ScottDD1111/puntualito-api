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

namespace CleanArchitecture.Application.UnitTests.Common.Behaviours;

/// <summary>
/// Acá vive lo delicado: el bypass de SUPER_ADMIN, el fail-closed y el mapeo de cada
/// valor del enum a su columna.
///
/// Contrato: docs/07-contrato-feature-flags.md secciones 6 y 7 (carpeta padre).
/// </summary>
[TestFixture]
public class FeatureFlagServiceTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid OtroTenantId = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<ICurrentUserService> _currentUserMock = null!;

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _currentUserMock = new Mock<ICurrentUserService>();
    }

    /// <summary>Un tenant con LaborCosts prendido y las otras seis apagadas (default de v1).</summary>
    private void SetupTenantConDefaultsDeV1()
    {
        _contextMock.Setup(x => x.Tenants).Returns(CreateMockDbSet(new List<Tenant>
        {
            new()
            {
                TenantId = TenantId,
                TenantCode = "TEST",
                Name = "Empresa de prueba",
                LaborCostsEnabled = true,
                FacialRecognitionEnabled = false,
                SupervisorModeEnabled = false,
                BiometricDevicesEnabled = false,
                OvertimeApprovalWorkflowEnabled = false,
                DirectorRoleEnabled = false,
                PublicApiEnabled = false
            }
        }).Object);
    }

    private FeatureFlagService Servicio() => new(_contextMock.Object, _currentUserMock.Object);

    // ---------- mapeo enum -> columna ----------

    [Test]
    public async Task CadaValorDelEnum_LeeSuPropiaColumna()
    {
        // Si el switch del servicio mapea una feature a la columna equivocada, un cliente
        // ve algo que no pago. Este test recorre los 7 contra un tenant donde solo
        // LaborCosts esta prendido: cualquier cruce de cables da falso positivo.
        SetupTenantConDefaultsDeV1();
        var servicio = Servicio();

        (await servicio.IsEnabledAsync(TenantId, TenantFeature.LaborCosts)).Should().BeTrue();
        (await servicio.IsEnabledAsync(TenantId, TenantFeature.FacialRecognition)).Should().BeFalse();
        (await servicio.IsEnabledAsync(TenantId, TenantFeature.SupervisorMode)).Should().BeFalse();
        (await servicio.IsEnabledAsync(TenantId, TenantFeature.BiometricDevices)).Should().BeFalse();
        (await servicio.IsEnabledAsync(TenantId, TenantFeature.OvertimeApprovalWorkflow)).Should().BeFalse();
        (await servicio.IsEnabledAsync(TenantId, TenantFeature.DirectorRole)).Should().BeFalse();
        (await servicio.IsEnabledAsync(TenantId, TenantFeature.PublicApi)).Should().BeFalse();
    }

    // ---------- fail-closed ----------

    [Test]
    public async Task TenantInexistente_DevuelveFalse()
    {
        SetupTenantConDefaultsDeV1();

        var habilitada = await Servicio().IsEnabledAsync(OtroTenantId, TenantFeature.LaborCosts);

        habilitada.Should().BeFalse("fail-closed: si el tenant no existe, no se habilita nada");
    }

    [Test]
    public async Task SinTenantResoluble_DevuelveFalse()
    {
        // Caso real: un request sin contexto HTTP, o un JWT sin el claim TenantId.
        SetupTenantConDefaultsDeV1();
        _currentUserMock.Setup(x => x.RoleKey).Returns("ADMIN");
        _currentUserMock.Setup(x => x.TenantId).Returns((Guid?)null);

        var habilitada = await Servicio().IsEnabledForCurrentUserAsync(TenantFeature.LaborCosts);

        habilitada.Should().BeFalse("en el servidor, ante la duda se rechaza");
    }

    // ---------- bypass de SUPER_ADMIN ----------

    [Test]
    public async Task SuperAdmin_PasaAunqueLaFeatureEsteApagada()
    {
        SetupTenantConDefaultsDeV1();
        _currentUserMock.Setup(x => x.RoleKey).Returns("SUPER_ADMIN");
        _currentUserMock.Setup(x => x.TenantId).Returns(TenantId);

        var habilitada = await Servicio().IsEnabledForCurrentUserAsync(TenantFeature.PublicApi);

        habilitada.Should().BeTrue();
    }

    [Test]
    public async Task SuperAdmin_PasaTambienSinTenant()
    {
        // Este es el caso que importa y el que justifica el orden del codigo: un
        // SUPER_ADMIN tiene TenantId en null. Si el bypass se evaluara DESPUES de
        // resolver el tenant, el fail-closed lo rechazaria y no podria administrar
        // justamente al cliente cuyo flag esta apagado.
        SetupTenantConDefaultsDeV1();
        _currentUserMock.Setup(x => x.RoleKey).Returns("SUPER_ADMIN");
        _currentUserMock.Setup(x => x.TenantId).Returns((Guid?)null);

        var habilitada = await Servicio().IsEnabledForCurrentUserAsync(TenantFeature.PublicApi);

        habilitada.Should().BeTrue("el bypass tiene que evaluarse antes de resolver el tenant");
    }

    [Test]
    public async Task AdminComun_NoTieneBypass()
    {
        SetupTenantConDefaultsDeV1();
        _currentUserMock.Setup(x => x.RoleKey).Returns("ADMIN");
        _currentUserMock.Setup(x => x.TenantId).Returns(TenantId);

        (await Servicio().IsEnabledForCurrentUserAsync(TenantFeature.PublicApi)).Should().BeFalse();
        (await Servicio().IsEnabledForCurrentUserAsync(TenantFeature.LaborCosts)).Should().BeTrue();
    }

    [Test]
    public async Task RoleKeyParecido_NoActivaElBypass()
    {
        // La comparacion es exacta y ordinal: nada que "contenga" SUPER_ADMIN alcanza.
        SetupTenantConDefaultsDeV1();
        _currentUserMock.Setup(x => x.RoleKey).Returns("super_admin");
        _currentUserMock.Setup(x => x.TenantId).Returns(TenantId);

        var habilitada = await Servicio().IsEnabledForCurrentUserAsync(TenantFeature.PublicApi);

        habilitada.Should().BeFalse("el bypass no es case-insensitive");
    }

    // ---------- helpers de mock de DbSet (patron del proyecto) ----------

    private static Mock<DbSet<T>> CreateMockDbSet<T>(List<T> data) where T : class
    {
        var queryable = data.AsQueryable();
        var mockSet = new Mock<DbSet<T>>();

        mockSet.As<IAsyncEnumerable<T>>()
            .Setup(m => m.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(() => new TestAsyncEnumerator<T>(data.GetEnumerator()));

        mockSet.As<IQueryable<T>>().Setup(m => m.Provider).Returns(new TestAsyncQueryProvider<T>(queryable.Provider));
        mockSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(queryable.Expression);
        mockSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(queryable.ElementType);
        mockSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(() => data.GetEnumerator());

        return mockSet;
    }

    private class TestAsyncQueryProvider<TEntity> : IAsyncQueryProvider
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
                .Invoke(_inner, new object[] { expression });

            return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(resultType)
                .Invoke(null, new[] { executionResult })!;
        }
    }

    private class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable) { }
        public TestAsyncEnumerable(Expression expression) : base(expression) { }
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
            => new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);
    }

    private class TestAsyncEnumerator<T> : IAsyncEnumerator<T>
    {
        private readonly IEnumerator<T> _inner;
        public TestAsyncEnumerator(IEnumerator<T> inner) => _inner = inner;
        public T Current => _inner.Current;
        public ValueTask<bool> MoveNextAsync() => new(_inner.MoveNext());
        public ValueTask DisposeAsync() { _inner.Dispose(); return new ValueTask(); }
    }
}
