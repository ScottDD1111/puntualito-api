using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Mappings;
using CleanArchitecture.Application.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Features.GroupTypes.Queries.GetGroupTypeDefinitions;

public record GetGroupTypeDefinitionsQuery : IRequest<PaginatedList<GroupTypeDefinitionDto>>
{
    public int PageNumber { get; init; } = 1;
    public int PageSize { get; init; } = 10;
    public bool OnlyActive { get; init; } = true;
    public bool IncludeSystemDefaults { get; init; } = true;
    public string? SearchTerm { get; init; }
    public string? SortBy { get; init; } = "DisplayName";
    public string? SortDirection { get; init; } = "ASC";
}

public class GetGroupTypeDefinitionsQueryHandler : IRequestHandler<GetGroupTypeDefinitionsQuery, PaginatedList<GroupTypeDefinitionDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;

    public GetGroupTypeDefinitionsQueryHandler(IApplicationDbContext context, IUser currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;
    }

    public async Task<PaginatedList<GroupTypeDefinitionDto>> Handle(GetGroupTypeDefinitionsQuery request, CancellationToken cancellationToken)
    {
        IQueryable<GroupTypeDefinition> query;

        var currentUserId = _currentUserService.PersonaId;

        if (!string.IsNullOrEmpty(currentUserId))
        {
            var currentUser = await _context.Personas
                .FirstOrDefaultAsync(u => u.PersonaId.ToString() == currentUserId, cancellationToken);

            if (currentUser == null)
                throw new UnauthorizedAccessException("Usuario actual no encontrado");

            // 🔑 Usuario autenticado → ve sus tipos + defaults
            query = _context.GroupTypeDefinitions
                .Where(gt => gt.TenantId == currentUser.TenantId || gt.IsSystemDefault);
        }
        else
        {
            // 🔓 Usuario no autenticado → solo defaults
            query = _context.GroupTypeDefinitions
                .Where(gt => gt.IsSystemDefault);
        }

        if (request.OnlyActive)
            query = query.Where(gt => gt.IsActive);

        if (!request.IncludeSystemDefaults)
            query = query.Where(gt => !gt.IsSystemDefault);

        if (!string.IsNullOrEmpty(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLower();
            query = query.Where(gt => gt.DisplayName.ToLower().Contains(searchTerm) ||
                                     gt.TypeKey.ToLower().Contains(searchTerm));
        }

        query = request.SortBy?.ToLower() switch
        {
            "typekey" => request.SortDirection == "DESC"
                ? query.OrderByDescending(gt => gt.TypeKey)
                : query.OrderBy(gt => gt.TypeKey),
            "created" => request.SortDirection == "DESC"
                ? query.OrderByDescending(gt => gt.Created)
                : query.OrderBy(gt => gt.Created),
            "active" => request.SortDirection == "DESC"
                ? query.OrderByDescending(gt => gt.IsActive)
                : query.OrderBy(gt => gt.IsActive),
            _ => request.SortDirection == "DESC"
                ? query.OrderByDescending(gt => gt.DisplayName)
                : query.OrderBy(gt => gt.DisplayName)
        };

        return await query
            .Select(gt => new GroupTypeDefinitionDto
            {
                GroupTypeDefinitionId = gt.GroupTypeDefinitionId,
                TenantId = gt.TenantId ?? Guid.Empty,
                TypeKey = gt.TypeKey,
                DisplayName = gt.DisplayName,
                Description = gt.Description,
                Color = gt.Color,
                Icon = gt.Icon,
                IsSystemDefault = gt.IsSystemDefault,
                IsActive = gt.IsActive,
                CreatedAt = gt.Created.DateTime,
                GroupCount = 0
            })
            .PaginatedListAsync(request.PageNumber, request.PageSize);
    }
}
