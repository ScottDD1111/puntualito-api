using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Modes.Dtos;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Features.Modes.Queries.GetModes;

public record GetModesQuery : IRequest<List<ModeDto>>
{
    public bool? IsActive { get; init; } = true;
    public string? SortBy { get; init; } = "Name";
}

public class GetModesQueryHandler : IRequestHandler<GetModesQuery, List<ModeDto>>
{
    private readonly IApplicationDbContext _context;

    public GetModesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<ModeDto>> Handle(GetModesQuery request, CancellationToken cancellationToken)
    {
        // Los modos son un catálogo del sistema, cualquier usuario autenticado puede verlos
        var query = _context.Modes.AsQueryable();

        // Aplicar filtros
        query = ApplyFilters(query, request);

        // Aplicar ordenamiento
        query = ApplySorting(query, request);

        // Proyectar a DTO
        var modes = await query
            .Select(m => new ModeDto
            {
                ModeId = m.ModeId,
                ModeKey = m.ModeKey,
                Name = m.Name,
                Description = m.Description,
                IsSystemMode = m.IsSystemMode,
                IsActive = m.IsActive
            })
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return modes;
    }

    private static IQueryable<Domain.Entities.Mode> ApplyFilters(
        IQueryable<Domain.Entities.Mode> query,
        GetModesQuery request)
    {
        if (request.IsActive.HasValue)
        {
            query = query.Where(m => m.IsActive == request.IsActive);
        }

        return query;
    }

    private static IQueryable<Domain.Entities.Mode> ApplySorting(
        IQueryable<Domain.Entities.Mode> query,
        GetModesQuery request)
    {
        return request.SortBy?.ToLower() switch
        {
            "modekey" => query.OrderBy(m => m.ModeKey),
            "modeid" => query.OrderBy(m => m.ModeId),
            _ => query.OrderBy(m => m.Name)
        };
    }
}
