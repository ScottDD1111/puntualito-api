using CleanArchitecture.Application.Attendances.Commands.MarkAttendance;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Services;

public class AttendanceStateService : IAttendanceStateService
{
    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;

    public AttendanceStateService(IApplicationDbContext context, IAppLogger logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ValidationResultDto> ValidateStateTransitionAsync(MarkAttendanceCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Validating state transition for Persona {PersonId}, Type: {AttendanceType}",
                typeof(AttendanceStateService), request.PersonId, request.AttendanceType);

            var workDate = DateOnly.FromDateTime(request.Timestamp.Date);

            // Obtener estado actual de la persona para hoy
            var currentState = await _context.AttendanceStates
                .FirstOrDefaultAsync(s => s.PersonaId == request.PersonId && s.WorkDate == workDate, cancellationToken);

            // Si no existe estado, crear uno inicial
            if (currentState == null)
            {
                // Primera vez marcando hoy - solo CHECK_IN es v�lido
                if (request.AttendanceType == AttendanceType.CheckIn)
                {
                    _logger.LogInformation("First attendance of the day for Persona {PersonId} - CHECK_IN allowed",
                        typeof(AttendanceStateService), request.PersonId);

                    return new ValidationResultDto
                    {
                        ValidationType = AttendanceValidationType.STATE_TRANSITION,
                        IsValid = true,
                        Message = "Primera marcaci�n del d�a - entrada permitida",
                        Score = 1.0m,
                        Details = "Estado inicial: ABSENT ? IN"
                    };
                }
                else
                {
                    _logger.LogWarning("Invalid first attendance for Persona {PersonId} - CHECK_OUT not allowed",
                        typeof(AttendanceStateService), request.PersonId);

                    return new ValidationResultDto
                    {
                        ValidationType = AttendanceValidationType.STATE_TRANSITION,
                        IsValid = false,
                        Message = "No puede marcar salida sin haber marcado entrada",
                        Score = 0.0m,
                        Details = "Estado actual: ABSENT, transici�n a OUT no permitida"
                    };
                }
            }

            // Validar transiciones basadas en el estado actual
            var isValidTransition = ValidateTransition(currentState.CurrentState, request.AttendanceType);

            if (isValidTransition.IsValid)
            {
                _logger.LogInformation("Valid state transition for Persona {PersonId}: {CurrentState} ? {NewType}",
                    typeof(AttendanceStateService), request.PersonId, currentState.CurrentState, request.AttendanceType);

                return new ValidationResultDto
                {
                    ValidationType = AttendanceValidationType.STATE_TRANSITION,
                    IsValid = true,
                    Message = isValidTransition.Message,
                    Score = 1.0m,
                    Details = $"Estado actual: {currentState.CurrentState}, transici�n v�lida"
                };
            }
            else
            {
                _logger.LogWarning("Invalid state transition for Persona {PersonId}: {CurrentState} ? {NewType}",
                    typeof(AttendanceStateService), request.PersonId, currentState.CurrentState, request.AttendanceType);

                return new ValidationResultDto
                {
                    ValidationType = AttendanceValidationType.STATE_TRANSITION,
                    IsValid = false,
                    Message = isValidTransition.Message,
                    Score = 0.0m,
                    Details = $"Estado actual: {currentState.CurrentState}, transici�n no permitida"
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating state transition for Persona {PersonId}",
                typeof(AttendanceStateService), request.PersonId);

            return new ValidationResultDto
            {
                ValidationType = AttendanceValidationType.STATE_TRANSITION,
                IsValid = false,
                Message = "Error interno al validar transici�n de estado",
                Score = 0.0m,
                Details = ex.Message
            };
        }
    }

    public async Task<AttendanceStateDto> UpdatePersonStateAsync(MarkAttendanceCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating state for Persona {PersonId}, Type: {AttendanceType}",
                typeof(AttendanceStateService), request.PersonId, request.AttendanceType);

            var workDate = DateOnly.FromDateTime(request.Timestamp.Date);

