using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Helpers;
using MediatR;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.ActivationCodes;

// ============================================================
// Listar los codigos para imprimir y repartir
// Spec: specs/puesta-en-marcha/design.md, seccion 3
// ============================================================

// Devuelve nombre + documento + el codigo EN CLARO de toda la empresa, y activar es anonimo
// y pide exactamente codigo + documento. Sin rol, un WORKER se bajaba la hoja entera y
// activaba la cuenta de cualquier companero en su telefono. El frontend ya lo tenia detras
// de allowedRoles=['ADMIN'] en /admin/puesta-en-marcha: la guarda estaba en la UI y no aca.
[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public record GetActivationCodesQuery : IRequest<ActivationCodesResult>;

public class ActivationCodesResult
{
    public List<ActivationCodeDto> Codigos { get; init; } = new();
}

public record ActivationCodeDto(
    Guid PersonaId,
    string NombreCompleto,
    string? Documento,
    string? Grupo,
    string Codigo,
    DateTime VenceEl,
    string Estado);

public class GetActivationCodesQueryHandler : IRequestHandler<GetActivationCodesQuery, ActivationCodesResult>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public GetActivationCodesQueryHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<ActivationCodesResult> Handle(GetActivationCodesQuery request, CancellationToken cancellationToken)
    {
        var tenantId = _currentUser.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return new ActivationCodesResult();
        }

        var ahora = DateTime.UtcNow;

        // Solo el codigo VIGENTE de cada persona. Los viejos (regenerados, usados) quedan en
        // la tabla para poder mirar que paso, pero no se imprimen: una lista con dos codigos
        // para la misma persona garantiza que se reparta el que no sirve.
        var codigos = await _context.ActivationCodes
            .AsNoTracking()
            .Where(c => c.TenantId == tenantId && !c.Invalidated)
            .Select(c => new
            {
                c.PersonaId,
                c.Code,
                c.ExpiresAt,
                c.UsedAt,
                c.Invalidated,
                c.Created,
                Persona = c.Persona,
                // El grupo NO es un adorno: el dueno imprime esta hoja y reparte los
                // papelitos. Sin el grupo tiene que ir persona por persona preguntando
                // quien es de Planta y quien de Deposito. Con 60, es inviable.
                Grupo = c.Persona != null && c.Persona.Group != null ? c.Persona.Group.Name : null,
            })
            .ToListAsync(cancellationToken);

        var porPersona = codigos
            .GroupBy(c => c.PersonaId)
            .Select(g => g.OrderByDescending(c => c.Created).First());

        var resultado = porPersona
            .Select(c => new ActivationCodeDto(
                c.PersonaId,
                $"{c.Persona?.FirstName} {c.Persona?.LastName}".Trim(),
                c.Persona?.DocumentNumber,
                c.Grupo,
                c.Code,
                c.ExpiresAt,
                c.UsedAt is not null ? "Usado"
                    : c.Invalidated ? "Invalidado"
                    : c.ExpiresAt <= ahora ? "Vencido"
                    : "Pendiente"))
            .OrderBy(c => c.Grupo ?? "\uffff")   // los sin grupo, al final
            .ThenBy(c => c.NombreCompleto)
            .ToList();

        return new ActivationCodesResult { Codigos = resultado };
    }
}

// ============================================================
// Regenerar el de una persona (perdio el papel, entro alguien nuevo)
// ============================================================

// Invalida los codigos vivos de una persona y devuelve el nuevo en claro. Sin rol era toma
// de cuenta ajena mas denegacion de servicio para la victima.
[Authorize(Roles = "ADMIN,SUPER_ADMIN")]
public record RegenerateActivationCodeCommand : IRequest<RegenerateActivationCodeResult>
{
    public Guid PersonaId { get; init; }
}

public class RegenerateActivationCodeResult
{
    public bool EsValido { get; init; }
    public string? Error { get; init; }
    public string? Codigo { get; init; }
    public DateTime? VenceEl { get; init; }

    public static RegenerateActivationCodeResult Invalido(string error) => new() { EsValido = false, Error = error };
}

public class RegenerateActivationCodeCommandHandler
    : IRequestHandler<RegenerateActivationCodeCommand, RegenerateActivationCodeResult>
{
    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public RegenerateActivationCodeCommandHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<RegenerateActivationCodeResult> Handle(
        RegenerateActivationCodeCommand request,
        CancellationToken cancellationToken)
    {
        var tenantId = _currentUser.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return RegenerateActivationCodeResult.Invalido("No se pudo determinar la empresa del usuario.");
        }

        var persona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId && p.TenantId == tenantId, cancellationToken);

        if (persona is null)
        {
            return RegenerateActivationCodeResult.Invalido("La persona no existe en esta empresa.");
        }

        // Los anteriores mueren EN EL MISMO ACTO. Si quedara alguno vivo, el papel viejo que
        // motivo la regeneracion seguiria sirviendo, y toda la operacion no haria nada.
        var anteriores = await _context.ActivationCodes
            .Where(c => c.PersonaId == request.PersonaId && !c.Invalidated && c.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var anterior in anteriores)
        {
            anterior.Invalidated = true;
        }

        var usados = new HashSet<string>(
            await _context.ActivationCodes
                .Select(c => c.Code)
                .ToListAsync(cancellationToken),
            StringComparer.OrdinalIgnoreCase);

        string codigo;
        var intento = 0;
        do
        {
            codigo = GeneradorDeCodigos.Generar();
            if (++intento > 20)
            {
                return RegenerateActivationCodeResult.Invalido("No se pudo generar un codigo unico.");
            }
        }
        while (!usados.Add(codigo));

        var vence = DateTime.UtcNow.AddDays(
            Tenants.Commands.ImportarPersonas.ConfirmImportCommandHandler.DiasDeVigenciaDelCodigo);

        _context.ActivationCodes.Add(new ActivationCode
        {
            ActivationCodeId = Guid.NewGuid(),
            TenantId = tenantId.Value,
            PersonaId = request.PersonaId,
            Code = codigo,
            ExpiresAt = vence,
        });

        await _context.SaveChangesAsync(cancellationToken);

        return new RegenerateActivationCodeResult { EsValido = true, Codigo = codigo, VenceEl = vence };
    }
}
