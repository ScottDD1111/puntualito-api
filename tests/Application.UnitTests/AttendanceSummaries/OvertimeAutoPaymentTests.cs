using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Infrastructure.Services.Schedule;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;
using System.Linq.Expressions;

namespace CleanArchitecture.Application.UnitTests.AttendanceSummaries;

/// <summary>
/// La matriz de pago de horas extra. Esta es la parte del sistema donde un error no da
/// una pantalla fea: da un sueldo mal liquidado.
///
/// No son dos interruptores sino CUATRO, y tres ya existian antes de los feature flags:
///   - Tenant.OvertimeEnabled           -> apaga el pago por completo
///   - Tenant.OvertimeMinimumMinutes     -> por debajo del minimo no se paga
///   - Tenant.OvertimePaymentMode        -> TrackOnly fuerza pago cero
///   - Tenant.OvertimeRequiresApproval   -> si no, se auto-aprueba
/// mas el redondeo, que puede mover el valor final.
///
/// Contrato: docs/07-contrato-feature-flags.md seccion 5 (carpeta padre).
/// </summary>
[TestFixture]
public class OvertimeAutoPaymentTests
{
    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<IScheduleResolutionService> _scheduleMock = null!;
    private Mock<IAppLogger> _loggerMock = null!;
    private DailyAttendanceService _service = null!;

    private readonly Guid _tenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly Guid _personId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly Guid _shiftId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly DateOnly WorkDate = new(2026, 9, 21);

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _scheduleMock = new Mock<IScheduleResolutionService>();
        _loggerMock = new Mock<IAppLogger>();
        _service = new DailyAttendanceService(_contextMock.Object, _scheduleMock.Object, _loggerMock.Object);

        _contextMock.Setup(x => x.Personas).Returns(Mock_(new List<Persona>
        {
            new() { PersonaId = _personId, TenantId = _tenantId, FirstName = "Juan", LastName = "Perez", IsActive = true }
        }).Object);
        _contextMock.Setup(x => x.DailyAttendanceSummaries).Returns(Mock_(new List<DailyAttendanceSummary>()).Object);
        _contextMock.Setup(x => x.ShiftTemplates).Returns(Mock_(new List<ShiftTemplate>()).Object);
        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        // Turno 08:00-17:00, marcas 08:00-17:30 => 30 minutos de overtime post.
        _scheduleMock.Setup(x => x.ResolveScheduleAsync(_personId, WorkDate, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResolvedScheduleDto
            {
                ShiftTemplateId = _shiftId, ShiftName = "Oficina", ShiftCode = "OFI",
                ExpectedStartTime = new TimeOnly(8, 0), ExpectedEndTime = new TimeOnly(17, 0),
                EntryToleranceMinutes = 10, ExitToleranceMinutes = 10, BreakMinutes = 0,
                RateMultiplier = 1.0m, IsFlexible = false, MinHoursRequired = 8m,
                ResolutionSource = "GROUP", SourceAssignmentId = Guid.NewGuid()
            });

        SetupAttendances(new TimeOnly(8, 0), new TimeOnly(17, 30));
    }

    private void SetupAttendances(TimeOnly entrada, TimeOnly salida)
    {
        _contextMock.Setup(x => x.Attendances).Returns(Mock_(new List<Attendance>
        {
            Marca(entrada, AttendanceType.CheckIn),
            Marca(salida, AttendanceType.CheckOut)
        }).Object);
    }

    private Attendance Marca(TimeOnly hora, AttendanceType tipo) => new()
    {
        AttendanceId = Guid.NewGuid(), PersonaId = _personId, TenantId = _tenantId,
        Timestamp = WorkDate.ToDateTime(hora), AttendanceType = tipo,
        Status = AttendanceStatus.Synced, Archived = false, ModeId = 1,
        PhysicalDeviceId = "dev-001"
    };

    /// <summary>Configura la politica del tenant. Timezone UTC para que no haya desplazamiento.</summary>
    private void Politica(
        bool overtimeEnabled = true,
        int minimumMinutes = 0,
        OvertimePaymentMode paymentMode = OvertimePaymentMode.Automatic,
        bool requiresApproval = false,
        int roundingMinutes = 1,
        OvertimeRoundingMode roundingMode = OvertimeRoundingMode.Floor,
        int autoApproveThreshold = 0)
    {
        _contextMock.Setup(x => x.Tenants).Returns(Mock_(new List<Tenant>
        {
            new()
            {
                TenantId = _tenantId, TenantCode = "T", Name = "T", Timezone = "UTC",
                OvertimeEnabled = overtimeEnabled,
                OvertimeMinimumMinutes = minimumMinutes,
                OvertimePaymentMode = paymentMode,
                OvertimeRequiresApproval = requiresApproval,
                OvertimeRoundingMinutes = roundingMinutes,
                OvertimeRoundingMode = roundingMode,
                OvertimeAutoApproveThresholdMinutes = autoApproveThreshold
            }
        }).Object);
    }

