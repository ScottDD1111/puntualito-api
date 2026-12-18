using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Infrastructure.Services.DeviceAttendance;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.DeviceAttendance;

/// <summary>
/// El procesador de lotes del reloj biometrico: idempotencia dentro del lote y marcas sin grupo.
///
/// LOS DOS BUGS QUE ESTOS TESTS FIJAN, y los dos se cobraban caro:
///
///   1. La guarda de idempotencia preguntaba a la BASE, pero los Attendance que el loop va
///      agregando viven en el change tracker hasta el SaveChanges del final. EF Core no los
///      persiste antes de una consulta, asi que dos lineas IDENTICAS en el mismo POST pasaban
///      las dos y se insertaban las dos.
///
///   2. Cuando ni la persona ni el dispositivo tenian grupo, se insertaba GroupId = Guid.Empty.
///      Attendance.GroupId es Guid NO nullable con FK onDelete Restrict y no existe ningun Group
///      con id vacio, asi que violaba la foreign key. Y el SaveChanges es UNICO, al final del
///      lote y FUERA del try/catch por linea: una sola persona sin grupo se llevaba las otras
///      doscientas lineas, y encima se perdian las actualizaciones del rawLog porque viajaban
///      en el mismo SaveChanges — el lote quedaba sin procesar y el reloj lo reintentaba para
///      siempre.
/// </summary>
[TestFixture]
public class DeviceAttendanceProcessorTests
{
    private static readonly Guid Empresa = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");
    private static readonly Guid Grupo = Guid.Parse("99999999-0000-0000-0000-000000000009");
    private static readonly Guid LogId = Guid.Parse("dddddddd-0000-0000-0000-00000000000d");

    private List<Attendance> _insertadas = null!;
    private List<UnmatchedDeviceLog> _sinAtribuir = null!;
    private List<DirtySummary> _sucios = null!;
    private DeviceRawLog _lote = null!;
    private DeviceAttendanceProcessor _procesador = null!;

