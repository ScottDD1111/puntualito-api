# Sistema de Turnos y Horarios (Shift Schedule System)

## Descripción General

El Sistema de Turnos y Horarios permite definir plantillas de turnos reutilizables, asignarlas a grupos o personas individuales, y calcular automáticamente métricas de asistencia como tardanzas, ausencias y horas extras.

## Entidades

### ShiftTemplate (Plantilla de Turno)

Define un turno de trabajo reutilizable con sus horarios y configuración de tolerancias.

| Campo | Tipo | Descripción |
|-------|------|-------------|
| ShiftTemplateId | Guid | Identificador único |
| TenantId | Guid | Tenant al que pertenece |
| Name | string | Nombre del turno (ej: "Turno Mañana") |
| Code | string | Código único por tenant (ej: "MORNING") |
| StartTime | TimeOnly | Hora de inicio del turno |
| EndTime | TimeOnly | Hora de fin del turno |
| GraceMinutesLate | int | Minutos de tolerancia para tardanza (default: 10) |
| GraceMinutesEarly | int | Minutos permitidos de llegada anticipada (default: 30) |
| IsFlexible | bool | Si es un turno flexible |
| MinHoursRequired | decimal? | Horas mínimas requeridas (para turnos flexibles) |
| Color | string? | Color para UI |
| Description | string? | Descripción opcional |
| IsActive | bool | Estado activo/inactivo |

### ScheduleAssignment (Asignación de Horario)

Asigna una plantilla de turno a un grupo o persona para un día específico de la semana.

| Campo | Tipo | Descripción |
|-------|------|-------------|
| ScheduleAssignmentId | Guid | Identificador único |
| TenantId | Guid | Tenant al que pertenece |
| ShiftTemplateId | Guid | Plantilla de turno asignada |
| GroupId | Guid? | Grupo al que se asigna (exclusivo con PersonId) |
| PersonId | Guid? | Persona a la que se asigna (exclusivo con GroupId) |
| DayOfWeek | WorkDayOfWeek | Día de la semana (1=Lunes, 7=Domingo) |
| EffectiveFrom | DateOnly | Fecha desde la que aplica |
| EffectiveTo | DateOnly? | Fecha hasta la que aplica (null = indefinido) |
| Priority | int | Prioridad (menor = mayor prioridad, default: 100) |
| IsActive | bool | Estado activo/inactivo |

**Nota:** Existe un check constraint que garantiza que solo se puede especificar GroupId O PersonId, pero no ambos ni ninguno.

### DailyAttendanceSummary (Resumen Diario de Asistencia)

Almacena el resumen calculado de asistencia de una persona para un día específico.

| Campo | Tipo | Descripción |
|-------|------|-------------|
| DailyAttendanceSummaryId | Guid | Identificador único |
| TenantId | Guid | Tenant al que pertenece |
| PersonId | Guid | Persona |
| WorkDate | DateOnly | Fecha del resumen |
| IsScheduledToWork | bool | Si tenía horario asignado |
| ResolvedShiftTemplateId | Guid? | Turno resuelto |
| ExpectedStartTime | TimeOnly? | Hora esperada de entrada |
| ExpectedEndTime | TimeOnly? | Hora esperada de salida |
| ActualStartTime | TimeOnly? | Hora real de entrada (primer check-in) |
| ActualEndTime | TimeOnly? | Hora real de salida (último check-out) |
| MinutesWorked | int | Minutos trabajados |
| MinutesLate | int | Minutos de tardanza |
| MinutesEarly | int | Minutos de salida anticipada (negativo = se fue temprano) |
| MinutesOvertime | int | Minutos de horas extra |
| WasAbsent | bool | Si estuvo ausente |
| WasOnTime | bool | Si llegó a tiempo |
| WasLate | bool | Si llegó tarde |
| WasExcused | bool | Si tiene justificación |
| ResolutionSource | string? | "PERSON", "GROUP", o "NONE" |

## API Endpoints

### Shift Templates

```
GET    /api/shift-templates                    Lista plantillas (paginado)
GET    /api/shift-templates/{id}               Obtiene una plantilla por ID
POST   /api/shift-templates                    Crea una plantilla
PUT    /api/shift-templates/{id}               Actualiza una plantilla
DELETE /api/shift-templates/{id}               Elimina una plantilla (soft delete)
```

### Schedule Assignments

```
GET    /api/schedule-assignments                              Lista asignaciones (paginado)
GET    /api/schedule-assignments/person/{personId}/weekly     Horario semanal de una persona
POST   /api/schedule-assignments                              Crea una asignación
DELETE /api/schedule-assignments/{id}                         Elimina una asignación
```