    private Task<DailyAttendanceSummary> Calcular() =>
        _service.RecalculateSummaryAsync(_personId, WorkDate);

    // ---------- el camino feliz de v1 ----------

    [Test]
    public async Task Automatico_SinMinimo_PagaYAutoAprueba()
    {
        Politica();

        var s = await Calcular();

        s.MinutesOvertime.Should().Be(30);
        s.MinutesOvertimePayable.Should().Be(30);
        s.OvertimeApproved.Should().BeTrue();
        s.MinutesOvertimeApproved.Should().Be(30);
        s.HasPendingOvertimeApproval.Should().BeFalse();
        s.MinutesWorked.Should().Be(540 + 30, "las extras aprobadas entran en las horas trabajadas");
    }

    // ---------- los tres interruptores que apagan el pago ----------

    [Test]
    public async Task OvertimeEnabledApagado_NoPagaNada()
    {
        Politica(overtimeEnabled: false);

        var s = await Calcular();

        s.MinutesOvertime.Should().Be(30, "los minutos se siguen MIDIENDO");
        s.MinutesOvertimePayable.Should().Be(0, "pero no se pagan");
        s.MinutesWorked.Should().Be(540);
    }

    [Test]
    public async Task TrackOnly_MideSinPagarYSinDejarPendiente()
    {
        Politica(paymentMode: OvertimePaymentMode.TrackOnly);

        var s = await Calcular();

        s.MinutesOvertime.Should().Be(30);
        s.MinutesOvertimePayable.Should().Be(0);
        s.HasPendingOvertimeApproval.Should().BeFalse(
            "TrackOnly es una decision tomada: no genera trabajo de aprobacion");
    }

    [Test]
    public async Task PorDebajoDelMinimo_NoPaga()
    {
        Politica(minimumMinutes: 45);

        var s = await Calcular();

        s.MinutesOvertime.Should().Be(30);
        s.MinutesOvertimePayable.Should().Be(0);
        s.OvertimeBelowMinimumThreshold.Should().BeTrue();
    }

    [Test]
    public async Task ExactamenteElMinimo_SiPaga()
    {
        // El borde: la condicion es "<", no "<=".
        Politica(minimumMinutes: 30);

        var s = await Calcular();

        s.MinutesOvertimePayable.Should().Be(30);
        s.OvertimeBelowMinimumThreshold.Should().BeFalse();
    }

    // ---------- redondeo ----------

    // Bloques de 15 minutos. Dos entradas distintas a proposito:
    //   35 min -> Nearest cae HACIA ABAJO (coincide con Floor)
    //   40 min -> Nearest cae HACIA ARRIBA (coincide con Ceiling)
    //
    // Con un solo valor el test no distinguiria Nearest de los otros dos. Y vale aclarar
    // que Nearest NUNCA da un tercer valor: siempre elige uno de los dos bloques
    // adyacentes, asi que los tres modos no pueden diferir entre si al mismo tiempo.
    [TestCase(35, OvertimeRoundingMode.Floor, 30)]
    [TestCase(35, OvertimeRoundingMode.Nearest, 30)]
    [TestCase(35, OvertimeRoundingMode.Ceiling, 45)]
    [TestCase(40, OvertimeRoundingMode.Floor, 30)]
    [TestCase(40, OvertimeRoundingMode.Nearest, 45)]
    [TestCase(40, OvertimeRoundingMode.Ceiling, 45)]
    public async Task ElRedondeoMueveElValorPagable(int minutosExtra, OvertimeRoundingMode modo, int esperado)
    {
        SetupAttendances(new TimeOnly(8, 0), new TimeOnly(17, 0).AddMinutes(minutosExtra));
        Politica(roundingMinutes: 15, roundingMode: modo);

        var s = await Calcular();

        s.MinutesOvertime.Should().Be(minutosExtra, "los minutos crudos no se redondean");
        s.MinutesOvertimePayable.Should().Be(esperado, "el redondeo se aplica al valor PAGABLE");
    }

    // ---------- aprobacion manual y umbral ----------

    [Test]
    public async Task RequiereAprobacion_QuedaPendiente()
    {
        Politica(paymentMode: OvertimePaymentMode.RequiresApproval, requiresApproval: true);

        var s = await Calcular();

        s.MinutesOvertimePayable.Should().Be(30);
        s.OvertimeApproved.Should().BeFalse();
        s.HasPendingOvertimeApproval.Should().BeTrue();
        s.MinutesWorked.Should().Be(540, "hasta que no se apruebe, las extras no cuentan");
    }

