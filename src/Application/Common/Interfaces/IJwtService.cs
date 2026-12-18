namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Emite el JWT de una sesion YA autenticada.
///
/// OJO: nada de lo que hay aca verifica credenciales. Quien llame a esto tiene que haber
/// comprobado la identidad antes — hoy lo hace LoginPersonaCommandHandler con VerifyPassword,
/// o la activacion contra el codigo + documento.
///
/// Por eso el unico metodo que queda recibe un PersonaId: un identificador interno que solo
/// se consigue DESPUES de verificar a alguien. Habia tres mas, todos muertos, que emitian un
/// token a partir de un nombre de usuario o un mail —datos que cualquiera conoce—:
///
///   CreateToken(userName, password)   recibia el password y NUNCA lo miraba. Era identica,
///                                     linea por linea, a la de abajo. El nombre y la firma
///                                     mentian: cualquiera que buscara "un login" la iba a
///                                     encontrar en la interfaz publica de autenticacion y la
///                                     iba a usar creyendo que validaba.
///   CreateTokenWithoutPassword(userName)
///   CreateTokenForPersonaByEmail(email)
///
/// Estaban etiquetadas "for backwards compatibility", pero no habia con que ser compatible:
/// cero llamadores en src/ y en tests/, y cero clientes en produccion.
/// </summary>
public interface IJwtService
{
    Task<string> CreateTokenForPersona(Guid personaId);
}
