using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Tenants.Commands.CreateTenant;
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
/// Verifica que el alta de una empresa escriba los feature flags y la politica de horas
/// extra EXPLICITAMENTE, sin depender de los defaults del entity.
///
/// Por que importa: hasta la task 004, CreateTenantCommandHandler no tocaba ningun campo
/// de overtime, asi que toda empresa nueva heredaba OvertimeRequiresApproval = true. Con
/// los costos laborales prendidos y nadie aprobando nada, el reporte de sueldos salia
/// corto. Los defaults del entity ya se corrigieron, pero este test cubre el handler para
/// que el alta no vuelva a depender de un valor que alguien puede cambiar sin saber que
/// afecta a los clientes nuevos.
///
/// Contrato: docs/07-contrato-feature-flags.md (carpeta padre).
/// </summary>
[TestFixture]
public class CreateTenantFeatureFlagsTests
{
    private Mock<IApplicationDbContext> _contextMock = null!;
    private Mock<IAppLogger> _loggerMock = null!;
    private Mock<ICurrentUserService> _currentUserMock = null!;
    private Mock<IRolePermissionService> _permissionsMock = null!;
    private Tenant? _tenantCreado;
    private List<TenantMode> _tenantModesCreados = null!;
    private List<TenantModeSettings> _modeSettingsCreados = null!;

    [SetUp]
    public void SetUp()
    {
        _contextMock = new Mock<IApplicationDbContext>();
        _loggerMock = new Mock<IAppLogger>();
        _tenantCreado = null;
        _tenantModesCreados = new List<TenantMode>();
        _modeSettingsCreados = new List<TenantModeSettings>();

        // Por default el que crea es un SUPER_ADMIN: el gate de features solo se evalua
        // cuando el request trae "features", asi que los tests de defaults no lo tocan.
        _superAdminId = Guid.NewGuid();
        _currentUserMock = new Mock<ICurrentUserService>();
        _currentUserMock.Setup(x => x.PersonaId).Returns(_superAdminId.ToString());
        _permissionsMock = new Mock<IRolePermissionService>();
        _permissionsMock.Setup(x => x.HasRoleAsync(_superAdminId, "SUPER_ADMIN")).ReturnsAsync(true);

        // Tenants vacio, capturando el que se agrega para poder aseverar sobre el.
        var tenantsDbSet = CreateMockDbSet(new List<Tenant>());
        tenantsDbSet.Setup(s => s.Add(It.IsAny<Tenant>()))
                    .Callback<Tenant>(t => _tenantCreado = t);
        _contextMock.Setup(x => x.Tenants).Returns(tenantsDbSet.Object);

        _contextMock.Setup(x => x.Personas).Returns(CreateMockDbSet(new List<Persona>()).Object);

        // El handler busca el rol ADMIN para crear al administrador.
        _contextMock.Setup(x => x.Roles).Returns(CreateMockDbSet(new List<Role>
        {
            new() { RoleId = 2, RoleKey = "ADMIN", Name = "Administrador", RoleLevel = 5 }
        }).Object);

        _contextMock.Setup(x => x.Modes).Returns(CreateMockDbSet(new List<Mode>
        {
            new() { ModeId = 1, ModeKey = "SELF_SERVICE", Name = "Autoservicio", RequiredCapabilities = "[]" },
            new() { ModeId = 2, ModeKey = "SUPERVISOR_ASSISTED", Name = "Asistido", RequiredCapabilities = "[]" }
        }).Object);

        _contextMock.Setup(x => x.PersonaRoles).Returns(CreateMockDbSet(new List<PersonaRole>()).Object);
        var tenantModesDbSet = CreateMockDbSet(new List<TenantMode>());
        tenantModesDbSet.Setup(s => s.Add(It.IsAny<TenantMode>()))
                        .Callback<TenantMode>(tm => _tenantModesCreados.Add(tm));
        _contextMock.Setup(x => x.TenantModes).Returns(tenantModesDbSet.Object);
        // Los turnos base que siembra el alta: MANANA, TARDE y NOCHE. Sin este mock el
        // handler explota al sembrarlos y el alta entera falla.
        _turnosSembrados = new List<ShiftTemplate>();
        var shiftTemplatesDbSet = CreateMockDbSet(_turnosSembrados);
        shiftTemplatesDbSet.Setup(d => d.Add(It.IsAny<ShiftTemplate>()))
            .Callback<ShiftTemplate>(t => _turnosSembrados.Add(t));
        _contextMock.Setup(x => x.ShiftTemplates).Returns(shiftTemplatesDbSet.Object);

        _contextMock.Setup(x => x.TenantBiometricSettings).Returns(CreateMockDbSet(new List<TenantBiometricSettings>()).Object);
        _contextMock.Setup(x => x.TenantGeolocationSettings).Returns(CreateMockDbSet(new List<TenantGeolocationSettings>()).Object);
        var modeSettingsDbSet = CreateMockDbSet(new List<TenantModeSettings>());
        modeSettingsDbSet.Setup(s => s.Add(It.IsAny<TenantModeSettings>()))
                         .Callback<TenantModeSettings>(ms => _modeSettingsCreados.Add(ms));
        _contextMock.Setup(x => x.TenantModeSettings).Returns(modeSettingsDbSet.Object);
        _contextMock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
    }

