using CleanArchitecture.Application.Common.Behaviours;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;
using FluentAssertions;
using MediatR;
using Moq;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Behaviours;

/// <summary>
/// El chequeo de rol declarativo: [Authorize(Roles = "...")] sobre un Command o Query.
///
/// POR QUE ESTO TIENE TESTS: el mecanismo existia y NO FUNCIONABA. El behaviour preguntaba por
/// IIdentityService, que resuelve contra el UserManager de ASP.NET Identity, pero los roles de este
/// producto viven en PersonaRoles y la tabla AspNetUsers ni siquiera existe en la base.
///
/// O sea que no estaba "inexacto": era una mina. El primero que pusiera el atributo sobre un Query
/// iba a romper ese endpoint para TODOS, administradores incluidos, porque la consulta no encontraba
/// al usuario y devolvia false. Por eso no lo usaba nadie.
///
/// Ahora que cinco endpoints de lectura dependen de el, los dos lados tienen que estar cubiertos: que
/// NIEGUE a quien no tiene el rol, y —lo que se habria roto antes— que DEJE PASAR a quien si lo tiene.
/// </summary>
[TestFixture]
public class AuthorizationBehaviourTests
{
    private static readonly Guid Persona = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Authorize(Roles = "ADMIN,SUPER_ADMIN")]
    private record QueryConRol : IRequest<string>;

    [Authorize(Roles = "ADMIN")]
    private record QueryConUnSoloRol : IRequest<string>;

    [Authorize(Policy = "AlgunaPolitica")]
    private record QueryConPolitica : IRequest<string>;

    private record QuerySinAtributo : IRequest<string>;

    private Mock<IUser> _usuario = null!;
    private Mock<IRolePermissionService> _roles = null!;
    private bool _siguioElPipeline;

    [SetUp]
    public void SetUp()
    {
        _usuario = new Mock<IUser>();
        _usuario.Setup(u => u.PersonaId).Returns(Persona.ToString());
        _roles = new Mock<IRolePermissionService>();
        _siguioElPipeline = false;
    }

    private Task<string> Ejecutar<T>(T request) where T : notnull
    {
        var behaviour = new AuthorizationBehaviour<T, string>(_usuario.Object, _roles.Object);
        return behaviour.Handle(request, () =>
        {
            _siguioElPipeline = true;
            return Task.FromResult("ok");
        }, CancellationToken.None);
    }

    [Test]
    public async Task DejaPasarAlQueTieneElRol()
    {
        // ESTE es el test que habria fallado antes del arreglo: el ADMIN legitimo quedaba afuera.
        _roles.Setup(r => r.HasAnyRoleAsync(Persona, It.IsAny<string[]>())).ReturnsAsync(true);

        var resultado = await Ejecutar(new QueryConRol());

        resultado.Should().Be("ok");
        _siguioElPipeline.Should().BeTrue();
    }

    [Test]
    public async Task NiegaAlQueNoTieneNingunoDeLosRoles()
    {
        _roles.Setup(r => r.HasAnyRoleAsync(Persona, It.IsAny<string[]>())).ReturnsAsync(false);

        await FluentActions.Awaiting(() => Ejecutar(new QueryConRol()))
            .Should().ThrowAsync<ForbiddenAccessException>();

        _siguioElPipeline.Should().BeFalse("el handler no se tiene que haber ejecutado");
    }

    [Test]
    public async Task PreguntaPorLosRolesExactosQueDeclaraElAtributo()
    {
        // Si el split por coma o el Trim se rompieran, preguntaria por "ADMIN,SUPER_ADMIN" como
        // una sola clave y nadie la tendria nunca.
        string[]? pedidos = null;
        _roles.Setup(r => r.HasAnyRoleAsync(Persona, It.IsAny<string[]>()))
            .Callback<Guid, string[]>((_, claves) => pedidos = claves)
            .ReturnsAsync(true);

        await Ejecutar(new QueryConRol());

        pedidos.Should().BeEquivalentTo(new[] { "ADMIN", "SUPER_ADMIN" });
    }

    [Test]
    public async Task ConUnSoloRolTambienPreguntaBien()
    {
        string[]? pedidos = null;
        _roles.Setup(r => r.HasAnyRoleAsync(Persona, It.IsAny<string[]>()))
            .Callback<Guid, string[]>((_, claves) => pedidos = claves)
            .ReturnsAsync(true);

        await Ejecutar(new QueryConUnSoloRol());

        pedidos.Should().BeEquivalentTo(new[] { "ADMIN" });
    }

    [Test]
    public async Task SinAtributoNiSiquieraConsultaLosRoles()
    {
        // Es lo que hace barato tener el behaviour en TODOS los requests del pipeline.
        var resultado = await Ejecutar(new QuerySinAtributo());

        resultado.Should().Be("ok");
        _roles.Verify(r => r.HasAnyRoleAsync(It.IsAny<Guid>(), It.IsAny<string[]>()), Times.Never);
        _usuario.Verify(u => u.PersonaId, Times.Never);
    }

    [Test]
    public async Task SinSesionNiega()
    {
        _usuario.Setup(u => u.PersonaId).Returns((string?)null);

        await FluentActions.Awaiting(() => Ejecutar(new QueryConRol()))
            .Should().ThrowAsync<UnauthorizedAccessException>();

        _siguioElPipeline.Should().BeFalse();
    }

    [Test]
    public async Task ConUnPersonaIdQueNoEsGuidNiegaEnVezDeExplotar()
    {
        // Falla CERRADO, igual que AlcanceDeEmpresa: un claim corrupto no puede ser una puerta.
        _usuario.Setup(u => u.PersonaId).Returns("no-soy-un-guid");

        await FluentActions.Awaiting(() => Ejecutar(new QueryConRol()))
            .Should().ThrowAsync<ForbiddenAccessException>();

        _siguioElPipeline.Should().BeFalse();
        _roles.Verify(r => r.HasAnyRoleAsync(It.IsAny<Guid>(), It.IsAny<string[]>()), Times.Never);
    }

    [Test]
    public async Task LasPoliticasAvisanEnVezDeDejarPasarEnSilencio()
    {
        // Las politicas siguen sin implementarse. Devolver false en silencio seria repetir el
        // problema que motivo todo esto: una guarda que parece puesta y no lo esta.
        _roles.Setup(r => r.HasAnyRoleAsync(It.IsAny<Guid>(), It.IsAny<string[]>())).ReturnsAsync(true);

        await FluentActions.Awaiting(() => Ejecutar(new QueryConPolitica()))
            .Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*no estan implementadas*");

        _siguioElPipeline.Should().BeFalse();
    }
}
