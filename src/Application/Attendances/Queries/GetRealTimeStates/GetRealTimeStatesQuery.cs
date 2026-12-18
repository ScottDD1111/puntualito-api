using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;

public record GetRealTimeStatesQuery : IRequest<List<PersonCurrentStateDto>>
{
    public Guid? GroupId { get; init; }
    public DateTime? WorkDate { get; init; }
    public AttendanceCurrentState? FilterByState { get; init; }
    public bool OnlyActivePersons { get; init; } = true;
}

// src/Application/Features/Attendances/Queries/GetRealTimeStates/GetRealTimeStatesQueryHandler.cs
public class GetRealTimeStatesQueryHandler : IRequestHandler<GetRealTimeStatesQuery, List<PersonCurrentStateDto>>
{
    private readonly IApplicationDbContext _context;

    public GetRealTimeStatesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<PersonCurrentStateDto>> Handle(GetRealTimeStatesQuery request, CancellationToken cancellationToken)
    {
        var workDate = DateOnly.FromDateTime(request.WorkDate ?? DateTime.Today);

        var query = _context.AttendanceStates
            .Include(s => s.Persona)
                .ThenInclude(p => p.Group)
            .Where(s => s.WorkDate == workDate)
            .AsQueryable();

        // Filtro por grupo
        if (request.GroupId.HasValue)
        {
            query = query.Where(s => s.Persona.GroupId == request.GroupId);
        }

        // Filtro por estado actual
        if (request.FilterByState.HasValue)
        {
            query = query.Where(s => s.CurrentState == request.FilterByState.Value);
        }

        // Solo personas activas
        if (request.OnlyActivePersons)
        {
            query = query.Where(s => s.Persona.IsActive);
        }

        var states = await query
            .OrderBy(s => s.Persona.Group!.Name)
            .ThenBy(s => s.Persona.LastName)
            .Select(s => new PersonCurrentStateDto
            {
                PersonId = s.PersonaId,
                PersonName = $"{s.Persona.FirstName} {s.Persona.LastName}",
                PersonDocumentNumber = s.Persona.DocumentNumber ?? string.Empty,
                GroupId = s.Persona.GroupId ?? Guid.Empty,
                GroupName = s.Persona.Group != null ? s.Persona.Group.Name : string.Empty,
                CurrentState = s.CurrentState.ToString(),
                LastUpdate = s.LastUpdate,
                SessionCount = s.SessionCount,
                TotalWorkedMinutes = s.TotalWorkedMinutes,
                LastCheckInTime = s.LastCheckInTime,
                LastCheckOutTime = s.LastCheckOutTime,
                WorkDate = s.WorkDate
            })
            .ToListAsync(cancellationToken);

        return states;
    }
}
