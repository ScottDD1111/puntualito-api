using CleanArchitecture.Application.Attendances.Commands.MarkAttendance;
using CleanArchitecture.Application.Attendances.Dtos;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using Microsoft.EntityFrameworkCore;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Infrastructure.Services;

public class AttendanceValidationService : IAttendanceValidationService
{
    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;

    public AttendanceValidationService(IApplicationDbContext context, IAppLogger logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ValidationResultDto> ValidateDuplicateAsync(MarkAttendanceCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Validating duplicate attendance for Persona {PersonId}",
                typeof(AttendanceValidationService), request.PersonId);

            // Definir ventana de tiempo para detectar duplicados (30 minutos)
            const int duplicateWindowMinutes = 30;
            var windowStart = request.Timestamp.AddMinutes(-duplicateWindowMinutes);
            var windowEnd = request.Timestamp.AddMinutes(duplicateWindowMinutes);

            // Buscar marcajes recientes del mismo tipo para la misma persona
            var recentAttendance = await _context.Attendances
                .Where(a => a.PersonaId == request.PersonId &&
                           a.AttendanceType == request.AttendanceType &&
                           a.Timestamp >= windowStart &&
                           a.Timestamp <= windowEnd &&
                           a.Status != AttendanceStatus.Cancelled)
                .OrderByDescending(a => a.Timestamp)
                .FirstOrDefaultAsync(cancellationToken);

            if (recentAttendance != null)
            {
                var timeDifference = Math.Abs((request.Timestamp - recentAttendance.Timestamp).TotalMinutes);

                _logger.LogWarning("Duplicate attendance detected for Persona {PersonId}. Time difference: {TimeDifference} minutes",
                    typeof(AttendanceValidationService), request.PersonId, timeDifference);

                return new ValidationResultDto
                {
                    ValidationType = AttendanceValidationType.DUPLICATE_CHECK,
                    IsValid = false,
                    Message = $"Marcaje duplicado detectado. �ltimo marcaje fue hace {timeDifference:F0} minutos",
                    Score = 0.0m,
                    Details = $"AttendanceId: {recentAttendance.AttendanceId}, Timestamp: {recentAttendance.Timestamp:yyyy-MM-dd HH:mm:ss}"
                };
            }

            _logger.LogInformation("No duplicate attendance found for Persona {PersonId}",
                typeof(AttendanceValidationService), request.PersonId);

            return new ValidationResultDto
            {
                ValidationType = AttendanceValidationType.DUPLICATE_CHECK,
                IsValid = true,
                Message = "No se encontraron marcajes duplicados",
                Score = 1.0m,
                Details = $"Verificado en ventana de {duplicateWindowMinutes} minutos"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating duplicate attendance for Persona {PersonId}",
                typeof(AttendanceValidationService), request.PersonId);

            return new ValidationResultDto
            {
                ValidationType = AttendanceValidationType.DUPLICATE_CHECK,
                IsValid = false,
                Message = "Error interno al validar duplicados",
                Score = 0.0m,
                Details = ex.Message
            };
        }
    }

    public async Task<ValidationResultDto> ValidateScheduleAsync(MarkAttendanceCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Validating schedule for Persona {PersonId}",
                typeof(AttendanceValidationService), request.PersonId);

            // Obtener horarios activos para la persona en el d�a actual
            var currentDate = DateOnly.FromDateTime(request.Timestamp.Date);
            // Tenia el mismo cast crudo: el domingo quedaba en 0 y la columna guarda 7.
            // Hoy ValidateScheduleAsync no tiene llamadores, pero esta publicada en
            // IAttendanceValidationService: el dia que alguien la enchufe al pipeline de
            // marca, el bug del domingo aparece tambien en el camino online.
            var diaDeTrabajo = DiaDeTrabajo.De(request.Timestamp);

            var schedules = await _context.WorkSchedules
                .Where(ws => ws.PersonaId == request.PersonId &&
                            ws.IsActive &&
                            ws.DayOfWeek == diaDeTrabajo &&
                            ws.EffectiveFrom <= currentDate &&
                            (ws.EffectiveTo == null || ws.EffectiveTo >= currentDate))
                .ToListAsync(cancellationToken);

            // Si no hay horarios configurados, considerar v�lido por defecto
            if (!schedules.Any())
            {
                _logger.LogInformation("No work schedules configured for Persona {PersonId} on day {DayOfWeek}",
                    typeof(AttendanceValidationService), request.PersonId, diaDeTrabajo);

                return new ValidationResultDto
                {
                    ValidationType = AttendanceValidationType.SCHEDULE,
                    IsValid = true,
                    Message = "Sin restricciones de horario configuradas",
                    Score = 1.0m,
                    Details = "Horario flexible"
                };
            }

            var currentTime = request.Timestamp.TimeOfDay;
            var validSchedule = schedules.FirstOrDefault(s =>
                currentTime >= s.StartTime.ToTimeSpan() && currentTime <= s.EndTime.ToTimeSpan());

          

            if (validSchedule != null)
            {
                _logger.LogInformation("Attendance within valid schedule for Persona {PersonId}",
                    typeof(AttendanceValidationService), request.PersonId);

                return new ValidationResultDto
                {
                    ValidationType = AttendanceValidationType.SCHEDULE,
                    IsValid = true,
                    Message = "Marcaje dentro del horario permitido",
                    Score = 1.0m,
                    Details = $"Horario: {validSchedule.StartTime:hh\\:mm} - {validSchedule.EndTime:hh\\:mm}"
                };
            }

            // Calcular tolerancia (15 minutos antes y despu�s)
            const int toleranceMinutes = 15;
            var toleranceSpan = TimeSpan.FromMinutes(toleranceMinutes);

            var nearbySchedule = schedules.FirstOrDefault(s =>
               (currentTime >= s.StartTime.Add(-toleranceSpan).ToTimeSpan() && currentTime <= s.StartTime.Add(toleranceSpan).ToTimeSpan()) ||
               (currentTime >= s.EndTime.Add(-toleranceSpan).ToTimeSpan() && currentTime <= s.EndTime.Add(toleranceSpan).ToTimeSpan()));

            if (nearbySchedule != null)
            {
                _logger.LogWarning("Attendance outside schedule but within tolerance for Persona {PersonId}",
                    typeof(AttendanceValidationService), request.PersonId);

                return new ValidationResultDto
                {
                    ValidationType = AttendanceValidationType.SCHEDULE,
                    IsValid = true,
                    Message = "Marcaje fuera de horario pero dentro de tolerancia",
                    Score = 0.7m,
                    Details = $"Tolerancia de {toleranceMinutes} minutos aplicada"
                };
            }

            // Marcaje completamente fuera de horario
            var schedulesText = string.Join(", ", schedules.Select(s => $"{s.StartTime:hh\\:mm}-{s.EndTime:hh\\:mm}"));

            _logger.LogWarning("Attendance outside all valid schedules for Persona {PersonId}",
                typeof(AttendanceValidationService), request.PersonId);

            return new ValidationResultDto
            {
                ValidationType = AttendanceValidationType.SCHEDULE,
                IsValid = false,
                Message = "Marcaje fuera del horario permitido",
                Score = 0.0m,
                Details = $"Horarios permitidos: {schedulesText}. Marcaje a las: {currentTime:hh\\:mm}"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating schedule for Persona {PersonId}",
                typeof(AttendanceValidationService), request.PersonId);

            return new ValidationResultDto
            {
                ValidationType = AttendanceValidationType.SCHEDULE,
                IsValid = false,
                Message = "Error interno al validar horario",
                Score = 0.0m,
                Details = ex.Message
            };
        }
    }

    public async Task<GeoValidationResult> ValidateGeolocationAsync(
        Guid tenantId, Guid groupId,
        decimal geoLat, decimal geoLng, decimal geoAccuracy,
        CancellationToken cancellationToken)
    {
        try
        {
            // 1. Cargar configuración de geolocalización del tenant
            var settings = await _context.TenantGeolocationSettings
                .FirstOrDefaultAsync(s => s.TenantId == tenantId && !s.Archived, cancellationToken);

            if (settings == null || settings.ValidationMode == GeoValidationMode.Disabled)
            {
                return GeoValidationResult.Disabled();
            }

            // 2. Lectura inservible: solo cuando la incertidumbre es TAN grande que el dato no
            //    dice nada. No es el caso normal de un GPS flojo — eso se resuelve abajo, como
            //    tolerancia sobre la distancia.
            //
            //    ANTES este chequeo decidia solo, con un umbral de 50 m, y ANTES de mirar donde
            //    estaba la persona. O sea: el empleado parado en la puerta de la empresa quedaba
            //    señalado por "precision insuficiente" sin que nadie hubiera comparado su
            //    posicion con el area. Un Android en galpon o planta baja reporta 30-80 m de
            //    rutina, asi que eso no era un caso borde: era el dia a dia.
            //
            //    El umbral sube y pasa a ser una guarda contra lecturas sin informacion (y
            //    contra degradar el GPS a proposito para fichar desde cualquier lado), no un
            //    filtro de calidad.
            if (geoAccuracy > settings.GeoAccuracyThreshold)
            {
                _logger.LogWarning("Lectura de GPS inservible: {Accuracy}m supera el limite de {Threshold}m (tenant {TenantId})",
                    typeof(AttendanceValidationService), geoAccuracy, settings.GeoAccuracyThreshold, tenantId);

                return new GeoValidationResult
                {
                    IsGeoValid = false,
                    GeoDistanceMeters = 0,
                    GeoRadiusUsed = settings.DefaultRadiusMeters,
                    LocationId = null,
                    RequiresApproval = settings.ValidationMode == GeoValidationMode.Strict,
                    // El motivo dice lo que realmente pasa: no sabemos donde estaba. NO afirma
                    // que haya estado fuera del area, que es lo que sugeria el texto anterior.
                    ApprovalReason = settings.ValidationMode == GeoValidationMode.Strict
                        ? $"No se pudo determinar la ubicación: el GPS informó un margen de {geoAccuracy:F0}m"
                        : null
                };
            }

            // 3. Donde validar: la del grupo si tiene sede propia, si no la de la empresa.
            //
            // El orden importa y es el del modelo: GroupLocations es la EXCEPCION (el grupo que
            // esta fisicamente en otro lado) y la ubicacion del tenant es la regla. Asi un grupo
            // creado despues de la puesta en marcha hereda solo, en vez de nacer sin area y
            // dejar a su gente sin poder fichar.
            var locations = await _context.GroupLocations
                .Where(gl => gl.GroupId == groupId && gl.IsActive && !gl.Archived)
                .ToListAsync(cancellationToken);

            if (!locations.Any())
            {
                var empresa = await _context.Tenants
                    .Where(t => t.TenantId == tenantId)
                    .Select(t => new { t.Latitude, t.Longitude, t.RadiusMeters })
                    .FirstOrDefaultAsync(cancellationToken);

                if (empresa?.Latitude is null || empresa.Longitude is null)
                {
                    // Ni el grupo ni la empresa tienen area definida: no hay contra que validar.
                    return GeoValidationResult.NoLocationsConfigured();
                }

                locations = new List<GroupLocation>
                {
                    new()
                    {
                        LocationId = Guid.Empty,   // sintetica: no existe como fila
                        TenantId = tenantId,
                        GroupId = groupId,
                        Name = "Ubicacion de la empresa",
                        Latitude = empresa.Latitude.Value,
                        Longitude = empresa.Longitude.Value,
                        RadiusMeters = empresa.RadiusMeters ?? settings.DefaultRadiusMeters,
                        IsActive = true,
                        IsDefault = true,
                    }
                };
            }

            // 4. Calcular distancia a cada ubicación
            var evaluated = locations.Select(loc =>
            {
                var radiusToUse = settings.AllowCustomRadiusByGroup
                    ? loc.RadiusMeters
                    : settings.DefaultRadiusMeters;

                var distance = GeoHelper.CalculateDistanceMeters(
                    geoLat, geoLng, loc.Latitude, loc.Longitude);

                // La precision es el radio de incertidumbre de la lectura: la persona esta en
                // algun punto dentro de ese circulo. Se le da el beneficio de la duda, o sea
                // que se la considera adentro salvo que este fuera del area INCLUSO en el
                // mejor caso posible.
                //
                // Parado en la puerta con 80 m de margen: 5 - 80 < 0 -> adentro.
                // Fichando desde la casa a 2 km con 80 m de margen: 1920 > 500 -> afuera.
                //
                // Solo se señala a quien esta afuera aunque le demos toda la duda a favor.
                var distanciaEnElMejorCaso = Math.Max(0, distance - (double)geoAccuracy);

                return new
                {
                    Location = loc,
                    Distance = distance,
                    Radius = radiusToUse,
                    IsWithin = distanciaEnElMejorCaso <= radiusToUse
                };
            }).ToList();

            // 5. Buscar mejor match: más cercana dentro del radio, o la más cercana en general
            var withinRadius = evaluated
                .Where(e => e.IsWithin)
                .OrderBy(e => e.Distance)
                .FirstOrDefault();

            var closest = withinRadius ?? evaluated.OrderBy(e => e.Distance).First();
            var isValid = withinRadius != null;

            _logger.LogInformation(
                "Geo validation for group {GroupId}: Valid={IsValid}, Distance={Distance:F0}m, Radius={Radius}m, Location='{LocationName}'",
                typeof(AttendanceValidationService), groupId, isValid, closest.Distance, closest.Radius, closest.Location.Name);

            return new GeoValidationResult
            {
                IsGeoValid = isValid,
                // Acotado: decimal(8,2) no trunca, tira error 8115 y se cae la marca.
                // Ver GeoAcotado.
                GeoDistanceMeters = GeoAcotado.Distancia((decimal)closest.Distance),
                GeoRadiusUsed = closest.Radius,
                LocationId = closest.Location.LocationId,
                RequiresApproval = !isValid && settings.ValidationMode == GeoValidationMode.Strict,
                ApprovalReason = !isValid && settings.ValidationMode == GeoValidationMode.Strict
                    ? $"Fuera del radio permitido: {closest.Distance:F0}m de '{closest.Location.Name}' (radio: {closest.Radius}m)"
                    : null
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating geolocation for group {GroupId}",
                typeof(AttendanceValidationService), groupId);

            // En caso de error, nunca bloquear
            return GeoValidationResult.Disabled();
        }
    }
}