    private void Montar(string cuerpo, Guid? grupoDeLaPersona, Guid? grupoDelDispositivo)
    {
        _lote = new DeviceRawLog
        {
            DeviceRawLogId = LogId,
            DeviceSerialNumber = "CEL-TEST",
            TenantId = Empresa,
            TableType = "ATTLOG",
            RawBody = cuerpo,
            ReceivedAt = DateTime.UtcNow
        };

        var device = new Device
        {
            DeviceId = Guid.NewGuid(),
            TenantId = Empresa,
            PhysicalDeviceId = "CEL-TEST",
            Name = "Reloj de prueba",
            DeviceType = "KIOSK",
            IsActive = true,
            Timezone = "America/Argentina/Buenos_Aires",
            GroupId = grupoDelDispositivo
        };

        var persona = new Persona
        {
            PersonaId = Guid.NewGuid(),
            TenantId = Empresa,
            EmployeeNumber = "1001",
            FirstName = "Prueba",
            LastName = "Prueba",
            IsActive = true,
            GroupId = grupoDeLaPersona
        };

        var tenant = new Tenant
        {
            TenantId = Empresa,
            Name = "Empresa de prueba",
            TenantCode = "PRUEBA",
            Timezone = "America/Argentina/Buenos_Aires"
        };

        _insertadas = new List<Attendance>();
        _sinAtribuir = new List<UnmatchedDeviceLog>();
        _sucios = new List<DirtySummary>();

        var attendances = MockDbSet(new List<Attendance>());
        attendances.Setup(d => d.Add(It.IsAny<Attendance>())).Callback<Attendance>(_insertadas.Add);

        var unmatched = MockDbSet(new List<UnmatchedDeviceLog>());
        unmatched.Setup(d => d.Add(It.IsAny<UnmatchedDeviceLog>())).Callback<UnmatchedDeviceLog>(_sinAtribuir.Add);

        var dirty = MockDbSet(new List<DirtySummary>());
        dirty.Setup(d => d.Add(It.IsAny<DirtySummary>())).Callback<DirtySummary>(_sucios.Add);

        var ctx = new Mock<IApplicationDbContext>();
        ctx.Setup(c => c.DeviceRawLogs).Returns(MockDbSet(new List<DeviceRawLog> { _lote }).Object);
        ctx.Setup(c => c.Devices).Returns(MockDbSet(new List<Device> { device }).Object);
        ctx.Setup(c => c.Personas).Returns(MockDbSet(new List<Persona> { persona }).Object);
        ctx.Setup(c => c.Tenants).Returns(MockDbSet(new List<Tenant> { tenant }).Object);
        ctx.Setup(c => c.Attendances).Returns(attendances.Object);
        ctx.Setup(c => c.UnmatchedDeviceLogs).Returns(unmatched.Object);
        ctx.Setup(c => c.DirtySummaries).Returns(dirty.Object);
        ctx.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _procesador = new DeviceAttendanceProcessor(ctx.Object, new Mock<IAppLogger>().Object);
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Idempotencia dentro del lote
    // ─────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task DosLineasIDENTICASEnElMismoLoteInsertanUnaSola()
    {
        // EL BUG: la guarda consultaba la base, y los Attendance de este loop todavia no estan
        // en la base. Las dos pasaban.
        var linea = "1001\t2026-04-07 08:50:00\t0\t1\t0\t0";
        Montar(linea + "\n" + linea, Grupo, null);

        await _procesador.ProcessRawLogAsync(LogId);

        _insertadas.Should().HaveCount(1,
            "la segunda linea es la misma marca reportada dos veces en un unico POST");
    }

    [Test]
    public async Task LaLineaDescartadaNoSeCuentaComoProcesada()
    {
        var linea = "1001\t2026-04-07 08:50:00\t0\t1\t0\t0";
        Montar(linea + "\n" + linea, Grupo, null);

        await _procesador.ProcessRawLogAsync(LogId);

        _lote.ProcessedCount.Should().Be(1, "procesada hubo una sola");
        _lote.ErrorDetails.Should().NotBeNull();
        _lote.ErrorDetails.Should().Contain("descartada",
            "una marca que se tira tiene que dejar rastro en el lote");
    }

    [Test]
    public async Task DosLineasDISTINTASEnElMismoLoteInsertanLasDos()
    {
        // El control: que el arreglo no deduplique de mas.
        Montar("1001\t2026-04-07 08:50:00\t0\t1\t0\t0\n1001\t2026-04-07 17:10:00\t1\t1\t0\t0",
               Grupo, null);

        await _procesador.ProcessRawLogAsync(LogId);

        _insertadas.Should().HaveCount(2, "entrada y salida son dos marcas distintas");
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Marcas que no se pueden atribuir a un grupo
    // ─────────────────────────────────────────────────────────────────────────────

    [Test]
    public async Task SinGrupoNoSeInsertaLaMarca()
    {
        // Antes se insertaba con GroupId = Guid.Empty y violaba la foreign key.
        Montar("1001\t2026-04-07 08:50:00\t0\t1\t0\t0", null, null);

        await _procesador.ProcessRawLogAsync(LogId);

        _insertadas.Should().BeEmpty(
            "Guid.Empty no existe en Groups y la FK es Restrict: ese insert no puede entrar");
    }

    [Test]
    public async Task SinGrupoQuedaRegistradaComoNoAtribuible()
    {
        // No se pierde: va al mismo mecanismo que PIN_NOT_FOUND, que ya existia para esto.
        Montar("1001\t2026-04-07 08:50:00\t0\t1\t0\t0", null, null);

        await _procesador.ProcessRawLogAsync(LogId);

        _sinAtribuir.Should().HaveCount(1);
        _sinAtribuir[0].Reason.Should().Be("GROUP_NOT_FOUND");
        _sinAtribuir[0].Pin.Should().Be("1001");
        _sinAtribuir[0].RawLine.Should().Contain("2026-04-07 08:50:00",
            "con la linea cruda guardada la marca se puede recuperar a mano");
    }

    [Test]
    public async Task UnaLineaSinGrupoNoSeLlevaLasDemasDelLote()
    {
        // ESTE es el test que mas importa: el radio del bug. El SaveChanges es unico y al final
        // del lote, asi que la violacion de FK de una linea tiraba TODAS las demas.
        Montar("1001\t2026-04-07 08:50:00\t0\t1\t0\t0\n9999\t2026-04-07 09:00:00\t0\t1\t0\t0",
               null, null);

        await _procesador.ProcessRawLogAsync(LogId);

        // La 9999 no existe como persona, asi que va a PIN_NOT_FOUND; la 1001 a GROUP_NOT_FOUND.
        // Lo que importa es que el lote TERMINO y quedo asentado.
        _lote.Processed.Should().BeTrue("el lote tiene que cerrarse, no quedar para reintentar siempre");
        _lote.ErrorCount.Should().Be(2);
        _sinAtribuir.Should().HaveCount(2);
    }

    [Test]
    public async Task ElGrupoDelDispositivoSirveCuandoLaPersonaNoTiene()
    {
        // No se rechaza de mas: si el dispositivo tiene grupo, alcanza.
        Montar("1001\t2026-04-07 08:50:00\t0\t1\t0\t0", null, Grupo);

        await _procesador.ProcessRawLogAsync(LogId);

        _insertadas.Should().HaveCount(1);
        _insertadas[0].GroupId.Should().Be(Grupo);
        _sinAtribuir.Should().BeEmpty();
    }

    [Test]
    public async Task ElGrupoDeLaPersonaLeGanaAlDelDispositivo()
    {
        var otroGrupo = Guid.Parse("88888888-0000-0000-0000-000000000008");
        Montar("1001\t2026-04-07 08:50:00\t0\t1\t0\t0", Grupo, otroGrupo);

        await _procesador.ProcessRawLogAsync(LogId);

        _insertadas.Should().HaveCount(1);
        _insertadas[0].GroupId.Should().Be(Grupo, "la persona manda sobre el dispositivo");
    }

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