    private static CreateTenantCommand ComandoValido() => new()
    {
        TenantCode = "NUEVA",
        Name = "Empresa Nueva",
        Timezone = "America/Argentina/Buenos_Aires",
        AdminEmail = "admin@nueva.com",
        AdminFirstName = "Ana",
        AdminLastName = "Gomez",
        AdminPassword = "Password123"
    };

    private Guid _superAdminId;

    private CreateTenantCommandHandler Handler() => new(
        _contextMock.Object,
        _loggerMock.Object,
        _currentUserMock.Object,
        _permissionsMock.Object);

    private async Task<CreateTenantResult> EjecutarAsync(CreateTenantCommand comando)
        => await Handler().Handle(comando, CancellationToken.None);

    private async Task<Tenant> CrearTenantAsync(CreateTenantCommand? comando = null)
    {
        var resultado = await EjecutarAsync(comando ?? ComandoValido());

        resultado.IsSuccess.Should().BeTrue(resultado.Message);
        _tenantCreado.Should().NotBeNull("el handler tiene que haber agregado un Tenant");
        return _tenantCreado!;
    }

    /// <summary>Deja de ser SUPER_ADMIN: simula el alta publica anonima.</summary>
    private List<ShiftTemplate> _turnosSembrados = new();

    /// <summary>
    /// Toda empresa nace con MANANA, TARDE y NOCHE.
    ///
    /// POR QUE IMPORTA: la planilla exige un turno por fila y lo valida contra
    /// ShiftTemplate.Code. Sin esta siembra, la primera importacion —la unica pantalla de
    /// configuracion que ve el cliente— falla en TODAS las filas. Y sin turno el summary
    /// nace con IsScheduledToWork=false y Reportes muestra cero aunque la gente fiche.
    /// </summary>
    [Test]
    public async Task Alta_SiembraLosTresTurnosBase()
    {
        var resultado = await EjecutarAsync(ComandoValido());

        resultado.IsSuccess.Should().BeTrue(resultado.Message);

        _turnosSembrados.Select(t => t.Code)
            .Should().BeEquivalentTo(new[] { "MANANA", "TARDE", "NOCHE" });

        var manana = _turnosSembrados.Single(t => t.Code == "MANANA");
        manana.StartTime.Should().Be(new TimeOnly(8, 0));
        manana.EndTime.Should().Be(new TimeOnly(17, 0));
        manana.EntryToleranceMinutes.Should().Be(10);
        manana.ExitToleranceMinutes.Should().Be(10);

        var noche = _turnosSembrados.Single(t => t.Code == "NOCHE");
        noche.StartTime.Should().Be(new TimeOnly(22, 0));
        noche.EndTime.Should().Be(new TimeOnly(6, 0), "cruza la medianoche");

        _turnosSembrados.Should().OnlyContain(t => t.IsActive);
    }

    private void SinSuperAdmin() => _currentUserMock.Setup(x => x.PersonaId).Returns((string?)null);

    [Test]
    public async Task AltaDeEmpresa_SoloLaborCostsNacePrendido()
    {
        var tenant = await CrearTenantAsync();

        tenant.LaborCostsEnabled.Should().BeTrue();
        tenant.FacialRecognitionEnabled.Should().BeFalse();
        tenant.SupervisorModeEnabled.Should().BeFalse();
        tenant.BiometricDevicesEnabled.Should().BeFalse();
        tenant.OvertimeApprovalWorkflowEnabled.Should().BeFalse();
        tenant.DirectorRoleEnabled.Should().BeFalse();
        tenant.PublicApiEnabled.Should().BeFalse();
    }

