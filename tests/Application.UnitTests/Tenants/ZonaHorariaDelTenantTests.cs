using CleanArchitecture.Application.Features.Tenants.Commands.UpdateTenant;
using CleanArchitecture.Application.Tenants.Commands.CreateTenant;
using CleanArchitecture.Application.Tenants.Dtos;
using CleanArchitecture.Domain.Helpers;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Tenants;

/// <summary>
/// La zona horaria de la empresa, validada en LAS DOS puertas y con un solo criterio.
///
/// POR QUE ESTO TIENE TESTS: habia dos agujeros que se tapaban entre si.
///
///   1. EL UPDATE NO VALIDABA LA ZONA. Solo NotEmpty y MaximumLength(50), asi que un PUT con
///      Timezone="basura" entraba. El Create si la validaba desde el principio: la misma regla
///      aplicada a una sola de las dos puertas. Alcanzaba con editar la empresa UNA vez.
///
///   2. EL CRITERIO DEL CREATE ERA PERMISIVO. Si el lookup fallaba, aceptaba cualquier cosa que
///      EMPEZARA con "America/", "Europe/" o "Asia/", asi que "America/Nonexistent" pasaba.
///
/// Y la consecuencia no era cosmetica: con una zona que no resuelve, la empresa entera calcula
/// sus horas en UTC —corridas por el offset— y la query del historial devolvia 500 hasta que
/// alguien arreglara el campo a mano en la base, porque usaba FindSystemTimeZoneById, que lanza.
///
/// Ahora hay UNA definicion de "zona valida" (HoraLocalDelTenant.EsZonaReconocida) y la usan los
/// dos validadores de tenant, el de dispositivos y los cinco caminos de marcaje.
/// </summary>
[TestFixture]
public class ZonaHorariaDelTenantTests
{
    private UpdateTenantCommandValidator _update = null!;

    [SetUp]
    public void SetUp() => _update = new UpdateTenantCommandValidator();

    private static UpdateTenantCommand ConZona(string zona) => new()
    {
        TenantId = Guid.NewGuid(),
        Data = new UpdateTenantDto
        {
            Name = "Empresa de prueba",
            Timezone = zona,
            MaxUsers = 10,
            MaxPersons = 50,
            IsActive = true
        }
    };

    [TestCase("America/Argentina/Buenos_Aires")]
    [TestCase("Europe/Madrid")]
    [TestCase("UTC")]
    public void ElUpdateAceptaUnaZonaDeVerdad(string zona)
    {
        _update.Validate(ConZona(zona)).IsValid.Should().BeTrue();
    }

    [TestCase("America/Nonexistent")]
    [TestCase("Europe/Atlantis")]
    [TestCase("Asia/Narnia")]
    public void ElUpdateRECHAZAUnPrefijoCreiblePeroInventado(string zona)
    {
        // Los tres pasaban el criterio viejo del Create por el solo hecho de empezar con un
        // prefijo conocido, y el Update no los miraba en absoluto.
        var resultado = _update.Validate(ConZona(zona));

        resultado.IsValid.Should().BeFalse(
            "un prefijo creible no es una zona: con esto la empresa calculaba sus horas en UTC");
    }

    [TestCase("basura")]
    [TestCase("Marte/Olympus_Mons")]
    [TestCase("-03:00")]
    public void ElUpdateRechazaCualquierCosaQueNoResuelva(string zona)
    {
        _update.Validate(ConZona(zona)).IsValid.Should().BeFalse();
    }

    [Test]
    public void ElUpdateSigueExigiendoQueNoVengaVacia()
    {
        _update.Validate(ConZona("")).IsValid.Should().BeFalse();
    }

    // ─────────────────────────────────────────────────────────────────────────────
    // Que el criterio sea UNO
    // ─────────────────────────────────────────────────────────────────────────────

    [Test]
    public void HayUnaSolaDefinicionDeZonaValidaYEstaEnElDominio()
    {
        // Si alguien vuelve a escribir su propio TryFindSystemTimeZoneById en un validador,
        // este test no lo atrapa, pero deja escrito cual es el criterio y donde vive. Lo que si
        // se fija es que los casos de borde dan lo mismo por los dos caminos.
        foreach (var zona in new[] { "Europe/Madrid", "America/Nonexistent", "basura", "UTC" })
        {
            var porElHelper = HoraLocalDelTenant.EsZonaReconocida(zona);
            var porElValidador = _update.Validate(ConZona(zona)).IsValid;

            porElValidador.Should().Be(porElHelper,
                $"'{zona}' tiene que valer lo mismo en el helper y en el validador");
        }
    }

    [Test]
    public void UnaZonaQueNoResuelveNoHaceLanzarAlCalculo()
    {
        // La contracara del arreglo: aunque un dato malo llegue a la base por otro camino, las
        // conversiones ya no lanzan. Antes FindSystemTimeZoneById tiraba y el historial entero
        // devolvia 500.
        var acto = () => HoraLocalDelTenant.AUtc(
            new DateTime(2026, 10, 14, 0, 0, 0), "Marte/Olympus_Mons", out _);

        acto.Should().NotThrow();
        acto().Should().Be(new DateTime(2026, 10, 14, 0, 0, 0, DateTimeKind.Utc),
            "sin zona reconocible se trata como UTC, y se avisa por el out");
    }
    // ─────────────────────────────────────────────────────────────────────────────
    // La otra puerta: el alta
    // ─────────────────────────────────────────────────────────────────────────────

    private static CreateTenantCommand AltaConZona(string zona) => new()
    {
        TenantCode = "PRUEBA",
        Name = "Empresa de prueba",
        Timezone = zona,
        AdminEmail = "admin@prueba.com",
        AdminFirstName = "Admin",
        AdminLastName = "Prueba",
        AdminPassword = "Prueba123!",
        EnabledModes = new List<string> { "SELF_SERVICE" }
    };

    [TestCase("America/Argentina/Buenos_Aires")]
    [TestCase("Europe/Madrid")]
    [TestCase("UTC")]
    public void ElAltaAceptaUnaZonaDeVerdad(string zona)
    {
        new CreateTenantCommandValidator().Validate(AltaConZona(zona))
            .IsValid.Should().BeTrue();
    }

    [TestCase("America/Nonexistent")]
    [TestCase("Europe/Atlantis")]
    [TestCase("Asia/Narnia")]
    public void ElAltaRECHAZAUnPrefijoCreiblePeroInventado(string zona)
    {
        // ESTOS TRES PASABAN. El criterio viejo, ante un fallo del lookup, aceptaba cualquier
        // cosa que empezara con "America/", "Europe/" o "Asia/". Era la via por la que una
        // empresa nacia con una zona que no resuelve.
        var resultado = new CreateTenantCommandValidator().Validate(AltaConZona(zona));

        resultado.IsValid.Should().BeFalse();
        resultado.Errors.Should().Contain(e => e.PropertyName == "Timezone");
    }

    [Test]
    public void LasDosPuertasUsanElMismoCriterio()
    {
        // Era el problema de fondo: dos puertas al mismo campo con criterios distintos.
        foreach (var zona in new[]
                 { "Europe/Madrid", "UTC", "America/Nonexistent", "basura", "Marte/Olympus_Mons" })
        {
            var alta = new CreateTenantCommandValidator().Validate(AltaConZona(zona))
                .Errors.All(e => e.PropertyName != "Timezone");
            var edicion = _update.Validate(ConZona(zona))
                .Errors.All(e => e.PropertyName != "Data.Timezone");

            edicion.Should().Be(alta, $"'{zona}' tiene que valer lo mismo al crear y al editar");
        }
    }
}
