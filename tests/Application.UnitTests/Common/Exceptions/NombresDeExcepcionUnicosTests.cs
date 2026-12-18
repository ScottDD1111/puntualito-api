using System.Reflection;
using CleanArchitecture.Application.Common.Exceptions;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Exceptions;

/// <summary>
/// Que no haya DOS excepciones con el mismo nombre en la solucion.
///
/// POR QUE ESTO TIENE TESTS: el handler global (Web/Infrastructure/CustomExceptionHandler)
/// mapea por TIPO, con un diccionario cuya clave es `typeof(ForbiddenAccessException)`. Si
/// existe otra clase que tambien se llama ForbiddenAccessException en otro namespace, el
/// `throw` de un archivo resuelve a una o a la otra segun los `using` de ESE archivo. Las dos
/// se llaman igual, las dos heredan de Exception, las dos compilan. Pero solo una esta en el
/// diccionario.
///
/// La que no esta cae en el catch generico y sale como 500. O sea: el servidor contesta
/// "error interno" cuando en realidad habia funcionado bien y la respuesta correcta era 403.
///
/// Habia TRES ForbiddenAccessException duplicadas (GetTenantsQuery, GetSuperAdminDashboard,
/// GetTenantDashboard) y una NotFoundException duplicada (GetDirectorDashboard). Sintomas
/// medidos: GET /api/tenants/{id} y GET /api/dashboard/super-admin devolvian 500 a un ADMIN
/// en vez de 403, con el cuerpo diciendo `"exceptionType":"ForbiddenAccessException"` al lado
/// del `"status":500` — el nombre correcto y el codigo equivocado, que es exactamente lo
/// confuso del asunto.
///
/// Este test no mira endpoints: mira el ensamblado. Si alguien vuelve a declarar una clase con
/// uno de estos nombres fuera de Common.Exceptions, falla aca y no en produccion.
/// </summary>
[TestFixture]
public class NombresDeExcepcionUnicosTests
{
    /// <summary>
    /// Los nombres que el handler global mapea por tipo. Un duplicado de cualquiera de estos
    /// se convierte en un 500 silencioso.
    /// </summary>
    private static readonly string[] NombresQueElHandlerMapea =
    {
        "ForbiddenAccessException",
        "NotFoundException",
        "ValidationException",
        "FeatureDisabledException",
        "SendEmailException"
    };

    private static Assembly EnsambladoDeApplication => typeof(ForbiddenAccessException).Assembly;

    [TestCaseSource(nameof(NombresQueElHandlerMapea))]
    public void NoHayDosClasesConElMismoNombre(string nombre)
    {
        var declaradas = EnsambladoDeApplication.GetTypes()
            .Where(t => t.Name == nombre && typeof(Exception).IsAssignableFrom(t))
            .ToList();

        declaradas.Should().HaveCountLessThanOrEqualTo(1,
            $"hay {declaradas.Count} clases llamadas {nombre} en Application: " +
            string.Join(" | ", declaradas.Select(t => t.FullName)) +
            ". Dos tipos con el mismo nombre hacen que el throw resuelva a uno o a otro segun " +
            "los using del archivo, y el handler global solo conoce uno: el otro sale como 500.");
    }

    [Test]
    public void LaForbiddenAccessExceptionVivEnCommonExceptions()
    {
        // Si alguien la mueve, el handler global deja de mapearla y vuelve el 500.
        typeof(ForbiddenAccessException).Namespace
            .Should().Be("CleanArchitecture.Application.Common.Exceptions");
    }

    [Test]
    public void LaForbiddenAccessExceptionAceptaUnMensaje()
    {
        // Los endpoints muestran ex.Message en el detail del 403. Sin este ctor, quien queria
        // explicar POR QUE no habia permiso no tenia donde ponerlo y terminaba tirando un
        // Exception pelado, que es como empezo todo esto.
        var conMensaje = new ForbiddenAccessException("porque no");

        conMensaje.Message.Should().Be("porque no");
        typeof(ForbiddenAccessException).GetConstructor(Type.EmptyTypes)
            .Should().NotBeNull("el ctor sin mensaje lo usa AuthorizationBehaviour");
    }

    [Test]
    public void NingunaExcepcionDeApplicationSeDeclaraFueraDeCommonExceptions()
    {
        // La regla general, mas amplia que la lista de arriba: una excepcion nueva declarada
        // al final de un archivo de query —como estaban las cuatro— no la ve nadie en la
        // revision y el handler global no la mapea.
        var fueraDeLugar = EnsambladoDeApplication.GetTypes()
            .Where(t => typeof(Exception).IsAssignableFrom(t)
                        && t.IsPublic
                        && t.Namespace != null
                        && !t.Namespace.StartsWith("CleanArchitecture.Application.Common.Exceptions"))
            .Select(t => t.FullName)
            .ToList();

        fueraDeLugar.Should().BeEmpty(
            "estas excepciones estan declaradas fuera de Common.Exceptions, asi que el handler " +
            "global no las mapea y van a salir como 500: " + string.Join(" | ", fueraDeLugar));
    }
}