    [Test]
    public async Task AltaDeEmpresa_LasHorasExtraSePaganSolas()
    {
        // Este es el caso del "reporte de sueldos corto": si la empresa nace exigiendo
        // aprobacion y nadie aprueba, las horas extra nunca entran al costo.
        var tenant = await CrearTenantAsync();

        tenant.OvertimeRequiresApproval.Should().BeFalse();
        tenant.OvertimePaymentMode.Should().Be(OvertimePaymentMode.Automatic);
    }

    [Test]
    public async Task AltaDeEmpresa_ElFlagYLaPoliticaSonCoherentes()
    {
        // No alcanza con que cada uno este bien por separado: si el flag de aprobacion
        // esta apagado, la politica NO puede pedir aprobacion, porque no habria pantalla
        // donde hacerla.
        var tenant = await CrearTenantAsync();

        if (!tenant.OvertimeApprovalWorkflowEnabled)
        {
            tenant.OvertimeRequiresApproval.Should().BeFalse(
                "sin pantallas de aprobacion, exigir aprobacion deja las extras sin pagar");
            tenant.OvertimePaymentMode.Should().NotBe(OvertimePaymentMode.RequiresApproval);
        }
    }

    // ================================================================
    // Elegir flags en el alta — contrato seccion 11
    // ================================================================

    [Test]
    public async Task Alta_SiNoEsSuperAdmin_SeRechaza()
    {
        // Crear una empresa es una operacion de PLATAFORMA.
        //
        // El endpoint era AllowAnonymous ("endpoint publico para crear tenant"), asi que
        // cualquiera podia crear empresas sin autenticarse. Se verifico que nadie usara
        // ese camino —el unico llamador es la pantalla de SUPER_ADMIN— y se cerro.
        SinSuperAdmin();

        var resultado = await EjecutarAsync(ComandoValido());

        resultado.IsSuccess.Should().BeFalse();
        resultado.Message.Should().Contain("SUPER_ADMIN");
        _tenantCreado.Should().BeNull("no se tiene que haber creado ninguna empresa");
    }

    [Test]
    public async Task AltaConFeatures_SiNoEsSuperAdmin_SeRechaza()
    {
        // Con mas razon: elegir features sin ser SUPER_ADMIN seria autoprovisionarse una
        // empresa con publicApi y biometricDevices prendidos.
        SinSuperAdmin();

        var resultado = await EjecutarAsync(ComandoValido() with
        {
            Features = new TenantFeaturesInput { PublicApi = true, BiometricDevices = true }
        });

        resultado.IsSuccess.Should().BeFalse();
        _tenantCreado.Should().BeNull();
    }

    [Test]
    public async Task AltaConFeatures_SuperAdminEligeYSeEscriben()
    {
        var tenant = await CrearTenantAsync(ComandoValido() with
        {
            Features = new TenantFeaturesInput
            {
                LaborCosts = false,
                FacialRecognition = true,
                BiometricDevices = true,
                DirectorRole = true,
                PublicApi = true
            }
        });

        tenant.LaborCostsEnabled.Should().BeFalse();
        tenant.FacialRecognitionEnabled.Should().BeTrue();
        tenant.BiometricDevicesEnabled.Should().BeTrue();
        tenant.DirectorRoleEnabled.Should().BeTrue();
        tenant.PublicApiEnabled.Should().BeTrue();
        tenant.SupervisorModeEnabled.Should().BeFalse("no se pidio");
        tenant.OvertimeApprovalWorkflowEnabled.Should().BeFalse("no se pidio");
    }

    [Test]
    public async Task AltaConFeaturesParciales_LaborCostsNoSeApagaSolo()
    {
        // El caso que motiva que TenantFeaturesInput tenga inicializadores: si las
        // propiedades cayeran al default de C#, mandar una sola clave apagaria
        // laborCosts en silencio y la empresa naceria sin su unica feature prendida.
        var tenant = await CrearTenantAsync(ComandoValido() with
        {
            Features = new TenantFeaturesInput { PublicApi = true }
        });

        tenant.LaborCostsEnabled.Should().BeTrue("omitir la clave escribe el default del contrato, no false");
        tenant.PublicApiEnabled.Should().BeTrue();
    }

