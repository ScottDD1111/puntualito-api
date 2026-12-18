using System.Linq.Expressions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Tenants.Commands.ImportarPersonas;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using ClosedXML.Excel;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Moq;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Planillas;

/// <summary>
/// Previsualizar y confirmar la importacion de la planilla.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 2. Task 024.
/// </summary>
[TestFixture]
public class ImportarPersonasTests
{
    private static readonly Guid TenantId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AdminId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid TipoDepartamentoId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid TurnoMananaId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid TurnoTardeId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    private Mock<IApplicationDbContext> _context = null!;
    private Mock<ICurrentUserService> _currentUser = null!;
    private Mock<IAppLogger> _logger = null!;

    private List<Group> _grupos = null!;
    private List<Persona> _personas = null!;
    private List<Group> _gruposAgregados = null!;
    private List<ActivationCode> _codigosAgregados = null!;
    private List<Persona> _personasAgregadas = null!;
    private List<ScheduleAssignment> _asignacionesAgregadas = null!;
    private List<HourlyRate> _tarifasAgregadas = null!;
    private int _guardados;

    [SetUp]
    public void SetUp()
    {
        _guardados = 0;
        _gruposAgregados = new List<Group>();
        _codigosAgregados = new List<ActivationCode>();
        _personasAgregadas = new List<Persona>();
        _asignacionesAgregadas = new List<ScheduleAssignment>();
        _tarifasAgregadas = new List<HourlyRate>();

        var rolAdmin = new Role { RoleId = 2, RoleKey = "ADMIN", Name = "Administrador", RoleLevel = 5 };
        var rolWorker = new Role { RoleId = 4, RoleKey = "WORKER", Name = "Empleado", RoleLevel = 1 };

        var admin = new Persona
        {
            PersonaId = AdminId,
            TenantId = TenantId,
            FirstName = "Ada",
            LastName = "Jefa",
            IsActive = true,
            DocumentNumber = "1",
            PersonaRoles = new List<PersonaRole>
            {
                new() { PersonaId = AdminId, RoleId = rolAdmin.RoleId, Role = rolAdmin, IsActive = true },
            },
        };

        _grupos = new List<Group>();
        _personas = new List<Persona> { admin };

        _context = new Mock<IApplicationDbContext>();
        _currentUser = new Mock<ICurrentUserService>();
        _currentUser.Setup(x => x.TenantId).Returns(TenantId);
        _logger = new Mock<IAppLogger>();

        var gruposSet = CreateMockDbSet(_grupos);
        gruposSet.Setup(s => s.Add(It.IsAny<Group>())).Callback<Group>(g => _gruposAgregados.Add(g));
        _context.Setup(x => x.Groups).Returns(gruposSet.Object);

        var personasSet = CreateMockDbSet(_personas);
        personasSet.Setup(s => s.Add(It.IsAny<Persona>())).Callback<Persona>(p => _personasAgregadas.Add(p));
        _context.Setup(x => x.Personas).Returns(personasSet.Object);

        _context.Setup(x => x.GroupTypeDefinitions).Returns(CreateMockDbSet(new List<GroupTypeDefinition>
        {
            new() { GroupTypeDefinitionId = TipoDepartamentoId, TypeKey = "DEPARTAMENTO", DisplayName = "Departamento", IsActive = true },
        }).Object);

        _context.Setup(x => x.Roles).Returns(CreateMockDbSet(new List<Role> { rolAdmin, rolWorker }).Object);
        _context.Setup(x => x.PersonaRoles).Returns(CreateMockDbSet(new List<PersonaRole>()).Object);
        _context.Setup(x => x.TenantModes).Returns(CreateMockDbSet(new List<TenantMode>()).Object);

        // Los turnos de la empresa. Toda planilla trae la columna Turno y se valida contra
        // estos: sin el mock, la importacion omitiria TODAS las filas por "turno no existe".
        _context.Setup(x => x.ShiftTemplates).Returns(CreateMockDbSet(new List<ShiftTemplate>
        {
            new() { ShiftTemplateId = TurnoMananaId, TenantId = TenantId, Code = "MANANA", Name = "Mañana",
                    StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(17, 0), IsActive = true },
            new() { ShiftTemplateId = TurnoTardeId, TenantId = TenantId, Code = "TARDE", Name = "Tarde",
                    StartTime = new TimeOnly(14, 0), EndTime = new TimeOnly(22, 0), IsActive = true },
        }).Object);

        var asignacionesSet = CreateMockDbSet(new List<ScheduleAssignment>());
        asignacionesSet.Setup(s => s.Add(It.IsAny<ScheduleAssignment>()))
                       .Callback<ScheduleAssignment>(a => _asignacionesAgregadas.Add(a));
        _context.Setup(x => x.ScheduleAssignments).Returns(asignacionesSet.Object);

        var tarifasSet = CreateMockDbSet(new List<HourlyRate>());
        tarifasSet.Setup(s => s.Add(It.IsAny<HourlyRate>()))
                  .Callback<HourlyRate>(t => _tarifasAgregadas.Add(t));
        _context.Setup(x => x.HourlyRates).Returns(tarifasSet.Object);

        _context.Setup(x => x.Tenants).Returns(CreateMockDbSet(new List<Domain.Entities.Tenant>
        {
            new() { TenantId = TenantId, TenantCode = "T", Name = "Empresa", Timezone = "America/Montevideo" },
        }).Object);

        var codigosSet = CreateMockDbSet(new List<ActivationCode>());
        codigosSet.Setup(s => s.Add(It.IsAny<ActivationCode>())).Callback<ActivationCode>(c => _codigosAgregados.Add(c));
        _context.Setup(x => x.ActivationCodes).Returns(codigosSet.Object);

        _context.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(1)
                .Callback(() => _guardados++);
    }

