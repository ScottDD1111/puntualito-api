using System.Reflection;
using CleanArchitecture.Application.Common.Security;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Application.UnitTests.Common.Seguridad;

/// <summary>
/// Que los endpoints de lectura sensibles sigan exigiendo rol.
///
/// POR QUE ESTO TIENE TESTS: el barrido multi-tenant de esta sesion resolvio DE QUE EMPRESA son los
/// datos y nunca miro QUE ROL puede pedirlos. AlcanceDeEmpresa resuelve alcance, no autoriza: solo
/// distingue SUPER_ADMIN. Quedaron cinco agujeros, todos de LECTURA, todos explotables por un WORKER
/// con su token legitimo, y en los cinco casos las ESCRITURAS hermanas de la misma carpeta si pedian
/// ADMIN. El criterio se habia aplicado a los commands y no a las queries.
///
/// Lo que mas duele de esa lista: el GET de codigos de activacion devolvia nombre + documento +
/// codigo en claro de toda la empresa, y activar una cuenta es anonimo y pide exactamente codigo +
/// documento. Un empleado se bajaba la hoja y activaba la cuenta de quien quisiera.
///
/// Este test no prueba comportamiento: prueba que la guarda SIGA PUESTA. Borrar un atributo es un
/// cambio de una linea que no rompe ningun test funcional y no se nota en una revision.
/// </summary>
[TestFixture]
public class EndpointesQueExigenRolTests
{
    /// <summary>
    /// Nombre del Query o Command, y los roles que tiene que exigir.
    /// </summary>
    private static readonly object[] Protegidos =
    {
        // Codigos de activacion: el par codigo+documento activa una cuenta.
        new object[] { "GetActivationCodesQuery", new[] { "ADMIN", "SUPER_ADMIN" } },
        new object[] { "RegenerateActivationCodeCommand", new[] { "ADMIN", "SUPER_ADMIN" } },

        // Dispositivos: la ApiKey es toda la autenticacion de los webhooks anonimos.
        new object[] { "GetDeviceByIdQuery", new[] { "ADMIN", "SUPER_ADMIN" } },
        new object[] { "GetDevicesQuery", new[] { "ADMIN", "SUPER_ADMIN" } },

        // Sueldos. laborCosts es el unico flag que nace prendido, asi que estaba abierto en
        // todos los tenants.
        new object[] { "GetHourlyRatesQuery", new[] { "ADMIN", "SUPER_ADMIN" } },
        new object[] { "GetHourlyRateByIdQuery", new[] { "ADMIN", "SUPER_ADMIN" } },
        new object[] { "ResolveRateQuery", new[] { "ADMIN", "SUPER_ADMIN" } },
        new object[] { "GetEarningsReportQuery", new[] { "ADMIN", "SUPER_ADMIN" } },

        // Reportes. Sin DIRECTOR a proposito: ninguna pantalla viva de director los llama, y el
        // rol a secas no alcanzaria porque habria que acotar al grupo asignado.
        new object[] { "GetPersonAttendanceDetailQuery", new[] { "ADMIN", "SUPER_ADMIN" } },
        new object[] { "GetAttendanceConsolidatedQuery", new[] { "ADMIN", "SUPER_ADMIN" } },
        new object[] { "GetGroupDetailQuery", new[] { "ADMIN", "SUPER_ADMIN" } }
    };

    private static Assembly Application => typeof(AuthorizeAttribute).Assembly;

    [TestCaseSource(nameof(Protegidos))]
    public void SigueExigiendoElRol(string nombreDelTipo, string[] rolesEsperados)
    {
        var tipo = Application.GetTypes().SingleOrDefault(t => t.Name == nombreDelTipo);

        tipo.Should().NotBeNull(
            $"{nombreDelTipo} tendria que existir; si se renombro, actualiza esta lista en vez de " +
            "borrar la entrada, o la guarda se pierde sin que nadie se entere");

        var atributos = tipo!.GetCustomAttributes<AuthorizeAttribute>().ToList();

        atributos.Should().NotBeEmpty(
            $"{nombreDelTipo} es una lectura sensible y perdio su [Authorize]: sin el, cualquier " +
            "usuario autenticado —incluido un WORKER— puede pedirlo");

        var declarados = atributos
            .SelectMany(a => a.Roles.Split(','))
            .Select(r => r.Trim())
            .Where(r => r.Length > 0)
            .ToList();

        declarados.Should().BeEquivalentTo(rolesEsperados,
            $"{nombreDelTipo} tiene que exigir exactamente {string.Join(", ", rolesEsperados)}");
    }

    [Test]
    public void NingunRolDeclaradoEstaMalEscrito()
    {
        // Una clave mal escrita no falla: simplemente no la tiene nadie, y el endpoint queda
        // cerrado para todos. Es el modo de falla silencioso al que hay que tenerle mas respeto.
        var existentes = new[] { "SUPER_ADMIN", "ADMIN", "DIRECTOR", "LEADER", "WORKER" };

        var declarados = Application.GetTypes()
            .SelectMany(t => t.GetCustomAttributes<AuthorizeAttribute>())
            .SelectMany(a => a.Roles.Split(','))
            .Select(r => r.Trim())
            .Where(r => r.Length > 0)
            .Distinct()
            .ToList();

        declarados.Should().OnlyContain(r => existentes.Contains(r),
            "las claves tienen que ser las de la tabla Roles: " + string.Join(", ", existentes));
    }
}