    [Test]
    public async Task AltaConWorkflowDeAprobacion_LaPoliticaExigeAprobacion()
    {
        // Espejo del arbol de la seccion 5, rama ON. Nacer con el flag prendido y la
        // politica en Automatic deja pantallas de aprobacion que no gobiernan nada.
        var tenant = await CrearTenantAsync(ComandoValido() with
        {
            Features = new TenantFeaturesInput { OvertimeApprovalWorkflow = true }
        });

        tenant.OvertimeApprovalWorkflowEnabled.Should().BeTrue();
        tenant.OvertimeRequiresApproval.Should().BeTrue();
        tenant.OvertimePaymentMode.Should().Be(OvertimePaymentMode.RequiresApproval);
    }

    [Test]
    public async Task AltaConSupervisorMode_SinPedirElModo_NoLoHabilita()
    {
        // La feature contratada y el modo habilitado NO son lo mismo. Se puede tener la
        // feature sin habilitar el modo todavia, y es inofensivo: GroupModeService lee
        // TenantModes, asi que el modo simplemente no se ofrece.
        var tenant = await CrearTenantAsync(ComandoValido() with
        {
            Features = new TenantFeaturesInput { SupervisorMode = true }
        });

        tenant.SupervisorModeEnabled.Should().BeTrue();
        _tenantModesCreados.Should().NotContain(tm => tm.ModeId == 2,
            "el flag no fuerza el modo: habilitarlo es una decision aparte");
    }

    [Test]
    public async Task AltaConSupervisorModeYSuModo_SeCreaElModoYSusSettings()
    {
        // Cuando SI se pide el modo, el booleano no alcanza: GroupModeService lee
        // TenantModes. Y sin la fila de TenantModeSettings, GET /mode-settings no
        // devuelve el modo.
        var tenant = await CrearTenantAsync(ComandoValido() with
        {
            EnabledModes = new List<string> { "SELF_SERVICE", "SUPERVISOR_ASSISTED" },
            Features = new TenantFeaturesInput { SupervisorMode = true }
        });

        tenant.SupervisorModeEnabled.Should().BeTrue();

        _tenantModesCreados.Should().Contain(tm => tm.ModeId == 2 && tm.IsEnabled,
            "hace falta la fila de TenantMode de SUPERVISOR_ASSISTED");
        _modeSettingsCreados.Should().Contain(ms => ms.ModeId == 2,
            "sin TenantModeSettings el modo no aparece en GET /mode-settings");
    }

    [Test]
    public async Task AltaConElModoSupervisorEnLaLista_PrendeElFlag()
    {
        // Reconciliacion inversa. Sin esto se puede crear una empresa que deja armar
        // grupos en modo supervisor donde despues nadie puede fichar.
        var tenant = await CrearTenantAsync(ComandoValido() with
        {
            EnabledModes = new List<string> { "SELF_SERVICE", "SUPERVISOR_ASSISTED" }
        });

        tenant.SupervisorModeEnabled.Should().BeTrue(
            "el modo elegido y el flag no pueden contradecirse");
    }

    [Test]
    public async Task AltaConSupervisorMode_NoDuplicaElModoSiYaEstabaEnLaLista()
    {
        await CrearTenantAsync(ComandoValido() with
        {
            EnabledModes = new List<string> { "SELF_SERVICE", "SUPERVISOR_ASSISTED" },
            Features = new TenantFeaturesInput { SupervisorMode = true }
        });

        _tenantModesCreados.Count(tm => tm.ModeId == 2).Should().Be(1);
    }

    [Test]
    public async Task AltaDeEmpresa_LaRespuestaConfirmaLosFlagsEscritos()
    {
        // Sin esto no hay forma de notar que un flag elegido no se aplico, ni de ver
        // la reconciliacion de supervisorMode.
        var resultado = await EjecutarAsync(ComandoValido() with
        {
            EnabledModes = new List<string> { "SELF_SERVICE", "SUPERVISOR_ASSISTED" },
            Features = new TenantFeaturesInput { PublicApi = true }
        });

        resultado.IsSuccess.Should().BeTrue(resultado.Message);
        var features = resultado.TenantSetup!.Features;

        features.Should().NotBeNull();
        features!.PublicApi.Should().BeTrue();
        features.LaborCosts.Should().BeTrue();
        features.SupervisorMode.Should().BeTrue(
            "pedir el modo prende el flag, y la respuesta tiene que mostrarlo");
        features.SupervisorMode.Should().Be(_tenantCreado!.SupervisorModeEnabled);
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
                .Invoke(_inner, new object[] { expression });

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
}