    // ---------- helpers ----------

    private static byte[] Planilla(params string[][] filas)
    {
        using var wb = new XLWorkbook();
        var hoja = wb.Worksheets.Add("Personas");
        var enc = new[] { "Documento", "Nombre", "Apellido", "Grupo", "Turno" };

        for (var c = 0; c < enc.Length; c++) hoja.Cell(1, c + 1).Value = enc[c];
        for (var f = 0; f < filas.Length; f++)
        {
            for (var c = 0; c < filas[f].Length; c++)
                hoja.Cell(f + 2, c + 1).Value = filas[f][c];

            // El Turno es obligatorio desde que la importacion crea las asignaciones. Los
            // tests que no hablan de turnos pasan 4 columnas y la fixture completa con
            // MANANA; los que SI hablan de turnos lo pasan explicito.
            if (filas[f].Length == 4) hoja.Cell(f + 2, 5).Value = "MANANA";
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private Task<PreviewImportResult> Previsualizar(byte[] contenido)
        => new PreviewImportCommandHandler(_context.Object, _currentUser.Object)
            .Handle(new PreviewImportCommand { Contenido = contenido }, CancellationToken.None);

    private Task<ConfirmImportResult> Confirmar(byte[] contenido, string? token)
        => new ConfirmImportCommandHandler(_context.Object, _currentUser.Object, _logger.Object)
            .Handle(new ConfirmImportCommand { Contenido = contenido, TokenDeConfirmacion = token }, CancellationToken.None);

    // ---------- preview ----------

    [Test]
    public async Task Preview_NoEscribeNada()
    {
        var planilla = Planilla(
            new[] { "30123456", "Pedro", "Gomez", "Deposito" },
            new[] { "30999888", "Ana", "Diaz", "Planta" });

        await Previsualizar(planilla);

        _gruposAgregados.Should().BeEmpty();
        _personasAgregadas.Should().BeEmpty();
        _guardados.Should().Be(0, "previsualizar no puede tocar la base");
    }

    [Test]
    public async Task Preview_InformaGruposYPersonasACrear()
    {
        var planilla = Planilla(
            new[] { "30123456", "Pedro", "Gomez", "Deposito" },
            new[] { "30999888", "Ana", "Diaz", "Planta" },
            new[] { "30777666", "Luis", "Paz", "Deposito" });

        var r = await Previsualizar(planilla);

        r.EsValida.Should().BeTrue(r.Error);
        r.GruposACrear.Should().BeEquivalentTo(new[] { "Deposito", "Planta" });
        r.PersonasACrear.Should().Be(3);
    }

    [Test]
    public async Task Preview_GrupoQueYaExiste_NoApareceComoACrear()
    {
        _grupos.Add(new Group
        {
            GroupId = Guid.NewGuid(), TenantId = TenantId, Name = "Deposito",
            GroupTypeDefinitionId = TipoDepartamentoId, DirectorPersonaId = AdminId,
        });

        var r = await Previsualizar(Planilla(
            new[] { "30123456", "Pedro", "Gomez", "Deposito" },
            new[] { "30999888", "Ana", "Diaz", "Planta" }));

        r.GruposACrear.Should().BeEquivalentTo(new[] { "Planta" });
        r.GruposExistentes.Should().BeEquivalentTo(new[] { "Deposito" });
    }

    [Test]
    public async Task Preview_MuestraLosAcentosComoGruposDISTINTOS()
    {
        // Es el aviso, no un bug: los nombres de grupo son unicos por empresa y el validador
        // acepta acentos, asi que "Deposito" y "Depósito" SON dos grupos. Que el dueno lo vea
        // antes de confirmar es la razon por la que existe este paso.
        var r = await Previsualizar(Planilla(
            new[] { "30123456", "Pedro", "Gomez", "Deposito" },
            new[] { "30999888", "Ana", "Diaz", "Depósito" }));

        r.GruposACrear.Should().HaveCount(2);
    }

    [Test]
    public async Task Preview_InformaLasFilasConProblemasConSuNumero()
    {
        var r = await Previsualizar(Planilla(
            new[] { "30123456", "Pedro", "Gomez", "Planta" },
            new[] { "30999888", "Ana", "", "Planta" },
            new[] { "30123456", "Pedro", "Gomez", "Planta" }));

        r.FilasConProblemas.Should().HaveCount(2);
        r.FilasConProblemas.Select(f => f.Fila).Should().BeEquivalentTo(new[] { 3, 4 });
    }

    // ---------- token ----------

    [Test]
    public async Task Confirm_ConTokenDeOtraPlanilla_SeRechaza()
    {
        var original = Planilla(new[] { "30123456", "Pedro", "Gomez", "Planta" });
        var otra = Planilla(new[] { "30999888", "Ana", "Diaz", "Deposito" });

        var preview = await Previsualizar(original);
        var r = await Confirmar(otra, preview.TokenDeConfirmacion);

        r.EsValida.Should().BeFalse();
        r.Error.Should().Contain("previsualiz");
        _personasAgregadas.Should().BeEmpty();
    }

    [Test]
    public async Task Confirm_SinToken_SeRechaza()
    {
        var planilla = Planilla(new[] { "30123456", "Pedro", "Gomez", "Planta" });

        var r = await Confirmar(planilla, null);

        r.EsValida.Should().BeFalse();
        _personasAgregadas.Should().BeEmpty();
    }

    [Test]
    public async Task Confirm_ConElTokenDeLaMismaPlanilla_Procede()
    {
        var planilla = Planilla(new[] { "30123456", "Pedro", "Gomez", "Planta" });

        var preview = await Previsualizar(planilla);
        var r = await Confirmar(planilla, preview.TokenDeConfirmacion);

        r.EsValida.Should().BeTrue(r.Error);
        r.PersonasCreadas.Should().Be(1);
    }

    // ---------- confirm ----------

    [Test]
    public async Task Confirm_ImportaLoBuenoYOmiteLoMalo()
    {
        // Abortar por 3 filas de 58 obliga a corregir y volver a subir, y en la segunda
        // pasada aparece otro error. Dos o tres vueltas y el cliente abandona.
        var planilla = Planilla(
            new[] { "30123456", "Pedro", "Gomez", "Planta" },
            new[] { "30999888", "Ana", "", "Planta" },
            new[] { "30777666", "Luis", "Paz", "Deposito" });

        var preview = await Previsualizar(planilla);
        var r = await Confirmar(planilla, preview.TokenDeConfirmacion);

        r.EsValida.Should().BeTrue(r.Error);
        r.PersonasCreadas.Should().Be(2);
        r.PersonasOmitidas.Should().Be(1);
        r.FilasOmitidas.Should().ContainSingle(f => f.Fila == 3);
    }

    [Test]
    public async Task Confirm_ElDirectorDelGrupoNuevoEsElAdmin()
    {
        // Verifica que no haga falta el flag directorRole: CreateGroupCommandHandler acepta
        // ADMIN como director de un grupo.
        var planilla = Planilla(new[] { "30123456", "Pedro", "Gomez", "Planta" });

        var preview = await Previsualizar(planilla);
        await Confirmar(planilla, preview.TokenDeConfirmacion);

        _gruposAgregados.Should().ContainSingle();
        _gruposAgregados[0].DirectorPersonaId.Should().Be(AdminId);
        _gruposAgregados[0].GroupTypeDefinitionId.Should().Be(TipoDepartamentoId);
    }

    [Test]
    public async Task Confirm_GrupoExistente_SeReutiliza()
    {
        var existente = new Group
        {
            GroupId = Guid.NewGuid(), TenantId = TenantId, Name = "Planta",
            GroupTypeDefinitionId = TipoDepartamentoId, DirectorPersonaId = AdminId,
        };
        _grupos.Add(existente);

        var planilla = Planilla(new[] { "30123456", "Pedro", "Gomez", "Planta" });

        var preview = await Previsualizar(planilla);
        var r = await Confirmar(planilla, preview.TokenDeConfirmacion);

        r.GruposCreados.Should().Be(0);
        _gruposAgregados.Should().BeEmpty();
        _personasAgregadas.Should().ContainSingle();
        _personasAgregadas[0].GroupId.Should().Be(existente.GroupId);
    }

    [Test]
    public async Task Confirm_PersonaQueYaExiste_NoSePisa()
    {
        // La planilla es un alta, no una sincronizacion. Sobreescribir en lote y en silencio
        // los datos de alguien que ya trabaja ahi es peor que no importarlo.
        _personas.Add(new Persona
        {
            PersonaId = Guid.NewGuid(), TenantId = TenantId, DocumentNumber = "30123456",
            FirstName = "Pedro", LastName = "Original", IsActive = true,
        });

        var planilla = Planilla(new[] { "30123456", "Pedro", "Cambiado", "Planta" });

        var preview = await Previsualizar(planilla);
        var r = await Confirmar(planilla, preview.TokenDeConfirmacion);

        r.PersonasCreadas.Should().Be(0);
        r.FilasOmitidas.Should().ContainSingle(f => f.Problema.Contains("ya existe"));
        _personas.Single(p => p.DocumentNumber == "30123456").LastName.Should().Be("Original");
    }

    [Test]
    public async Task Confirm_LasPersonasNacenSinCredencialesYPendientesDeEnrolar()
    {
        // La credencial la elige la persona al activarse con su codigo.
        var planilla = Planilla(new[] { "30123456", "Pedro", "Gomez", "Planta" });

        var preview = await Previsualizar(planilla);
        await Confirmar(planilla, preview.TokenDeConfirmacion);

        var creada = _personasAgregadas.Single();
        creada.HasCredentials.Should().BeFalse();
        creada.PasswordHash.Should().BeNull();
        creada.EnrollmentStatus.Should().Be(Domain.Enums.EnrollmentStatus.Pending);
    }

    // ---------- codigos de activacion (task 025) ----------

    [Test]
    public async Task Confirm_GeneraUnCodigoPorPersonaCreada()
    {
        var planilla = Planilla(
            new[] { "30123456", "Pedro", "Gomez", "Planta" },
            new[] { "30999888", "Ana", "Diaz", "Deposito" },
            new[] { "30777666", "Luis", "", "Planta" });   // esta se omite

        var preview = await Previsualizar(planilla);
        var r = await Confirmar(planilla, preview.TokenDeConfirmacion);

        r.CodigosGenerados.Should().Be(2);
        _codigosAgregados.Should().HaveCount(2);
        _codigosAgregados.Select(c => c.PersonaId)
            .Should().BeEquivalentTo(_personasAgregadas.Select(p => p.PersonaId));
    }

    [Test]
    public async Task Confirm_LosCodigosVencenEnTreintaDias()
    {
        var planilla = Planilla(new[] { "30123456", "Pedro", "Gomez", "Planta" });

        var preview = await Previsualizar(planilla);
        await Confirmar(planilla, preview.TokenDeConfirmacion);

        var vence = _codigosAgregados.Single().ExpiresAt;
        vence.Should().BeCloseTo(DateTime.UtcNow.AddDays(30), TimeSpan.FromMinutes(1));
    }

    [Test]
    public async Task Confirm_LosCodigosNacenVigentesYSinUsar()
    {
        var planilla = Planilla(new[] { "30123456", "Pedro", "Gomez", "Planta" });

        var preview = await Previsualizar(planilla);
        await Confirmar(planilla, preview.TokenDeConfirmacion);

        var codigo = _codigosAgregados.Single();
        codigo.UsedAt.Should().BeNull();
        codigo.Invalidated.Should().BeFalse();
        codigo.FailedAttempts.Should().Be(0);
        codigo.EstaVigente(DateTime.UtcNow).Should().BeTrue();
        codigo.Estado(DateTime.UtcNow).Should().Be("Pendiente");
    }

    [Test]
    public async Task Confirm_LosCodigosSonDistintosEntreSi()
    {
        var filas = Enumerable.Range(1, 30)
            .Select(i => new[] { $"3010{i:D4}", $"Persona{i}", "Apellido", "Planta" })
            .ToArray();

        var planilla = Planilla(filas);
        var preview = await Previsualizar(planilla);
        await Confirmar(planilla, preview.TokenDeConfirmacion);

        _codigosAgregados.Select(c => c.Code).Distinct().Should().HaveCount(30);
    }

    [Test]
    public void CodigoVencido_NoEstaVigenteYLoDice()
    {
        var codigo = new ActivationCode
        {
            Code = "K7M4XQ9P",
            ExpiresAt = DateTime.UtcNow.AddDays(-1),
        };

        codigo.EstaVigente(DateTime.UtcNow).Should().BeFalse();
        codigo.Estado(DateTime.UtcNow).Should().Be("Vencido");
    }

    [Test]
    public void CodigoUsado_NoEstaVigenteAunqueNoHayaVencido()
    {
        var codigo = new ActivationCode
        {
            Code = "K7M4XQ9P",
            ExpiresAt = DateTime.UtcNow.AddDays(10),
            UsedAt = DateTime.UtcNow.AddHours(-2),
        };

        codigo.EstaVigente(DateTime.UtcNow).Should().BeFalse();
        codigo.Estado(DateTime.UtcNow).Should().Be("Usado");
    }

    // ---------- turnos y tarifas: lo que la planilla dejaba sin crear ----------

    /// <summary>
    /// La razon de ser de la columna Turno.
    ///
    /// Antes de esto la planilla creaba personas y grupos pero ninguna asignacion, asi que
    /// el summary nacia con IsScheduledToWork=false y el consolidado mostraba CERO
    /// registros aunque la gente hubiera fichado. Medido con una empresa real.
    /// </summary>
    [Test]
    public async Task Confirm_CreaCincoAsignacionesPorGrupo_DeLunesAViernes()
    {
        var planilla = Planilla(
            new[] { "41234567", "Ana", "Silva", "Produccion", "MANANA" },
            new[] { "38765432", "Diego", "Rossi", "Produccion", "MANANA" },
            new[] { "45112233", "Lucia", "Benitez", "Mostrador", "TARDE" });

        var preview = await Previsualizar(planilla);
        var r = await Confirmar(planilla, preview.TokenDeConfirmacion);

        r.EsValida.Should().BeTrue(r.Error);
        r.AsignacionesDeTurno.Should().Be(10, "dos grupos por cinco dias");
        _asignacionesAgregadas.Should().HaveCount(10);

        _asignacionesAgregadas.Select(a => a.DayOfWeek).Distinct()
            .Should().BeEquivalentTo(new[]
            {
                WorkDayOfWeek.Monday, WorkDayOfWeek.Tuesday, WorkDayOfWeek.Wednesday,
                WorkDayOfWeek.Thursday, WorkDayOfWeek.Friday,
            }, "sabado y domingo se ajustan despues en la pantalla de turnos");

        // Van al GRUPO, no a cada persona: el grupo es la unidad de horario.
        _asignacionesAgregadas.Should().OnlyContain(a => a.PersonaId == null && a.GroupId != null);
        _asignacionesAgregadas.Should().OnlyContain(a => a.IsActive);

        var deProduccion = _gruposAgregados.Single(g => g.Name == "Produccion").GroupId;
        _asignacionesAgregadas.Where(a => a.GroupId == deProduccion)
            .Should().OnlyContain(a => a.ShiftTemplateId == TurnoMananaId);
    }

    /// <summary>
    /// La tarifa se leia de la planilla y se tiraba: HourlyRates quedaba vacio y el modulo
    /// de costos laborales —el unico flag prendido por defecto en v1— arrancaba sin un
    /// solo numero.
    /// </summary>
    [Test]
    public async Task Confirm_CargaLaTarifaDeLaPlanilla()
    {
        var planilla = PlanillaConTarifa(
            new[] { "41234567", "Ana", "Silva", "Produccion", "MANANA", "480,50" },
            new[] { "38765432", "Diego", "Rossi", "Produccion", "MANANA", "" });

        var preview = await Previsualizar(planilla);
        preview.TarifasACargar.Should().Be(1, "solo una fila trae tarifa");

        var r = await Confirmar(planilla, preview.TokenDeConfirmacion);

        r.TarifasCargadas.Should().Be(1);
        var tarifa = _tarifasAgregadas.Should().ContainSingle().Subject;
        tarifa.RatePerHour.Should().Be(480.50m);
        tarifa.PersonaId.Should().Be(_personasAgregadas.Single(p => p.FirstName == "Ana").PersonaId);
        tarifa.EffectiveTo.Should().BeNull("queda vigente");
        tarifa.IsActive.Should().BeTrue();
    }

    [Test]
    public async Task Confirm_SinTarifaEnNingunaFila_NoCreaNinguna()
    {
        var planilla = Planilla(new[] { "41234567", "Ana", "Silva", "Produccion", "MANANA" });

        var preview = await Previsualizar(planilla);
        var r = await Confirmar(planilla, preview.TokenDeConfirmacion);

        r.TarifasCargadas.Should().Be(0);
        _tarifasAgregadas.Should().BeEmpty("la tarifa es opcional: se carga despues en /admin/tarifas");
    }

    /// <summary>
    /// El preview y la confirmacion tienen que contar lo mismo. Si el preview dice "3
    /// personas" y la confirmacion crea 2, el cliente no entiende que paso.
    /// </summary>
    [Test]
    public async Task UnTurnoInvalido_SeOmiteIgualEnElPreviewYEnLaConfirmacion()
    {
        var planilla = Planilla(
            new[] { "41234567", "Ana", "Silva", "Produccion", "MANANA" },
            new[] { "38765432", "Diego", "Rossi", "Produccion", "ROTATIVO" });

        var preview = await Previsualizar(planilla);
        preview.PersonasACrear.Should().Be(1);
        preview.FilasConProblemas.Should().ContainSingle()
            .Which.Problema.Should().Contain("ROTATIVO");

        var r = await Confirmar(planilla, preview.TokenDeConfirmacion);

        r.PersonasCreadas.Should().Be(1, "la misma cuenta que mostro el preview");
        _personasAgregadas.Should().ContainSingle().Which.FirstName.Should().Be("Ana");
    }

    /// <summary>
    /// Una segunda planilla sobre un grupo que YA tiene horario no promete asignaciones
    /// que despues no se van a crear. El preview y la confirmacion cuentan igual.
    /// </summary>
    [Test]
    public async Task Confirm_SegundaCargaSobreUnGrupoConHorario_NoDuplicaNiPromete()
    {
        var primera = Planilla(new[] { "41234567", "Ana", "Silva", "Produccion", "MANANA" });
        var p1 = await Previsualizar(primera);
        p1.AsignacionesDeTurno.Should().Be(5, "el grupo es nuevo");
        var r1 = await Confirmar(primera, p1.TokenDeConfirmacion);
        r1.AsignacionesDeTurno.Should().Be(5);

        // El grupo y sus asignaciones ya existen cuando llega la segunda planilla.
        _grupos.AddRange(_gruposAgregados);
        var asignacionesExistentes = _asignacionesAgregadas.ToList();
        _context.Setup(x => x.ScheduleAssignments)
                .Returns(CreateMockDbSet(asignacionesExistentes).Object);

        var segunda = Planilla(new[] { "38765432", "Diego", "Rossi", "Produccion", "MANANA" });
        var p2 = await Previsualizar(segunda);

        p2.AsignacionesDeTurno.Should().Be(0,
            "el grupo ya tiene sus cinco dias: el preview no puede prometer mas");
    }

    private static byte[] PlanillaConTarifa(params string[][] filas)
    {
        using var wb = new XLWorkbook();
        var hoja = wb.Worksheets.Add("Personas");
        var enc = new[] { "Documento", "Nombre", "Apellido", "Grupo", "Turno", "Tarifa por hora" };

        for (var c = 0; c < enc.Length; c++) hoja.Cell(1, c + 1).Value = enc[c];
        for (var f = 0; f < filas.Length; f++)
            for (var c = 0; c < filas[f].Length; c++)
                hoja.Cell(f + 2, c + 1).Value = filas[f][c];

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    // ---------- helpers de mock de DbSet (patron del proyecto) ----------

    private static Mock<DbSet<T>> CreateMockDbSet<T>(List<T> data) where T : class
    {
        var queryable = data.AsQueryable();
        var mockSet = new Mock<DbSet<T>>();

        mockSet.As<IAsyncEnumerable<T>>()
            .Setup(m => m.GetAsyncEnumerator(It.IsAny<CancellationToken>()))
            .Returns(() => new TestAsyncEnumerator<T>(data.GetEnumerator()));

        mockSet.As<IQueryable<T>>().Setup(m => m.Provider).Returns(() => new TestAsyncQueryProvider<T>(data.AsQueryable().Provider));
        mockSet.As<IQueryable<T>>().Setup(m => m.Expression).Returns(() => data.AsQueryable().Expression);
        mockSet.As<IQueryable<T>>().Setup(m => m.ElementType).Returns(() => data.AsQueryable().ElementType);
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
