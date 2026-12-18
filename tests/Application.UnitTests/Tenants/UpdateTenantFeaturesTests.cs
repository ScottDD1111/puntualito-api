using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Tenants.Commands.UpdateTenantFeatures;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;
using System.Linq.Expressions;

namespace CleanArchitecture.Application.UnitTests.Tenants;

/// <summary>
/// Contrato: docs/07-contrato-feature-flags.md secciones 5 y 8 (carpeta padre).
///
/// Lo que se cubre aca es lo que puede romper una empresa en produccion: apagar una
/// feature que otra cosa necesita, y la coherencia entre el flag de aprobacion de horas
/// extra y la politica de pago. Esa segunda parte toca plata.
/// </summary>
[TestFixture]
public class UpdateTenantFeaturesTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111");
    private static readonly Guid SuperAdminId = Guid.Parse("bbbbbbbb-2222-2222-2222-222222222222");

    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<ICurrentUserService> _currentUserMock = null!;
    private Mock<IRolePermissionService> _permissionsMock = null!;
    private Mock<IAppLogger> _loggerMock = null!;
    private Mock<IDailyAttendanceService> _dailyMock = null!;
    private Mock<IDeviceAttendanceProcessor> _deviceMock = null!;
    private List<Guid> _logsProcesados = null!;
    private Tenant _tenant = null!;
    private List<(Guid PersonaId, DateOnly WorkDate)> _recalculados = null!;

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _currentUserMock = new Mock<ICurrentUserService>();
        _permissionsMock = new Mock<IRolePermissionService>();
        _loggerMock = new Mock<IAppLogger>();
        _dailyMock = new Mock<IDailyAttendanceService>();
        _deviceMock = new Mock<IDeviceAttendanceProcessor>();
        _logsProcesados = new List<Guid>();
        _deviceMock.Setup(x => x.ProcessRawLogAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
                   .Callback<Guid, CancellationToken>((id, _) => _logsProcesados.Add(id))
                   .Returns(Task.CompletedTask);
        _recalculados = new List<(Guid, DateOnly)>();

        // Se captura a quien se le recalculo: el conteo del resultado podria ser correcto
        // por casualidad, lo que importa es QUE dias se reprocesaron.
        _dailyMock.Setup(x => x.RecalculateSummaryAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
                  .Callback<Guid, DateOnly, CancellationToken>((p, d, _) => _recalculados.Add((p, d)))
                  .ReturnsAsync(new DailyAttendanceSummary());

        _currentUserMock.Setup(x => x.PersonaId).Returns(SuperAdminId.ToString());
        _permissionsMock.Setup(x => x.HasRoleAsync(SuperAdminId, "SUPER_ADMIN")).ReturnsAsync(true);

        _tenant = new Tenant
        {
            TenantId = TenantId,
            TenantCode = "TEST",
            Name = "Test",
            SupervisorModeEnabled = true,
            BiometricDevicesEnabled = true,
            OvertimeApprovalWorkflowEnabled = true,
            OvertimeRequiresApproval = true,
            OvertimePaymentMode = OvertimePaymentMode.RequiresApproval,
            OvertimeEnabled = true,
            OvertimeMinimumMinutes = 15
        };

        _contextMock.Setup(x => x.Tenants).Returns(Mock_(new List<Tenant> { _tenant }).Object);
        _contextMock.Setup(x => x.Groups).Returns(Mock_(new List<Group>()).Object);
        _contextMock.Setup(x => x.Devices).Returns(Mock_(new List<Device>()).Object);
        _contextMock.Setup(x => x.Modes).Returns(Mock_(new List<Mode>
        {
            new() { ModeId = 2, ModeKey = "SUPERVISOR_ASSISTED", Name = "Supervisado", RequiredCapabilities = "[]" }
        }).Object);
        _contextMock.Setup(x => x.TenantModes).Returns(Mock_(new List<TenantMode>()).Object);
        _contextMock.Setup(x => x.DailyAttendanceSummaries).Returns(Mock_(new List<DailyAttendanceSummary>()).Object);
        _contextMock.Setup(x => x.DeviceRawLogs).Returns(Mock_(new List<DeviceRawLog>()).Object);
        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    /// <summary>Resumenes del tenant con el estado de aprobacion que se indique.</summary>
    private void SetupSummaries(params (bool pendiente, Guid? aprobadoPor)[] estados)
    {
        var lista = estados.Select((e, i) => new DailyAttendanceSummary
        {
            DailyAttendanceSummaryId = Guid.NewGuid(),
            TenantId = TenantId,
            PersonaId = Guid.Parse($"cccccccc-0000-0000-0000-{i:D12}"),
            WorkDate = new DateOnly(2026, 9, 20 + i),
            HasPendingOvertimeApproval = e.pendiente,
            OvertimeApprovedByPersonaId = e.aprobadoPor
        }).ToList();

        _contextMock.Setup(x => x.DailyAttendanceSummaries).Returns(Mock_(lista).Object);
    }

    private UpdateTenantFeaturesCommandHandler Handler() => new(
        _contextMock.Object, _currentUserMock.Object, _permissionsMock.Object,
        _loggerMock.Object, _dailyMock.Object, _deviceMock.Object);

    private Task<UpdateTenantFeaturesResult> Ejecutar(UpdateTenantFeaturesCommand cmd) =>
        Handler().Handle(cmd with { TenantId = TenantId }, CancellationToken.None);

    // ---------- permisos ----------

    [Test]
    public async Task UnAdminComun_NoPuedeCambiarFlags()
    {
        _permissionsMock.Setup(x => x.HasRoleAsync(SuperAdminId, "SUPER_ADMIN")).ReturnsAsync(false);

        var acto = async () => await Ejecutar(new UpdateTenantFeaturesCommand { LaborCosts = false });

        await acto.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    // ---------- el nudo de las horas extra ----------

    [Test]
    public async Task ApagarElWorkflow_PasaLaPoliticaAPagoAutomatico()
    {
        // Si el flag se apagara sin tocar la politica, las horas extra quedarian esperando
        // una aprobacion que ya no tiene pantalla: no se pagarian nunca.
        var result = await Ejecutar(new UpdateTenantFeaturesCommand { OvertimeApprovalWorkflow = false });

        result.IsSuccess.Should().BeTrue();
        _tenant.OvertimeRequiresApproval.Should().BeFalse();
        _tenant.OvertimePaymentMode.Should().Be(OvertimePaymentMode.Automatic);
    }

    [Test]
    public async Task ApagarElWorkflow_RespetaUnTrackOnlyDeliberado()
    {
        // "No pago extras" y "no tengo pantallas de aprobacion" son decisiones distintas.
        _tenant.OvertimePaymentMode = OvertimePaymentMode.TrackOnly;

        var result = await Ejecutar(new UpdateTenantFeaturesCommand { OvertimeApprovalWorkflow = false });

        result.IsSuccess.Should().BeTrue();
        _tenant.OvertimePaymentMode.Should().Be(OvertimePaymentMode.TrackOnly,
            "el cliente eligio no pagar extras y el flag no debe revertir esa decision");
    }

    [Test]
    public async Task TogglearElWorkflow_NoTocaOvertimeEnabledNiElMinimo()
    {
        // Son politica del cliente, no consecuencia de este flag.
        await Ejecutar(new UpdateTenantFeaturesCommand { OvertimeApprovalWorkflow = false });

        _tenant.OvertimeEnabled.Should().BeTrue();
        _tenant.OvertimeMinimumMinutes.Should().Be(15);
    }

    // ---------- validaciones de apagado ----------

    [Test]
    public async Task ApagarModoSupervisor_ConUnGrupoUsandolo_EsRechazadoNombrandoElGrupo()
    {
        _contextMock.Setup(x => x.Groups).Returns(Mock_(new List<Group>
        {
            new()
            {
                GroupId = Guid.NewGuid(), TenantId = TenantId, Name = "Obra Centro",
                ModeKey = "SUPERVISOR_ASSISTED", DirectorPersonaId = SuperAdminId,
                IsActive = true, Archived = false
            }
        }).Object);

        var result = await Ejecutar(new UpdateTenantFeaturesCommand { SupervisorMode = false });

        result.IsSuccess.Should().BeFalse();
        result.Blockers.Should().ContainSingle()
              .Which.Should().Contain("Obra Centro",
                  "el mensaje tiene que nombrar el grupo: 'hay grupos usandolo' obliga al " +
                  "admin a buscar cuales, y la pantalla de grupos no filtra por modo");
        _tenant.SupervisorModeEnabled.Should().BeTrue("un rechazo no debe escribir nada");
    }

    [Test]
    public async Task ApagarDispositivos_ConUnTerminalActivo_EsRechazado()
    {
        _contextMock.Setup(x => x.Devices).Returns(Mock_(new List<Device>
        {
            new()
            {
                DeviceId = Guid.NewGuid(), TenantId = TenantId, PhysicalDeviceId = "ZK-001",
                Name = "Reloj", DeviceType = "TERMINAL", Platform = "ZKTeco", Model = "iClock",
                IsActive = true, Archived = false
            }
        }).Object);

        var result = await Ejecutar(new UpdateTenantFeaturesCommand { BiometricDevices = false });

        result.IsSuccess.Should().BeFalse();
        result.Blockers.Should().ContainSingle().Which.Should().Contain("ZK-001");
        _tenant.BiometricDevicesEnabled.Should().BeTrue();
    }

    [Test]
    public async Task DosBloqueantes_SeReportanLosDosJuntos()
    {
        // Si se reportara solo el primero, el admin arregla uno, reintenta, y descubre el
        // otro. Con dos features bloqueadas tiene que verlos de una.
        _contextMock.Setup(x => x.Groups).Returns(Mock_(new List<Group>
        {
            new()
            {
                GroupId = Guid.NewGuid(), TenantId = TenantId, Name = "Obra Centro",
                ModeKey = "SUPERVISOR_ASSISTED", DirectorPersonaId = SuperAdminId,
                IsActive = true, Archived = false
            }
        }).Object);
        _contextMock.Setup(x => x.Devices).Returns(Mock_(new List<Device>
        {
            new()
            {
                DeviceId = Guid.NewGuid(), TenantId = TenantId, PhysicalDeviceId = "ZK-001",
                Name = "Reloj", DeviceType = "TERMINAL", Platform = "ZKTeco", Model = "iClock",
                IsActive = true, Archived = false
            }
        }).Object);

        var result = await Ejecutar(new UpdateTenantFeaturesCommand
        {
            SupervisorMode = false,
            BiometricDevices = false
        });

        result.IsSuccess.Should().BeFalse();
        result.Blockers.Should().HaveCount(2);
    }

    [Test]
    public async Task UnFlagEnNull_NoSeToca()
    {
        // null significa "no tocar": el panel puede mandar un solo flag sin reenviar todo.
        await Ejecutar(new UpdateTenantFeaturesCommand { LaborCosts = false });

        _tenant.SupervisorModeEnabled.Should().BeTrue();
        _tenant.BiometricDevicesEnabled.Should().BeTrue();
        _tenant.LaborCostsEnabled.Should().BeFalse();
    }

    // ---------- backfill de overtime: la parte que toca plata ----------

    [Test]
    public async Task ApagarElWorkflow_ReprocesaLosResumenesPendientes()
    {
        // Sin esto, esos dias quedan con MinutesOvertimePayable calculado y
        // MinutesOvertimeApproved en cero: horas trabajadas que nunca se pagan, y nada
        // vuelve a mirarlas porque GetGroupDetailQuery solo recalcula los dias SIN resumen.
        SetupSummaries((pendiente: true, aprobadoPor: null),
                       (pendiente: true, aprobadoPor: null),
                       (pendiente: true, aprobadoPor: null));

        var result = await Ejecutar(new UpdateTenantFeaturesCommand
        {
            OvertimeApprovalWorkflow = false,
            BackfillFrom = new DateOnly(2026, 1, 1)
        });

        result.IsSuccess.Should().BeTrue();
        result.ReprocessedSummaries.Should().Be(3);
        _recalculados.Should().HaveCount(3);
    }

    [Test]
    public async Task NoToca_LosResumenesConDecisionHumana()
    {
        var aprobador = Guid.Parse("dddddddd-0000-0000-0000-000000000001");

        SetupSummaries(
            (pendiente: true,  aprobadoPor: null),      // pendiente: SI se reprocesa
            (pendiente: false, aprobadoPor: aprobador), // aprobado a mano: NO
            (pendiente: false, aprobadoPor: aprobador), // rechazado a mano: NO
            (pendiente: true,  aprobadoPor: aprobador)  // pendiente pero ya decidido: NO
        );

        var result = await Ejecutar(new UpdateTenantFeaturesCommand
        {
            OvertimeApprovalWorkflow = false,
            BackfillFrom = new DateOnly(2026, 1, 1)
        });

        result.ReprocessedSummaries.Should().Be(1,
            "una aprobacion o un rechazo explicito son decisiones humanas y el backfill " +
            "no las puede pisar");
    }

    [Test]
    public async Task ElBackfill_EsIdempotente()
    {
        // Correrlo dos veces no debe duplicar nada. Despues del primer pase los resumenes
        // dejan de cumplir la condicion de busqueda; aca se simula ese estado.
        SetupSummaries((pendiente: true, aprobadoPor: null));

        var primero = await Ejecutar(new UpdateTenantFeaturesCommand
        {
            OvertimeApprovalWorkflow = false, BackfillFrom = new DateOnly(2026, 1, 1)
        });
        primero.ReprocessedSummaries.Should().Be(1);

        // Segundo pase con los resumenes ya resueltos.
        SetupSummaries((pendiente: false, aprobadoPor: null));
        _recalculados.Clear();

        var segundo = await Ejecutar(new UpdateTenantFeaturesCommand
        {
            OvertimeApprovalWorkflow = false, BackfillFrom = new DateOnly(2026, 1, 1)
        });

        segundo.ReprocessedSummaries.Should().Be(0);
        _recalculados.Should().BeEmpty();
    }

    [Test]
    public async Task ElBackfill_RespetaElRangoDeFechas()
    {
        SetupSummaries((pendiente: true, aprobadoPor: null),
                       (pendiente: true, aprobadoPor: null),
                       (pendiente: true, aprobadoPor: null));

        // Los resumenes son del 20, 21 y 22 de septiembre. Desde el 22 solo entra uno.
        var result = await Ejecutar(new UpdateTenantFeaturesCommand
        {
            OvertimeApprovalWorkflow = false,
            BackfillFrom = new DateOnly(2026, 9, 22)
        });

        result.ReprocessedSummaries.Should().Be(1);
    }

    [Test]
    public async Task PrenderElWorkflow_NoDisparaBackfill()
    {
        // El backfill solo tiene sentido al APAGAR: al prender, los pendientes pasan a
        // tener su pantalla de aprobacion y deben seguir pendientes.
        SetupSummaries((pendiente: true, aprobadoPor: null));

        var result = await Ejecutar(new UpdateTenantFeaturesCommand { OvertimeApprovalWorkflow = true });

        result.ReprocessedSummaries.Should().Be(0);
        _recalculados.Should().BeEmpty();
    }

    // ---------- backfill de logs de dispositivos ----------

    /// <summary>Logs crudos del tenant, con el estado de procesamiento que se indique.</summary>
    private void SetupRawLogs(params bool[] procesados)
    {
        var lista = procesados.Select((p, i) => new DeviceRawLog
        {
            DeviceRawLogId = Guid.Parse($"eeeeeeee-0000-0000-0000-{i:D12}"),
            TenantId = TenantId,
            DeviceSerialNumber = "ZK-001",
            TableType = "ATTLOG",
            RawBody = "1001\t2026-09-20 08:00:00\t0\t1\t0\t0",
            RecordCount = 1,
            ReceivedAt = new DateTime(2026, 9, 20 + i, 8, 0, 0, DateTimeKind.Utc),
            Processed = p,
            ProcessedAt = p ? new DateTime(2026, 9, 20 + i, 8, 1, 0, DateTimeKind.Utc) : null
        }).ToList();

        _contextMock.Setup(x => x.DeviceRawLogs).Returns(Mock_(lista).Object);
    }

    [Test]
    public async Task PrenderDispositivos_ProcesaLosLogsQueLlegaronApagado()
    {
        // El webhook los guardo sin convertir para que no se perdieran. Si nadie los
        // retoma, el periodo en que la feature estuvo apagada queda en blanco en los
        // reportes aunque el dato este guardado.
        _tenant.BiometricDevicesEnabled = false;
        SetupRawLogs(false, false, false);

        var result = await Ejecutar(new UpdateTenantFeaturesCommand
        {
            BiometricDevices = true,
            BackfillFrom = new DateOnly(2026, 1, 1)
        });

        result.IsSuccess.Should().BeTrue();
        result.ReprocessedDeviceLogs.Should().Be(3);
        _logsProcesados.Should().HaveCount(3);
    }

    [Test]
    public async Task NoReprocesa_LosLogsYaProcesados()
    {
        _tenant.BiometricDevicesEnabled = false;
        SetupRawLogs(false, true, true);

        var result = await Ejecutar(new UpdateTenantFeaturesCommand
        {
            BiometricDevices = true, BackfillFrom = new DateOnly(2026, 1, 1)
        });

        result.ReprocessedDeviceLogs.Should().Be(1);
    }

    [Test]
    public async Task LosLogsSeProcesanEnOrdenDeLlegada()
    {
        // Si la entrada y la salida de un mismo dia se convirtieran al reves, el resumen
        // calcularia horas negativas o una salida sin entrada.
        _tenant.BiometricDevicesEnabled = false;
        SetupRawLogs(false, false, false);

        await Ejecutar(new UpdateTenantFeaturesCommand
        {
            BiometricDevices = true, BackfillFrom = new DateOnly(2026, 1, 1)
        });

        _logsProcesados.Should().BeInAscendingOrder(
            "los ids se generan en orden y los logs se ordenan por ReceivedAt");
    }

    [Test]
    public async Task ApagarDispositivos_NoDisparaBackfillDeLogs()
    {
        // Solo tiene sentido al PRENDER. Y como el tenant no tiene dispositivos activos en
        // este fixture, el apagado no esta bloqueado.
        SetupRawLogs(false, false);

        var result = await Ejecutar(new UpdateTenantFeaturesCommand { BiometricDevices = false });

        result.ReprocessedDeviceLogs.Should().Be(0);
        _logsProcesados.Should().BeEmpty();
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
