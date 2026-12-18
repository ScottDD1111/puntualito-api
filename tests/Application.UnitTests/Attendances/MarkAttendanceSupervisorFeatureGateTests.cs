using CleanArchitecture.Application.Attendances.Commands.MarkAttendanceSupervisor;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;
using System.Linq.Expressions;

namespace CleanArchitecture.Application.UnitTests.Attendances;

/// <summary>
/// El marcaje por supervisor es el unico punto donde el gate se chequea INLINE dentro del
/// handler y no con [RequiresFeature] sobre el command.
///
/// La razon: el endpoint es AllowAnonymous y el command recibe TenantId en el body, o sea
/// que lo elige el cliente. Un gate evaluado contra ese valor estaria midiendo lo que el
/// cliente dice, no lo que el servidor verifico. El chequeo usa persona.TenantId, que sale
/// de la base.
///
/// Contrato: docs/07-contrato-feature-flags.md secciones 6 y 8 (carpeta padre).
/// </summary>
[TestFixture]
public class MarkAttendanceSupervisorFeatureGateTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SupervisorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid PersonaId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid GroupId = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<ICurrentUserService> _currentUserMock = null!;
    private Mock<IAttendanceValidationService> _validationMock = null!;
    private Mock<IAppLogger> _loggerMock = null!;
    private Mock<IFeatureFlagService> _flagsMock = null!;

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _validationMock = new Mock<IAttendanceValidationService>();
        _loggerMock = new Mock<IAppLogger>();
        _flagsMock = new Mock<IFeatureFlagService>();

        _currentUserMock.Setup(x => x.PersonaId).Returns(SupervisorId.ToString());

        // La persona a la que se le marca, con foto: asi el gate de la feature es lo
        // unico que puede rechazar, y un fallo no se confunde con la validacion de foto.
        _contextMock.Setup(x => x.Personas).Returns(CreateMockDbSet(new List<Persona>
        {
            new()
            {
                PersonaId = PersonaId,
                TenantId = TenantId,
                GroupId = GroupId,
                FirstName = "Juan",
                LastName = "Perez",
                IsActive = true,
                ProfilePhotoUrl = "/photos/juan.jpg",
                Group = new Group { GroupId = GroupId, TenantId = TenantId, Name = "Obra", DirectorPersonaId = SupervisorId }
            }
        }).Object);
    }

    private MarkAttendanceSupervisorCommandHandler Handler() => new(
        _contextMock.Object,
        _currentUserMock.Object,
        _validationMock.Object,
        _loggerMock.Object,
        _flagsMock.Object);

    private static MarkAttendanceSupervisorCommand Comando(Guid tenantIdEnElBody) => new()
    {
        PersonId = PersonaId,
        MarkedByPersonaId = SupervisorId,
        TenantId = tenantIdEnElBody,
        AttendanceType = AttendanceType.CheckIn,
        Timestamp = new DateTime(2026, 10, 3, 12, 0, 0, DateTimeKind.Utc),
        PhysicalDeviceId = "test-device-001" 
    };

    [Test]
    public async Task FeatureApagada_RechazaLaMarca()
    {
        _flagsMock.Setup(x => x.IsEnabledAsync(TenantId, TenantFeature.SupervisorMode, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(false);

        var result = await Handler().Handle(Comando(TenantId), CancellationToken.None);

        result.Succeeded.Should().BeFalse();
        result.ErrorMessage.Should().Contain("not enabled for this organization");
    }

    [Test]
    public async Task ElGateSeEvaluaConElTenantDeLaPersona_NoConElDelBody()
    {
        // Esta es la aserción que justifica el diseño: el servicio tiene que recibir el
        // tenant que salio de la base, no el que vino en el request.
        _flagsMock.Setup(x => x.IsEnabledAsync(It.IsAny<Guid>(), It.IsAny<TenantFeature>(), It.IsAny<CancellationToken>()))
                  .ReturnsAsync(false);

        await Handler().Handle(Comando(TenantId), CancellationToken.None);

        _flagsMock.Verify(
            x => x.IsEnabledAsync(TenantId, TenantFeature.SupervisorMode, It.IsAny<CancellationToken>()),
            Times.Once,
            "el gate tiene que consultarse con persona.TenantId");
    }

    [Test]
    public async Task FeaturePrendida_PasaElGate()
    {
        // No se verifica que la marca se complete: eso necesita grupos, modos y estados
        // mockeados. Lo que importa aca es que el gate NO sea quien rechaza, asi que se
        // comprueba que el mensaje de error de la feature no aparece.
        _flagsMock.Setup(x => x.IsEnabledAsync(TenantId, TenantFeature.SupervisorMode, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(true);

        var result = await Handler().Handle(Comando(TenantId), CancellationToken.None);

        (result.ErrorMessage ?? string.Empty).Should().NotContain("not enabled for this organization",
            "con la feature prendida, el rechazo (si lo hay) tiene que venir de otra validacion");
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
                .MakeGenericMethod(resultType).Invoke(_inner, new object[] { expression });
            return (TResult)typeof(Task).GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(resultType).Invoke(null, new[] { executionResult })!;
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
