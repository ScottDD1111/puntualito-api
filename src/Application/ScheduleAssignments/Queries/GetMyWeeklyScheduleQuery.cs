using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ScheduleAssignments.Queries;

/// <summary>
/// Query para obtener el horario semanal del usuario autenticado.
/// Busca automáticamente la Persona vinculada al User actual.
/// </summary>
public class GetMyWeeklyScheduleQuery : IRequest<WeeklyScheduleResult>
{
    public DateOnly? WeekStartDate { get; set; }
}

public class GetMyWeeklyScheduleQueryHandler : IRequestHandler<GetMyWeeklyScheduleQuery, WeeklyScheduleResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IScheduleResolutionService _scheduleService;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;

    public GetMyWeeklyScheduleQueryHandler(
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

    public async Task<WeeklyScheduleResult> Handle(GetMyWeeklyScheduleQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting weekly schedule for current user", typeof(GetMyWeeklyScheduleQueryHandler));

        // Get current user ID
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return new WeeklyScheduleResult { IsSuccess = false, ErrorMessage = "Usuario no autenticado" };
        }

        // Find the Persona linked to this User
        var person = await _context.Personas
            .Where(p => p.PersonaId == currentUserGuid && !p.Archived)
            .Select(p => new { p.PersonaId, p.TenantId, p.FirstName, p.LastName })
            .FirstOrDefaultAsync(cancellationToken);

        if (person == null)
        {
            _logger.LogWarning("No person found linked to user {UserId}", typeof(GetMyWeeklyScheduleQueryHandler), currentUserGuid);
            return new WeeklyScheduleResult
            {
                IsSuccess = false,
                ErrorMessage = "No tienes una persona vinculada. Contacta a tu administrador."
            };
        }

        _logger.LogInformation("Found person {PersonId} for user {UserId}",
            typeof(GetMyWeeklyScheduleQueryHandler), person.PersonaId, currentUserGuid);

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
            var resolvedSchedule = await _scheduleService.ResolveScheduleAsync(person.PersonaId, date, cancellationToken);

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