            // Buscar o crear estado para hoy
            var attendanceState = await _context.AttendanceStates
                .FirstOrDefaultAsync(s => s.PersonaId == request.PersonId && s.WorkDate == workDate, cancellationToken);

            if (attendanceState == null)
            {
                // Crear nuevo estado para el d�a
                var person = await _context.Personas.FindAsync(request.PersonId);
                if (person == null)
                {
                    throw new InvalidOperationException($"Person with ID {request.PersonId} not found");
                }

                attendanceState = new AttendanceState
                {
                    PersonaId = request.PersonId,
                    TenantId = person.TenantId ?? throw new InvalidOperationException($"Person {request.PersonId} has no TenantId"),
                    CurrentState = AttendanceCurrentState.OUT,
                    WorkDate = workDate,
                    LastUpdate = request.Timestamp,
                    SessionCount = 0,
                    TotalWorkedMinutes = 0,
                    LastCheckInTime = null,
                    LastCheckOutTime = null
                };

                _context.AttendanceStates.Add(attendanceState);
            }

            // Actualizar estado basado en el tipo de marcaje
            if (request.AttendanceType == AttendanceType.CheckIn)
            {
                attendanceState.CurrentState = AttendanceCurrentState.IN;
                attendanceState.LastCheckInTime = request.Timestamp;
                attendanceState.SessionCount++;

                _logger.LogInformation("Person {PersonId} checked IN. Session count: {SessionCount}",
                    typeof(AttendanceStateService), request.PersonId, attendanceState.SessionCount);
            }
            else if (request.AttendanceType == AttendanceType.CheckOut)
            {
                attendanceState.CurrentState = AttendanceCurrentState.OUT;
                attendanceState.LastCheckOutTime = request.Timestamp;

                // Calcular minutos trabajados en esta sesi�n
                if (attendanceState.LastCheckInTime.HasValue)
                {
                    var sessionMinutes = (int)(request.Timestamp - attendanceState.LastCheckInTime.Value).TotalMinutes;
                    attendanceState.TotalWorkedMinutes += sessionMinutes;

                    _logger.LogInformation("Person {PersonId} checked OUT. Session minutes: {SessionMinutes}, Total: {TotalMinutes}",
                        typeof(AttendanceStateService), request.PersonId, sessionMinutes, attendanceState.TotalWorkedMinutes);
                }
            }

            attendanceState.LastUpdate = request.Timestamp;

            // Guardar cambios
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("State updated successfully for Persona {PersonId}. New state: {CurrentState}",
                typeof(AttendanceStateService), request.PersonId, attendanceState.CurrentState);

            return new AttendanceStateDto
            {
                PersonId = attendanceState.PersonaId,
                CurrentState = attendanceState.CurrentState,
                LastUpdate = attendanceState.LastUpdate,
                SessionCount = attendanceState.SessionCount,
                TotalWorkedMinutes = attendanceState.TotalWorkedMinutes,
                LastCheckInTime = attendanceState.LastCheckInTime,
                LastCheckOutTime = attendanceState.LastCheckOutTime,
                WorkDate = attendanceState.WorkDate
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating state for Persona {PersonId}",
                typeof(AttendanceStateService), request.PersonId);
            throw;
        }
    }

    private static (bool IsValid, string Message) ValidateTransition(AttendanceCurrentState currentState, AttendanceType requestedType)
    {
        return (currentState, requestedType) switch
        {
            // Desde OUT (ausente) solo puede hacer CHECK_IN
            (AttendanceCurrentState.OUT, AttendanceType.CheckIn) => (true, "Entrada permitida"),
            (AttendanceCurrentState.OUT, AttendanceType.CheckOut) => (false, "No puede marcar salida estando ausente"),

            // Desde IN (presente) solo puede hacer CHECK_OUT
            (AttendanceCurrentState.IN, AttendanceType.CheckOut) => (true, "Salida permitida"),
            (AttendanceCurrentState.IN, AttendanceType.CheckIn) => (false, "No puede marcar entrada estando presente"),

            // Casos por defecto
            _ => (false, $"Transici�n no definida: {currentState} ? {requestedType}")
        };
    }
}
