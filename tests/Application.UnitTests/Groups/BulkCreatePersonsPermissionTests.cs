using CleanArchitecture.Application.Features.Groups.Commands.BulkCreatePersons;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Groups;

/// <summary>
/// Cubre la regla de quien puede usar la importacion masiva por Excel.
///
/// Contexto: hasta la task 001 solo un DIRECTOR asignado al grupo exacto podia importar,
/// lo que dejaba sin forma de cargar empleados a cualquier empresa con el rol DIRECTOR
/// apagado. Ahora el ADMIN del tenant tambien puede.
///
/// El aislamiento por tenant NO se testea aca porque no vive en esta regla: lo garantiza
/// ValidateUserAndPermissions, que solo resuelve grupos del tenant de la persona
/// autenticada antes de llamar a EvaluateCreationPermission.
/// </summary>
[TestFixture]
public class BulkCreatePersonsPermissionTests
{
    private static readonly Guid UsuarioActual = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid OtraPersona = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private const string ErrorGrupoAjeno = "Solo puede importar personas en el grupo que usted dirige";
    private const string ErrorSinPermiso = "Solo un Administrador o el Director del grupo pueden realizar importación masiva de personas";

    [Test]
    public void AdminPuedeImportarEnCualquierGrupo()
    {
        // Un ADMIN importa sobre un grupo que dirige otra persona: tiene que poder.
        var (isValid, error) = BulkCreatePersonsCommandHandler.EvaluateCreationPermission(
            isAdmin: true,
            isDirector: false,
            currentUserId: UsuarioActual,
            groupDirectorPersonaId: OtraPersona);

        isValid.Should().BeTrue();
        error.Should().BeEmpty();
    }

    [Test]
    public void DirectorPuedeImportarSoloEnSuGrupo()
    {
        var (isValid, error) = BulkCreatePersonsCommandHandler.EvaluateCreationPermission(
            isAdmin: false,
            isDirector: true,
            currentUserId: UsuarioActual,
            groupDirectorPersonaId: UsuarioActual);

        isValid.Should().BeTrue();
        error.Should().BeEmpty();
    }

    [Test]
    public void DirectorEnOtroGrupoEsRechazado()
    {
        var (isValid, error) = BulkCreatePersonsCommandHandler.EvaluateCreationPermission(
            isAdmin: false,
            isDirector: true,
            currentUserId: UsuarioActual,
            groupDirectorPersonaId: OtraPersona);

        isValid.Should().BeFalse();
        // El mensaje se verifica textual: es el que ya veia el usuario antes del cambio.
        error.Should().Be(ErrorGrupoAjeno);
    }

    [Test]
    public void AdminYDirectorNoQuedaRestringidoAlGrupo()
    {
        // Precedencia: si tiene ADMIN, la restriccion de grupo del DIRECTOR no aplica.
        var (isValid, error) = BulkCreatePersonsCommandHandler.EvaluateCreationPermission(
            isAdmin: true,
            isDirector: true,
            currentUserId: UsuarioActual,
            groupDirectorPersonaId: OtraPersona);

        isValid.Should().BeTrue();
        error.Should().BeEmpty();
    }

    [Test]
    public void SinRolRelevanteEsRechazado()
    {
        // LEADER o WORKER: ninguno de los dos flags llega en true.
        var (isValid, error) = BulkCreatePersonsCommandHandler.EvaluateCreationPermission(
            isAdmin: false,
            isDirector: false,
            currentUserId: UsuarioActual,
            groupDirectorPersonaId: UsuarioActual);

        isValid.Should().BeFalse();
        error.Should().Be(ErrorSinPermiso);
    }

    [Test]
    public void GrupoSinDirectorAsignadoRechazaADirector()
    {
        // DirectorPersonaId null no debe matchear con el usuario actual.
        var (isValid, error) = BulkCreatePersonsCommandHandler.EvaluateCreationPermission(
            isAdmin: false,
            isDirector: true,
            currentUserId: UsuarioActual,
            groupDirectorPersonaId: null);

        isValid.Should().BeFalse();
        error.Should().Be(ErrorGrupoAjeno);
    }
}
