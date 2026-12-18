using System.Linq.Expressions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Services.DeviceAttendance;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.DeviceAttendance;

/// <summary>
/// La cola de resumenes pendientes, que los webhooks ANONIMOS de los relojes disparan.
///
/// POR QUE ESTO TIENE TESTS: tenia DOS bugs y los dos se veian en una sola lectura del metodo.
///
///   1. No estaba acotado por empresa. Era un `_db.DirtySummaries.ToListAsync()` pelado sobre
///      toda la tabla, y al final un `RemoveRange` sobre esa misma lista completa. Asi que un
///      fichaje en la empresa A recalculaba los resumenes de la B y despues le vaciaba la cola.
///      Lo dispara un endpoint anonimo, o sea que cualquiera con la ApiKey de un reloj podia
///      forzar trabajo y borrar estado en empresas ajenas.
///
///   2. Borraba TAMBIEN los que habian fallado. El try/catch contaba el error y seguia, pero el
///      RemoveRange se llevaba todo: un recalculo que fallaba perdia su marcador y ese dia no
///      volvia a recalcularse NUNCA. El pendiente existe justamente para poder reintentar.
///
/// El segundo es el que mas me importa fijar con un test: es silencioso, no deja rastro en los
/// datos, y el sintoma aparece semanas despues como un dia sin horas.
/// </summary>
[TestFixture]
public class DirtySummaryProcessorTests
{
    private static readonly Guid EmpresaA = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid EmpresaB = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");
    private static readonly Guid PersonaDeA = Guid.Parse("11111111-0000-0000-0000-000000000001");
    private static readonly Guid OtraDeA = Guid.Parse("11111111-0000-0000-0000-000000000002");
    private static readonly Guid PersonaDeB = Guid.Parse("22222222-0000-0000-0000-000000000001");
    private static readonly DateOnly Dia = new(2026, 10, 12);

    private List<DirtySummary> _cola = null!;
    private List<DirtySummary> _borrados = null!;
    private Mock<IApplicationDbContext> _contexto = null!;
    private Mock<IDailyAttendanceService> _resumenes = null!;
    private DirtySummaryProcessor _procesador = null!;

    [SetUp]
    public void SetUp()
    {
        _cola = new List<DirtySummary>
        {
            new() { DirtySummaryId = Guid.NewGuid(), PersonaId = PersonaDeA, WorkDate = Dia },
            new() { DirtySummaryId = Guid.NewGuid(), PersonaId = OtraDeA, WorkDate = Dia },
            new() { DirtySummaryId = Guid.NewGuid(), PersonaId = PersonaDeB, WorkDate = Dia }
        };

        var personas = new List<Persona>
        {
            NuevaPersona(PersonaDeA, EmpresaA),
            NuevaPersona(OtraDeA, EmpresaA),
            NuevaPersona(PersonaDeB, EmpresaB)
        };

        _borrados = new List<DirtySummary>();

        var colaMock = MockDbSet(_cola);
        colaMock.Setup(d => d.RemoveRange(It.IsAny<IEnumerable<DirtySummary>>()))
            .Callback<IEnumerable<DirtySummary>>(xs => _borrados.AddRange(xs));

        _contexto = new Mock<IApplicationDbContext>();
        _contexto.Setup(c => c.DirtySummaries).Returns(colaMock.Object);
        _contexto.Setup(c => c.Personas).Returns(MockDbSet(personas).Object);
        _contexto.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _resumenes = new Mock<IDailyAttendanceService>();
        _procesador = new DirtySummaryProcessor(
            _contexto.Object, _resumenes.Object, new Mock<IAppLogger>().Object);
    }

    [Test]
    public async Task SoloRecalculaLasPersonasDeLaEmpresaQueSePide()
    {
        await _procesador.ProcessDirtySummariesAsync(EmpresaA);

        _resumenes.Verify(s => s.RecalculateSummaryAsync(PersonaDeA, Dia, It.IsAny<CancellationToken>()), Times.Once);
        _resumenes.Verify(s => s.RecalculateSummaryAsync(OtraDeA, Dia, It.IsAny<CancellationToken>()), Times.Once);
        _resumenes.Verify(s => s.RecalculateSummaryAsync(PersonaDeB, Dia, It.IsAny<CancellationToken>()), Times.Never,
            "la persona de la OTRA empresa no se toca: esto lo dispara un webhook anonimo");
    }

    [Test]
    public async Task NoBorraLaColaDeLaOtraEmpresa()
    {
        await _procesador.ProcessDirtySummariesAsync(EmpresaA);

        _borrados.Should().HaveCount(2);
        _borrados.Should().NotContain(d => d.PersonaId == PersonaDeB,
            "antes el RemoveRange era sobre la tabla completa y le vaciaba la cola a la otra empresa");
    }

