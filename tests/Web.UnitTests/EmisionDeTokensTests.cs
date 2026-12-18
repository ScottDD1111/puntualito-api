using System.Reflection;
using CleanArchitecture.Application.Common.Interfaces;
using FluentAssertions;
using NUnit.Framework;

namespace CleanArchitecture.Web.UnitTests;

/// <summary>
/// Guardas sobre quién puede pedir un JWT.
///
/// `IJwtService` NO verifica credenciales: emite el token de una sesión que alguien ya
/// autenticó antes. Por eso lo único que debería aceptar es un identificador interno
/// —un `PersonaId`—, que solo se consigue DESPUÉS de haber verificado a la persona.
///
/// Había tres métodos que emitían un token a partir de un nombre de usuario o un mail, datos
/// que cualquiera conoce. El peor se llamaba `CreateToken(userName, password)`: recibía el
/// password y nunca lo miraba, línea por línea idéntico a `CreateTokenWithoutPassword`. No lo
/// llamaba nadie, pero estaba vivo en la interfaz pública de autenticación, que es exactamente
/// donde alguien que necesite "un login" va a buscar.
///
/// Estos tests existen para que no vuelvan.
/// </summary>
[TestFixture]
public class EmisionDeTokensTests
{
    private static MethodInfo[] MetodosDelServicioDeTokens =>
        typeof(IJwtService).GetMethods(BindingFlags.Public | BindingFlags.Instance);

    [Test]
    public void NingunMetodoRecibeUnPassword()
    {
        // Un parámetro llamado password en un emisor de tokens promete una verificación que
        // esta interfaz no hace. O lo verifica de verdad, o no lo pide.
        foreach (var metodo in MetodosDelServicioDeTokens)
        {
            foreach (var parametro in metodo.GetParameters())
            {
                parametro.Name!.ToLowerInvariant().Should().NotContain("password",
                    $"{metodo.Name} pediría una credencial que no va a comprobar");
            }
        }
    }

    [Test]
    public void NingunMetodoEmiteUnTokenAPartirDeUnDatoPublico()
    {
        // Nombre de usuario y mail los conoce cualquiera: no alcanzan para pedir una sesión.
        var publicos = new[] { "username", "useremail", "email", "usuario", "mail" };

        foreach (var metodo in MetodosDelServicioDeTokens)
        {
            foreach (var parametro in metodo.GetParameters())
            {
                var nombre = parametro.Name!.ToLowerInvariant();

                publicos.Should().NotContain(nombre,
                    $"{metodo.Name} emitiría una sesión con un dato que no prueba identidad; " +
                    "el identificador tiene que venir de haber verificado a la persona");
            }
        }
    }

    [Test]
    public void ElUnicoCaminoPideUnIdentificadorInterno()
    {
        MetodosDelServicioDeTokens.Should().HaveCount(1,
            "cada método de más es otra puerta por la que se puede emitir una sesión");

        var metodo = MetodosDelServicioDeTokens.Single();
        var parametros = metodo.GetParameters();

        parametros.Should().HaveCount(1);
        parametros[0].ParameterType.Should().Be<Guid>(
            "un Guid de Persona solo se consigue despues de haber verificado a alguien; " +
            "un string de usuario o mail lo escribe cualquiera");
    }
}