### Attendance Summaries

```
GET    /api/attendance-summaries                      Lista resúmenes (paginado)
POST   /api/attendance-summaries/generate             Genera resúmenes para una fecha
POST   /api/attendance-summaries/{personId}/recalculate  Recalcula resumen de una persona
```

## Ejemplos de Uso

### 1. Crear una Plantilla de Turno

```json
POST /api/shift-templates
{
  "name": "Turno Mañana",
  "code": "MORNING",
  "startTime": "08:00:00",
  "endTime": "17:00:00",
  "graceMinutesLate": 15,
  "graceMinutesEarly": 30,
  "isFlexible": false,
  "color": "#4CAF50",
  "description": "Turno de mañana estándar"
}
```

### 2. Asignar Turno a un Grupo

```json
POST /api/schedule-assignments
{
  "shiftTemplateId": "guid-del-turno",
  "groupId": "guid-del-grupo",
  "dayOfWeek": 1,
  "effectiveFrom": "2024-01-01",
  "priority": 100
}
```

### 3. Obtener Horario Semanal de una Persona

```
GET /api/schedule-assignments/person/{personId}/weekly?weekStartDate=2024-01-15
```

Respuesta:
```json
{
  "isSuccess": true,
  "personId": "...",
  "personName": "Juan Pérez",
  "weekStart": "2024-01-15",
  "weekEnd": "2024-01-21",
  "days": [
    {
      "dayOfWeek": 1,
      "dayOfWeekName": "Lunes",
      "date": "2024-01-15",
      "hasSchedule": true,
      "shiftName": "Turno Mañana",
      "startTime": "08:00:00",
      "endTime": "17:00:00",
      "resolutionSource": "GROUP"
    },
    ...
  ]
}
```

## Resolución de Horarios

El sistema resuelve el horario activo de una persona siguiendo estas reglas de prioridad:

1. **Asignación a nivel de persona** tiene prioridad sobre asignación a nivel de grupo
2. Dentro del mismo nivel, se usa el campo `Priority` (menor = mayor prioridad)
3. Solo se consideran asignaciones activas (`IsActive = true`) y no archivadas
4. La fecha actual debe estar dentro del rango `EffectiveFrom` - `EffectiveTo`

## Integración con Marcaje de Asistencia

Cuando se marca asistencia (`POST /api/attendances/mark`), el sistema:

1. Guarda el registro de asistencia
2. Actualiza automáticamente el `DailyAttendanceSummary` para la persona y fecha
3. Calcula métricas de tardanza/puntualidad basándose en el horario resuelto

## Cálculo de Métricas

- **WasOnTime**: Llegó antes o igual a la hora de inicio + período de gracia
- **WasLate**: Llegó después de la hora de inicio + período de gracia
- **MinutesLate**: Diferencia entre hora real de llegada y hora esperada
- **MinutesOvertime**: Diferencia entre hora real de salida y hora esperada de fin (si es positiva)
- **WasAbsent**: Tenía horario asignado pero no marcó entrada

## Arquitectura

```
src/
├── Domain/
│   └── Entities/
│       ├── ShiftTemplate.cs
│       ├── ScheduleAssignment.cs
│       └── DailyAttendanceSummary.cs
├── Application/
│   ├── Common/Interfaces/
│   │   ├── IScheduleResolutionService.cs
│   │   └── IDailyAttendanceService.cs
│   ├── ShiftTemplates/
│   │   ├── Commands/
│   │   └── Queries/
│   ├── ScheduleAssignments/
│   │   ├── Commands/
│   │   └── Queries/
│   └── AttendanceSummaries/
│       └── Queries/
├── Infrastructure/
│   ├── Data/Configurations/
│   │   ├── ShiftTemplateConfiguration.cs
│   │   ├── ScheduleAssignmentConfiguration.cs
│   │   └── DailyAttendanceSummaryConfiguration.cs
│   └── Services/Schedule/
│       ├── ScheduleResolutionService.cs
│       └── DailyAttendanceService.cs
└── Web/
    └── Endpoints/
        ├── ShiftTemplates.cs
        ├── ScheduleAssignments.cs
        └── AttendanceSummaries.cs
```

## Migración

La migración `AddShiftScheduleSystem` crea las siguientes tablas:
- `ShiftTemplates`
- `ScheduleAssignments`
- `DailyAttendanceSummaries`

Con los índices optimizados para:
- Búsqueda por tenant + código (ShiftTemplates)
- Resolución de horarios por persona/grupo + día + fecha efectiva
- Consultas de resúmenes por persona + fecha
- Reportes de tardanzas y ausencias