    [Test]
    public async Task UnRecalculoQueFallaSIGUEPendiente()
    {
        // EL TEST QUE MAS IMPORTA. Antes el RemoveRange se llevaba todo, incluidos los que
        // habian lanzado: ese dia no volvia a recalcularse nunca y el sintoma aparecia semanas
        // despues como un dia sin horas.
        _resumenes
            .Setup(s => s.RecalculateSummaryAsync(PersonaDeA, Dia, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("se cayo el recalculo"));

        await _procesador.ProcessDirtySummariesAsync(EmpresaA);

        _borrados.Should().NotContain(d => d.PersonaId == PersonaDeA,
            "el pendiente existe para poder reintentar: si se borra, el reintento no ocurre");
        _borrados.Should().Contain(d => d.PersonaId == OtraDeA,
            "y el que SI salio bien se borra igual, para no recalcularlo de nuevo");
    }

    [Test]
    public async Task UnErrorNoInterrumpeElResto()
    {
        _resumenes
            .Setup(s => s.RecalculateSummaryAsync(PersonaDeA, Dia, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("se cayo"));

        var acto = async () => await _procesador.ProcessDirtySummariesAsync(EmpresaA);

        await acto.Should().NotThrowAsync();
        _resumenes.Verify(s => s.RecalculateSummaryAsync(OtraDeA, Dia, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task SinPendientesDeEsaEmpresaNoHaceNada()
    {
        var vacia = Guid.Parse("cccccccc-0000-0000-0000-000000000003");

        await _procesador.ProcessDirtySummariesAsync(vacia);

        _resumenes.Verify(
            s => s.RecalculateSummaryAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _borrados.Should().BeEmpty();
    }

    [Test]
    public async Task LaMismaPersonaYDiaRepetidosSeRecalculanUnaSolaVez()
    {
        _cola.Add(new DirtySummary { DirtySummaryId = Guid.NewGuid(), PersonaId = PersonaDeA, WorkDate = Dia });

        await _procesador.ProcessDirtySummariesAsync(EmpresaA);

        _resumenes.Verify(
            s => s.RecalculateSummaryAsync(PersonaDeA, Dia, It.IsAny<CancellationToken>()),
            Times.Once, "recalcular dos veces lo mismo es trabajo al vacio");
        _borrados.Count(d => d.PersonaId == PersonaDeA).Should().Be(2,
            "pero las DOS filas duplicadas se borran");
    }

    private static Persona NuevaPersona(Guid id, Guid tenantId) => new()
    {
        PersonaId = id,
        TenantId = tenantId,
        FirstName = "Prueba",
        LastName = "Prueba"
    };

    private static Mock<DbSet<T>> MockDbSet<T>(List<T> data) where T : class
    {
        var queryable = data.AsQueryable();
        var mockSet = new Mock<DbSet<T>>();

        mockSet.As<IAsyncEnumerable<T>>()
            .Setup(m => m.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(() => new EnumeradorAsync<T>(data.AsQueryable().GetEnumerator()));

        mockSet.As<IQueryable<T>>().Setup(m => m.Provider)
            .Returns(() => new ProveedorAsync<T>(data.AsQueryable().Provider));
        mockSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(() => data.AsQueryable().Expression);
        mockSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(queryable.ElementType);
        mockSet.As<IQueryable<T>>().Setup(m => m.GetEnumerator()).Returns(() => data.GetEnumerator());

        return mockSet;
    }
}

internal class ProveedorAsync<TEntity> : IAsyncQueryProvider
{
    private readonly IQueryProvider _inner;

    internal ProveedorAsync(IQueryProvider inner) => _inner = inner;

    public IQueryable CreateQuery(Expression expression) => new QueryableAsync<TEntity>(expression);

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression) =>
        new QueryableAsync<TElement>(_inner, expression);

    public object? Execute(Expression expression) => _inner.Execute(expression);

    public TResult Execute<TResult>(Expression expression) => _inner.Execute<TResult>(expression);

    public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
    {
        var tipoEsperado = typeof(TResult).GetGenericArguments()[0];
        var resultado = typeof(IQueryProvider)
            .GetMethods()
            .First(m => m.Name == nameof(IQueryProvider.Execute) && m.IsGenericMethod)
            .MakeGenericMethod(tipoEsperado)
            .Invoke(_inner, new object[] { expression });

        return (TResult)typeof(Task)
            .GetMethod(nameof(Task.FromResult))!
            .MakeGenericMethod(tipoEsperado)
            .Invoke(null, new[] { resultado })!;
    }
}

internal class QueryableAsync<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
{
    public QueryableAsync(Expression expression) : base(expression) { }
    public QueryableAsync(IQueryProvider provider, Expression expression) : base(expression)
        => Provider = new ProveedorAsync<T>(provider);

    public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        => new EnumeradorAsync<T>(this.AsEnumerable().GetEnumerator());

    IQueryProvider IQueryable.Provider => Provider ?? new ProveedorAsync<T>(this);

    private IQueryProvider? Provider { get; }
}

internal class EnumeradorAsync<T> : IAsyncEnumerator<T>
{
    private readonly IEnumerator<T> _inner;

    public EnumeradorAsync(IEnumerator<T> inner) => _inner = inner;

    public T Current => _inner.Current;

    public ValueTask<bool> MoveNextAsync() => new(_inner.MoveNext());

    public ValueTask DisposeAsync()
    {
        _inner.Dispose();
        return ValueTask.CompletedTask;
    }
}
