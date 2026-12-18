using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ScheduleAssignments.Queries;

public class GetPersonWeeklyScheduleQuery : IRequest<WeeklyScheduleResult>
{
    public Guid PersonaId { get; set; }
    public DateOnly? WeekStartDate { get; set; }
}

public class WeeklyScheduleResult
{
    public bool IsSuccess { get; set; }
    public string? ErrorMessage { get; set; }
    public Guid PersonaId { get; set; }
    public string PersonName { get; set; } = string.Empty;
    public DateOnly WeekStart { get; set; }
    public DateOnly WeekEnd { get; set; }
    public List<DailyScheduleDto> Days { get; set; } = new();
}

public class DailyScheduleDto
{
    public WorkDayOfWeek DayOfWeek { get; set; }
    public string DayOfWeekName { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public bool HasSchedule { get; set; }
    public string? ShiftName { get; set; }
    public string? ShiftCode { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? ResolutionSource { get; set; }
}

public class GetPersonWeeklyScheduleQueryHandler : IRequestHandler<GetPersonWeeklyScheduleQuery, WeeklyScheduleResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IScheduleResolutionService _scheduleService;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetPersonWeeklyScheduleQueryHandler(
        IApplicationDbContext context,
        IScheduleResolutionService scheduleService,
        IUser currentUserService,
        IAppLogger logger)
    {
        _context = context;
        _scheduleService = scheduleService;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    public async Task<WeeklyScheduleResult> Handle(GetPersonWeeklyScheduleQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting weekly schedule for Persona {PersonId}", typeof(GetPersonWeeklyScheduleQueryHandler), request.PersonaId);

        // Get current user's tenant
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return new WeeklyScheduleResult { IsSuccess = false, ErrorMessage = "Usuario no autenticado" };
        }

        var currentPersona = await _context.Personas
            .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

        if (currentPersona == null)
        {
            return new WeeklyScheduleResult { IsSuccess = false, ErrorMessage = "Usuario actual no encontrado" };
        }

        // Get the person
        var person = await _context.Personas
            .Where(p => p.PersonaId == request.PersonaId && !p.Archived)
            .Select(p => new { p.PersonaId, p.TenantId, p.FirstName, p.LastName })
            .FirstOrDefaultAsync(cancellationToken);

        if (person == null)
        {
            return new WeeklyScheduleResult { IsSuccess = false, ErrorMessage = "Persona no encontrada" };
        }

        // Validate tenant access
        if (currentPersona.TenantId != null && currentPersona.TenantId != person.TenantId)
        {
            return new WeeklyScheduleResult { IsSuccess = false, ErrorMessage = "No tiene permisos para ver el horario de esta persona" };
        }

        // Calculate week start (Monday)
        var today = request.WeekStartDate ?? DateOnly.FromDateTime(DateTime.Today);
        var dayOfWeek = (int)today.DayOfWeek;
        var weekStart = today.AddDays(-(dayOfWeek == 0 ? 6 : dayOfWeek - 1)); // Monday
        var weekEnd = weekStart.AddDays(6); // Sunday

        var result = new WeeklyScheduleResult
        {
            IsSuccess = true,
            PersonaId = person.PersonaId,
            PersonName = $"{person.FirstName} {person.LastName}",
            WeekStart = weekStart,
            WeekEnd = weekEnd,
            Days = new List<DailyScheduleDto>()
        };

        // Get schedule for each day
        for (int i = 0; i < 7; i++)
        {
            var date = weekStart.AddDays(i);
            var resolvedSchedule = await _scheduleService.ResolveScheduleAsync(request.PersonaId, date, cancellationToken);

            var daySchedule = new DailyScheduleDto
            {
                DayOfWeek = (WorkDayOfWeek)(i + 1), // 1 = Monday, 7 = Sunday
                DayOfWeekName = GetDayOfWeekName((WorkDayOfWeek)(i + 1)),
                Date = date,
                HasSchedule = resolvedSchedule != null
            };

            if (resolvedSchedule != null)
            {
                daySchedule.ShiftName = resolvedSchedule.ShiftName;
                daySchedule.ShiftCode = resolvedSchedule.ShiftCode;
                daySchedule.StartTime = resolvedSchedule.ExpectedStartTime;
                daySchedule.EndTime = resolvedSchedule.ExpectedEndTime;
                daySchedule.ResolutionSource = resolvedSchedule.ResolutionSource;
            }

            result.Days.Add(daySchedule);
        }

        return result;
    }

    private static string GetDayOfWeekName(WorkDayOfWeek day) => day switch
    {
        WorkDayOfWeek.Monday => "Lunes",
        WorkDayOfWeek.Tuesday => "Martes",
        WorkDayOfWeek.Wednesday => "Miércoles",
        WorkDayOfWeek.Thursday => "Jueves",
        WorkDayOfWeek.Friday => "Viernes",
        WorkDayOfWeek.Saturday => "Sábado",
        WorkDayOfWeek.Sunday => "Domingo",
        _ => day.ToString()
    };
}
