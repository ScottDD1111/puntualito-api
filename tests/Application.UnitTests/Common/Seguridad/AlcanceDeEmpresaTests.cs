using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Seguridad;
using FluentAssertions;
using Moq;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Seguridad;

/// <summary>
/// A que empresa queda acotada una consulta.
///
/// POR QUE ESTO TIENE TESTS: el 2026-10-12 se verifico en vivo una fuga de datos entre
/// empresas. `GET /api/groups/{groupId}/persons` recibia el id por la ruta y lo usaba tal
/// cual: el ADMIN de "Stark Industries", con su propio token valido, obtuvo la nomina de un
/// grupo de "Wakanda Design Group" —nombres, apellidos y numeros de documento—.
///
/// La consulta no estaba mal escrita: no tenia con que escribirse bien. El handler ni
/// inyectaba algo que supiera quien preguntaba. Este helper es ese criterio en un solo lugar,
/// y estos tests lo fijan.
/// </summary>
[TestFixture]
public class AlcanceDeEmpresaTests
{
    private static readonly Guid Persona = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid Empresa = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private Mock<IUser> _usuario = null!;
    private Mock<ITenantContextService> _contexto = null!;
    private Mock<IRolePermissionService> _roles = null!;

    [SetUp]
    public void SetUp()
    {
        _usuario = new Mock<IUser>();
        _usuario.Setup(x => x.PersonaId).Returns(Persona.ToString());

        _contexto = new Mock<ITenantContextService>();
        _contexto.Setup(x => x.GetTenantId()).Returns(Empresa);

        _roles = new Mock<IRolePermissionService>();
        _roles.Setup(x => x.HasRoleAsync(It.IsAny<Guid>(), It.IsAny<string>())).ReturnsAsync(false);
    }

    private Task<Guid?> Resolver() =>
        AlcanceDeEmpresa.DeQuienPreguntaAsync(_usuario.Object, _contexto.Object, _roles.Object);

    [Test]
    public async Task UnUsuarioNormalQuedaAcotadoASuEmpresa()
    {
        (await Resolver()).Should().Be(Empresa,
            "una consulta suya no puede devolver nada de otra empresa");
    }

    /// <summary>
    /// El SUPER_ADMIN no tiene empresa propia: es el unico que ve todas. `null` significa
    /// "sin limite", y tiene que salir SOLO por este camino.
    /// </summary>
    [Test]
    public async Task ElSuperAdminNoQuedaAcotado()
    {
        _roles.Setup(x => x.HasRoleAsync(Persona, "SUPER_ADMIN")).ReturnsAsync(true);

        (await Resolver()).Should().BeNull();
    }

    /// <summary>
    /// EL TEST QUE IMPORTA. Si no se puede determinar la empresa, hay que fallar, no devolver
    /// `null`: `null` es "ve todo". Un error de contexto convertido en permiso total es
    /// exactamente la fuga que esto viene a cerrar.
    /// </summary>
    [Test]
    public async Task SinEmpresaYSinSerSuperAdmin_Falla_NoDevuelveNull()
    {
        _contexto.Setup(x => x.GetTenantId()).Returns((Guid?)null);

        // OJO: hay que AWAITear el ThrowAsync. Sin el await la asercion no corre y el test
        // pasa siempre — se verifico rompiendo el helper a proposito y viendo los 7 en verde.
        await FluentActions.Awaiting(Resolver).Should().ThrowAsync<UnauthorizedAccessException>(
            "ante la duda no se muestra nada; devolver null seria dar acceso a todas las empresas");
    }

    [Test]
    [TestCase(null)]
    [TestCase("")]
    [TestCase("no-es-un-guid")]
    public async Task SinSesionValida_Falla(string? personaId)
    {
        _usuario.Setup(x => x.PersonaId).Returns(personaId);

        await FluentActions.Awaiting(Resolver).Should().ThrowAsync<UnauthorizedAccessException>();
    }

    /// <summary>
    /// El rol se consulta contra la persona de la SESION. Si se consultara contra un id que
    /// venga del pedido, cualquiera podria declararse SUPER_ADMIN y ver todas las empresas.
    /// </summary>
    [Test]
    public async Task ElRolSeConsultaContraLaPersonaDeLaSesion()
    {
        await Resolver();

        _roles.Verify(x => x.HasRoleAsync(Persona, "SUPER_ADMIN"), Times.Once);
    }
}
