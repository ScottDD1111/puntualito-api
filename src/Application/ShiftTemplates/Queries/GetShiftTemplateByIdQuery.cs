using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ShiftTemplates.Queries;

public class GetShiftTemplateByIdQuery : IRequest<ShiftTemplateDto?>
{
    public Guid ShiftTemplateId { get; set; }
}

public class GetShiftTemplateByIdQueryHandler : IRequestHandler<GetShiftTemplateByIdQuery, ShiftTemplateDto?>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetShiftTemplateByIdQueryHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<ShiftTemplateDto?> Handle(GetShiftTemplateByIdQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting shift template by ID {ShiftTemplateId}", typeof(GetShiftTemplateByIdQueryHandler), request.ShiftTemplateId);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return null;
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            return null;
        }

        // Build query
        var query = _context.ShiftTemplates
            .Where(s => s.ShiftTemplateId == request.ShiftTemplateId && !s.Archived)
            .AsQueryable();

        // Filter by tenant (unless SUPER_ADMIN)
        if (currentPersona.TenantId != null)
        {
            query = query.Where(s => s.TenantId == currentPersona.TenantId);
        }

        var template = await query
            .Select(s => new ShiftTemplateDto
            {
                ShiftTemplateId = s.ShiftTemplateId,
                TenantId = s.TenantId,
                Name = s.Name,
                Code = s.Code,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                ExitToleranceMinutes = s.ExitToleranceMinutes,
                EntryToleranceMinutes = s.EntryToleranceMinutes,
                BreakMinutes = s.BreakMinutes,
                IsFlexible = s.IsFlexible,
                MinHoursRequired = s.MinHoursRequired,
                RateMultiplier = s.RateMultiplier,
                IsActive = s.IsActive,
                Color = s.Color,
                Description = s.Description,
                Created = s.Created,
                LastModified = s.LastModified
            })
            .FirstOrDefaultAsync(cancellationToken);

        return template;
    }
}