    [Test]
    public async Task DentroDelUmbralDeAutoAprobacion_SeAprobaSolo()
    {
        Politica(paymentMode: OvertimePaymentMode.RequiresApproval, requiresApproval: true,
                 autoApproveThreshold: 60);

        var s = await Calcular();

        s.OvertimeApproved.Should().BeTrue("30 min esta por debajo del umbral de 60");
        s.MinutesOvertimeApproved.Should().Be(30);
        s.HasPendingOvertimeApproval.Should().BeFalse();
    }

    // ---------- comportamiento encontrado, documentado a proposito ----------

    [Test]
    public async Task PorDebajoDelMinimo_QuedaPendienteAunqueNoHayaNadaQuePagar()
    {
        // HALLAZGO, no es lo que uno esperaria: con la politica en Automatic y los minutos
        // por debajo del minimo, el resumen queda en HasPendingOvertimeApproval = true
        // aunque MinutesOvertimePayable sea 0.
        //
        // O sea que aparece en la pantalla de aprobaciones un item que, si se aprueba,
        // paga cero. Y con el flag de aprobacion APAGADO, queda pendiente para siempre
        // sin pantalla donde resolverlo.
        //
        // Consecuencia para el backfill de la task 014: estos resumenes cumplen la
        // condicion de busqueda SIEMPRE, asi que cada apagado del flag los vuelve a
        // reprocesar. Es inofensivo (el recalculo los deja igual) pero es trabajo inutil
        // y el conteo que se le reporta al admin los cuenta.
        //
        // Este test no valida que el comportamiento sea CORRECTO: lo fija para que un
        // cambio futuro sea deliberado y no accidental. Ver la nota en la task 015.
        Politica(minimumMinutes: 45, paymentMode: OvertimePaymentMode.Automatic);

        var s = await Calcular();

        s.MinutesOvertimePayable.Should().Be(0);
        s.HasPendingOvertimeApproval.Should().BeTrue(
            "comportamiento actual: queda pendiente aunque no haya nada que pagar");
    }

    // ---------- helper de mock de DbSet ----------

    private static Mock<DbSet<T>> Mock_<T>(List<T> data) where T : class
    {
        var q = data.AsQueryable();
        var m = new Mock<DbSet<T>>();
        m.As<IAsyncEnumerable<T>>().Setup(x => x.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(() => new E<T>(data.GetEnumerator()));
        m.As<IQueryable<T>>().Setup(x => x.Provider).Returns(new P<T>(q.Provider));
        m.As<IQueryable<T>>().Setup(x => x.Expression).Returns(q.Expression);
        m.As<IQueryable<T>>().Setup(x => x.ElementType).Returns(q.ElementType);
        m.As<IQueryable<T>>().Setup(x => x.GetEnumerator()).Returns(() => data.GetEnumerator());
        return m;
    }

    private class P<TE> : IAsyncQueryProvider
    {
        private readonly IQueryProvider _i;
        internal P(IQueryProvider i) => _i = i;
        public IQueryable CreateQuery(Expression e) => new Q<TE>(e);
        public IQueryable<TEl> CreateQuery<TEl>(Expression e) => new Q<TEl>(e);
        public object? Execute(Expression e) => _i.Execute(e);
        public TR Execute<TR>(Expression e) => _i.Execute<TR>(e);
        public TR ExecuteAsync<TR>(Expression e, CancellationToken ct = default)
        {
            var rt = typeof(TR).GetGenericArguments()[0];
            var r = typeof(IQueryProvider)
                .GetMethod(nameof(IQueryProvider.Execute), genericParameterCount: 1, types: new[] { typeof(Expression) })!
                .MakeGenericMethod(rt).Invoke(_i, new object[] { e });
            return (TR)typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(rt).Invoke(null, new[] { r })!;
        }
    }

    private class Q<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public Q(IEnumerable<T> e) : base(e) { }
        public Q(Expression e) : base(e) { }
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken ct = default) => new E<T>(this.AsEnumerable().GetEnumerator());
        IQueryProvider IQueryable.Provider => new P<T>(this);
    }

    private class E<T> : IAsyncEnumerator<T>
    {
        private readonly IEnumerator<T> _i;
        public E(IEnumerator<T> i) => _i = i;
        public T Current => _i.Current;
        public ValueTask<bool> MoveNextAsync() => new(_i.MoveNext());
        public ValueTask DisposeAsync() { _i.Dispose(); return new ValueTask(); }
    }
}
