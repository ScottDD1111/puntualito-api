# SISTEMA DE TURNOS Y HORARIOS (SHIFT SCHEDULES SYSTEM)
## Documentacion Tecnica Completa

**Version:** 1.0
**Fecha:** Enero 2026
**Proyecto:** Puntualito
**Rama:** feature/shift-schedules-system

---

## 1. RESUMEN EJECUTIVO

### Que es el Sistema de Turnos?

El Sistema de Turnos y Horarios es un modulo integral de Puntualito que permite a las organizaciones definir y gestionar los horarios de trabajo de sus empleados. Proporciona:

- **Plantillas de Turnos Reutilizables**: Definir turnos estandar (Manana, Tarde, Noche) una sola vez y reutilizarlos multiples veces
- **Asignacion Flexible**: Asignar turnos a grupos completos o a personas especificas
- **Resolucion Automatica**: Determinar automaticamente que turno tiene una persona en una fecha especifica
- **Calculo de Metricas**: Calcular automaticamente tardanzas, ausencias, horas extra y puntualidad

### Casos de Uso Principales

1. **Administrador del Tenant**
   - Crear y mantener plantillas de turnos
   - Asignar turnos a grupos enteros
   - Ver reportes de puntualidad de toda la organizacion
   - Configurar tolerancias por tipo de turno

2. **Lider de Grupo**
   - Ver el horario de su equipo
   - Asignar turnos especiales a miembros de su grupo
   - Revisar tardanzas y ausencias de su equipo

3. **Empleado**
   - Ver su horario semanal
   - Ver si tiene un turno especial o hereda del grupo

---

## 2. ENTIDADES DEL DOMINIO

### 2.1 ShiftTemplate (Plantilla de Turno)

Define un turno de trabajo reutilizable con sus horarios y configuracion de tolerancias.

**Tabla:** ShiftTemplates

| Campo | Tipo | Descripcion |
|-------|------|-------------|
| ShiftTemplateId | Guid | Identificador unico (PK) |
| TenantId | Guid | Tenant propietario (FK) |
| Name | string | Nombre del turno (ej: "Turno Manana") |
| Code | string | Codigo unico por tenant (ej: "MORNING") |
| StartTime | TimeOnly | Hora de inicio del turno (ej: 08:00) |
| EndTime | TimeOnly | Hora de fin del turno (ej: 17:00) |
| GraceMinutesLate | int | Minutos de tolerancia para tardanza (default: 10) |
| GraceMinutesEarly | int | Minutos permitidos de llegada anticipada (default: 30) |
| IsFlexible | bool | Indica si es un turno flexible |
| MinHoursRequired | decimal? | Horas minimas requeridas (solo si IsFlexible) |
| IsActive | bool | Estado del turno |
| Color | string? | Color hexadecimal para UI (ej: "#4CAF50") |
| Description | string? | Descripcion opcional |

**Ejemplo de Plantillas Estandar:**

```
Turno Manana (MORNING)
  Inicio: 08:00
  Fin: 17:00
  Tolerancia: 15 minutos
  Color: Verde (#4CAF50)

Turno Tarde (AFTERNOON)
  Inicio: 14:00
  Fin: 22:00
  Tolerancia: 10 minutos
  Color: Azul (#2196F3)

Turno Noche (NIGHT)
  Inicio: 22:00
  Fin: 06:00 (dia siguiente)
  Tolerancia: 10 minutos
  Color: Morado (#9C27B0)
```

---

### 2.2 ScheduleAssignment (Asignacion de Horario)

Asigna una plantilla de turno a un grupo o persona para dias especificos de la semana.

**Tabla:** ScheduleAssignments

| Campo | Tipo | Descripcion |
|-------|------|-------------|
| ScheduleAssignmentId | Guid | Identificador unico (PK) |
| TenantId | Guid | Tenant propietario (FK) |
| ShiftTemplateId | Guid | Plantilla de turno (FK) |
| GroupId | Guid? | Grupo al que aplica (exclusivo con PersonaId) |
| PersonaId | Guid? | Persona individual (exclusivo con GroupId) |
| DayOfWeek | WorkDayOfWeek | Dia de la semana (1=Lunes...7=Domingo) |
| EffectiveFrom | DateOnly | Fecha inicio de vigencia |
| EffectiveTo | DateOnly? | Fecha fin de vigencia (NULL = indefinido) |
| Priority | int | Prioridad de resolucion (default: 100, menor = mayor prioridad) |
| IsActive | bool | Estado de la asignacion |

**Restriccion Importante:** Exactamente uno de GroupId o PersonaId debe estar asignado (nunca ambos, nunca ninguno)

**Regla de Prioridad:** Las asignaciones de PERSONA siempre tienen mayor prioridad que las de GRUPO

---

### 2.3 DailyAttendanceSummary (Resumen Diario de Asistencia)

Almacena el resumen calculado de la asistencia de una persona para un dia especifico.

**Tabla:** DailyAttendanceSummaries

| Campo | Tipo | Descripcion |
|-------|------|-------------|
| DailyAttendanceSummaryId | Guid | Identificador unico |
| PersonaId | Guid | Persona evaluada |
| WorkDate | DateOnly | Fecha del dia laboral |
| **Horario Esperado** | | |
| IsScheduledToWork | bool | Si tenia horario asignado para ese dia |
| ExpectedStartTime | TimeOnly? | Hora de entrada esperada |
| ExpectedEndTime | TimeOnly? | Hora de salida esperada |
| **Asistencia Real** | | |
| ActualStartTime | TimeOnly? | Hora del primer check-in |
| ActualEndTime | TimeOnly? | Hora del ultimo check-out |
| MinutesWorked | int | Minutos totales trabajados |
| **Metricas Calculadas** | | |
| MinutesLate | int | Minutos de tardanza (0 si fue puntual) |
| MinutesOvertime | int | Minutos de horas extra |
| **Indicadores** | | |
| WasAbsent | bool | true si tenia horario pero no marco entrada |
| WasOnTime | bool | true si llego a tiempo o dentro de gracia |
| WasLate | bool | true si llego despues del periodo de gracia |
| ResolutionSource | string | "PERSON", "GROUP", o "NONE" |

---

## 3. ENDPOINTS DE LA API

### 3.1 PLANTILLAS DE TURNO (ShiftTemplates)

**Base URL:** `/api/shift-templates`

| Metodo | Ruta | Descripcion | Permisos |
|--------|------|-------------|----------|
| GET | `/api/shift-templates` | Listar plantillas (paginado) | ADMIN, SUPER_ADMIN |
| GET | `/api/shift-templates/{id}` | Obtener una plantilla | ADMIN, SUPER_ADMIN |
| POST | `/api/shift-templates` | Crear plantilla | ADMIN, SUPER_ADMIN |
| PUT | `/api/shift-templates/{id}` | Actualizar plantilla | ADMIN, SUPER_ADMIN |
| DELETE | `/api/shift-templates/{id}` | Eliminar plantilla (soft delete) | ADMIN, SUPER_ADMIN |

**Ejemplo - Crear Plantilla:**
```json
POST /api/shift-templates
{
  "name": "Turno Manana",
  "code": "MORNING",
  "startTime": "08:00:00",
  "endTime": "17:00:00",
  "graceMinutesLate": 15,
  "graceMinutesEarly": 30,
  "color": "#4CAF50",
  "description": "Turno estandar de oficina"
}
```

---

### 3.2 ASIGNACIONES DE HORARIO (ScheduleAssignments)

**Base URL:** `/api/schedule-assignments`

| Metodo | Ruta | Descripcion | Permisos |
|--------|------|-------------|----------|
| GET | `/api/schedule-assignments` | Listar asignaciones (paginado) | ADMIN, LEADER, DIRECTOR |
| GET | `/api/schedule-assignments/my-weekly` | Mi horario semanal | Todos |
| GET | `/api/schedule-assignments/person/{id}/weekly` | Horario de una persona | ADMIN, LEADER (su grupo) |
| POST | `/api/schedule-assignments` | Crear asignacion | ADMIN, LEADER (su grupo) |
| PUT | `/api/schedule-assignments/{id}` | Actualizar asignacion | ADMIN, LEADER (su grupo) |
| DELETE | `/api/schedule-assignments/{id}` | Eliminar asignacion | ADMIN, LEADER (su grupo) |

**Ejemplo - Asignar turno a un grupo (Lunes a Viernes):**
```json
POST /api/schedule-assignments
{
  "shiftTemplateId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "groupId": "1fa85f64-5717-4562-b3fc-2c963f66afa6",
  "personaId": null,
  "dayOfWeek": 1,
  "effectiveFrom": "2026-01-01",
  "effectiveTo": null,
  "priority": 100
}
```

**Ejemplo - Override personal para un empleado:**
```json
POST /api/schedule-assignments
{
  "shiftTemplateId": "7fa85f64-5717-4562-b3fc-2c963f66afa6",
  "groupId": null,
  "personaId": "5fa85f64-5717-4562-b3fc-2c963f66afa6",
  "dayOfWeek": 3,
  "effectiveFrom": "2026-01-22",
  "effectiveTo": "2026-03-31",
  "priority": 50
}
```

---

### 3.3 RESUMENES DE ASISTENCIA (AttendanceSummaries)

**Base URL:** `/api/attendance-summaries`

| Metodo | Ruta | Descripcion | Permisos |
|--------|------|-------------|----------|
| GET | `/api/attendance-summaries` | Listar resumenes (paginado) | ADMIN, LEADER, DIRECTOR |
| POST | `/api/attendance-summaries/generate` | Generar resumenes del dia | ADMIN, SUPER_ADMIN |
| POST | `/api/attendance-summaries/{personaId}/recalculate` | Recalcular resumen | ADMIN, LEADER (su grupo) |

**Parametros de consulta para GET:**
- `groupId`: Filtrar por grupo
- `personId`: Filtrar por persona
- `startDate`, `endDate`: Rango de fechas
- `wasLate`: Solo tardanzas (true/false)
- `wasAbsent`: Solo ausencias (true/false)

---

## 4. FLUJO DE RESOLUCION DE HORARIOS

### Como se determina el turno de una persona?

1. **Buscar asignacion PERSONAL** para el dia de la semana
   - Si existe y esta activa y vigente -> Usar ese turno
   - ResolutionSource = "PERSON"

2. **Si no hay personal, buscar asignacion de GRUPO**
   - Obtener el GroupId de la persona
   - Buscar asignacion del grupo para ese dia
   - Si existe -> Usar ese turno
   - ResolutionSource = "GROUP"

3. **Si no hay ninguna asignacion**
   - La persona no tiene turno ese dia
   - ResolutionSource = "NONE"

### Ejemplo Practico:

```
Juan pertenece al grupo "Ventas"

Asignaciones existentes:
- Grupo Ventas: Turno Manana (08:00-17:00) - Lunes a Viernes
- Juan personal: Turno Tarde (14:00-22:00) - Solo Miercoles

Resolucion para Juan:
- Lunes: Turno Manana (del grupo)
- Martes: Turno Manana (del grupo)
- Miercoles: Turno Tarde (personal - override)
- Jueves: Turno Manana (del grupo)
- Viernes: Turno Manana (del grupo)
- Sabado: Sin turno
- Domingo: Sin turno
```

---

## 5. CALCULO DE METRICAS

### WasOnTime (Llego a Tiempo?)
```
WasOnTime = true si:
  ActualStartTime <= (ExpectedStartTime + GraceMinutesLate)
```

### WasLate (Llego Tarde?)
```
WasLate = true si:
  ActualStartTime > (ExpectedStartTime + GraceMinutesLate)
  Y IsScheduledToWork = true
```

### MinutesLate (Minutos de Tardanza)
```
MinutesLate = (ActualStartTime - ExpectedStartTime) en minutos
Solo si WasLate = true
```

### WasAbsent (Estuvo Ausente?)
```
WasAbsent = true si:
  IsScheduledToWork = true
  Y ActualStartTime IS NULL
```

### MinutesOvertime (Horas Extra)
```
MinutesOvertime = (ActualEndTime - ExpectedEndTime) en minutos
Solo si ActualEndTime > ExpectedEndTime
```

### Ejemplo:

```
Turno: 08:00 - 17:00, Gracia: 15 minutos

Caso 1: Llego 07:55 -> WasOnTime=true, MinutesLate=0
Caso 2: Llego 08:10 -> WasOnTime=true (dentro de gracia)
Caso 3: Llego 08:25 -> WasLate=true, MinutesLate=25
Caso 4: No marco -> WasAbsent=true
Caso 5: Salio 17:45 -> MinutesOvertime=45
```

---

## 6. PERMISOS POR ROL

| Accion | SUPER_ADMIN | ADMIN | DIRECTOR | LEADER | MEMBER |
|--------|-------------|-------|----------|--------|--------|
| **Plantillas de Turno** | | | | | |
| Crear/Editar/Eliminar | Si | Si | No | No | No |
| Ver | Si | Si | Si | Si | No |
| **Asignaciones** | | | | | |
| Crear (cualquier grupo) | Si | Si | No | No | No |
| Crear (su grupo) | Si | Si | Si | Si | No |
| Editar/Eliminar (su grupo) | Si | Si | No | Si | No |
| **Mi Horario** | | | | | |
| Ver | Si | Si | Si | Si | Si |
| **Reportes** | | | | | |
| Ver todos | Si | Si | No | No | No |
| Ver su grupo | Si | Si | Si | Si | No |
| Generar resumenes | Si | Si | No | No | No |
| Recalcular (su grupo) | Si | Si | No | Si | No |

---

## 7. INTEGRACION CON MARCAJE DE ASISTENCIA

Cuando un empleado marca asistencia (check-in o check-out):

1. Se guarda el registro de Attendance
2. Se llama automaticamente a `UpdateDailySummaryAsync`
3. El servicio:
   - Resuelve el turno esperado para ese dia
   - Obtiene todos los attendance del dia
   - Calcula: ActualStartTime, ActualEndTime, MinutesWorked
   - Calcula: WasLate, WasOnTime, MinutesLate, MinutesOvertime
   - Guarda el DailyAttendanceSummary

---

## 8. ESTRUCTURA DE ARCHIVOS

```
src/
├── Domain/Entities/
│   ├── ShiftTemplate.cs
│   ├── ScheduleAssignment.cs
│   └── DailyAttendanceSummary.cs
├── Application/
│   ├── ShiftTemplates/
│   │   ├── Commands/ (Create, Update, Delete)
│   │   ├── Queries/ (GetShiftTemplates, GetShiftTemplateById)
│   │   └── ShiftTemplateDto.cs
│   ├── ScheduleAssignments/
│   │   ├── Commands/ (Create, Update, Delete)
│   │   ├── Queries/ (GetScheduleAssignments, GetMyWeekly, GetPersonWeekly)
│   │   └── ScheduleAssignmentDto.cs
│   ├── AttendanceSummaries/
│   │   ├── Commands/ (GenerateDailySummaries, RecalculateSummary)
│   │   ├── Queries/ (GetAttendanceSummaries)
│   │   └── AttendanceSummaryDto.cs
│   └── Common/Interfaces/
│       ├── IScheduleResolutionService.cs
│       └── IDailyAttendanceService.cs
├── Infrastructure/
│   ├── Services/Schedule/
│   │   ├── ScheduleResolutionService.cs
│   │   └── DailyAttendanceService.cs
│   └── Data/Configurations/
│       ├── ShiftTemplateConfiguration.cs
│       ├── ScheduleAssignmentConfiguration.cs
│       └── DailyAttendanceSummaryConfiguration.cs
└── Web/Endpoints/
    ├── ShiftTemplates.cs
    ├── ScheduleAssignments.cs
    └── AttendanceSummaries.cs
```

---

## 9. TESTS IMPLEMENTADOS

### Tests de Validadores (FluentValidation)
- CreateShiftTemplateCommandValidatorTests (11 tests)
- UpdateShiftTemplateCommandValidatorTests
- CreateScheduleAssignmentCommandValidatorTests (9 tests)
- UpdateScheduleAssignmentCommandValidatorTests
- GenerateDailySummariesCommandValidatorTests (9 tests)
- RecalculateSummaryCommandValidatorTests (9 tests)

### Tests de Handlers
- ShiftTemplateHandlerTests (9 tests)
- ScheduleAssignmentHandlerTests (11 tests)
- AttendanceSummaryHandlerTests (11 tests)

### Tests de Metricas
- DailyAttendanceMetricsTests (13 tests)

**Total: 95 tests pasando**

---

## 10. MIGRACION DE BASE DE DATOS

La migracion `20260126044414_AddShiftScheduleSystem.cs` crea:

1. **Tabla ShiftTemplates** con indices por TenantId + Code
2. **Tabla ScheduleAssignments** con:
   - CHECK constraint para GroupId XOR PersonaId
   - Indices optimizados para resolucion de horarios
3. **Tabla DailyAttendanceSummaries** con:
   - Indice unico por TenantId + PersonaId + WorkDate
   - Indices para reportes por fecha y metricas

---

## 11. MIGRACION USER/PERSON → PERSONA (MODELO UNIFICADO)

### 11.1 Resumen del Cambio

Se unificaron las entidades `User` y `Person` en una sola entidad llamada `Persona`. Este cambio simplifica el modelo de datos y elimina la complejidad de manejar dos entidades separadas para representar a los usuarios del sistema.

### 11.2 Antes vs Despues

| Antes | Despues |
|-------|---------|
| Entidad `User` (credenciales, login) | Entidad `Persona` (todo unificado) |
| Entidad `Person` (datos personales) | - |
| Relacion User ↔ Person via PersonId | Todo en Persona |
| `UserId` como identificador | `PersonaId` como identificador |
| `UserRoles` (tabla intermedia) | `PersonaRoles` (tabla intermedia) |

### 11.3 Cambios en Entidades

**Entidad Persona (nueva):**
```
PersonaId (Guid) - PK, identificador unico
TenantId (Guid?) - FK al Tenant
GroupId (Guid?) - FK al Grupo donde pertenece

// Datos personales (antes en Person)
FirstName, LastName, DocumentType, DocumentNumber
DateOfBirth, Gender, PhoneNumber, Address, City, State, Country
ProfilePhotoUrl, ThumbnailUrl

// Credenciales (antes en User)
Email, Username, PasswordHash, PasswordSalt
HasCredentials (bool) - indica si puede hacer login
HasMobileAccess (bool) - acceso a app movil
CanMarkOwnAttendance (bool) - puede marcar su propia asistencia

// Enrollment
EnrollmentStatus (enum): PENDING, COMPLETED, FAILED
EnrolledBy (Guid?) - quien lo inscribio
EnrolledAt (DateTime?) - cuando se inscribio
FaceEmbedding (string?) - embedding facial
Pin (string?) - PIN encriptado

// Navegacion
PersonaRoles - coleccion de roles asignados
```

**Entidad PersonaRole (antes UserRole):**
```
PersonaRoleId (Guid) - PK
PersonaId (Guid) - FK a Persona
RoleId (Guid) - FK a Role
Priority (int) - prioridad del rol
ValidFrom, ValidTo - vigencia
IsActive (bool)
```

### 11.4 Cambios en Endpoints

| Endpoint Anterior | Endpoint Nuevo |
|-------------------|----------------|
| `POST /api/users/login` | `POST /api/personas/login` |
| `GET /api/users` | `GET /api/personas` |
| `GET /api/users/{id}` | `GET /api/personas/{id}` |
| `POST /api/users` | `POST /api/personas` |
| `PUT /api/users/{id}` | `PUT /api/personas/{id}` |
| `DELETE /api/users/{id}` | `DELETE /api/personas/{id}` |
| `GET /api/persons` | `GET /api/personas` |
| `POST /api/persons` | `POST /api/personas` |

### 11.5 Cambios en Respuesta de Login

**Antes:**
```json
{
  "succeeded": true,
  "user": {
    "userId": "guid",
    "username": "...",
    "email": "..."
  },
  "token": "jwt..."
}
```

**Ahora:**
```json
{
  "success": true,
  "persona": {
    "personaId": "guid",
    "firstName": "...",
    "lastName": "...",
    "email": "...",
    "primaryRoleKey": "ADMIN",
    "primaryRoleName": "Administrador",
    "activeRoles": ["ADMIN", "LEADER"],
    "groupId": "guid",
    "groupName": "Ventas",
    "assignedGroups": [...],
    "canMarkOwnAttendance": true,
    "hasMobileAccess": true,
    "enrollmentStatus": "COMPLETED"
  },
  "token": "jwt...",
  "expiresAt": "2026-01-30T12:00:00Z"
}
```

### 11.6 Cambios en la App Mobile

La app mobile (Flutter) fue actualizada para soportar el nuevo modelo:

1. **Constantes de API** (`api_constants.dart`):
   - Endpoints actualizados a `/personas/...`
   - Aliases legacy mantenidos para compatibilidad

2. **DTOs de Respuesta**:
   - `UserDto` → ahora usa `personaId` (con getter `userId` para compatibilidad)
   - `LoginResponse` → soporta tanto `success` como `succeeded`
   - Soporte para `persona` y `user` en parsing

3. **Servicios**:
   - `AuthApi` → usa `personaId` en lugar de `userId`
   - Todos los requests usan los nuevos endpoints

### 11.7 Tabla de Referencias Actualizadas

| Tabla | Campo Anterior | Campo Nuevo |
|-------|----------------|-------------|
| Groups | DirectorId | DirectorPersonaId |
| Groups | LeaderId | LeaderPersonaId |
| Attendances | PersonId | PersonaId |
| Attendances | MarkedById | MarkedByPersonaId |
| Devices | AssignedUserId | AssignedPersonaId |
| AuditLogs | UserId | PersonaId |
| LeaveRequests | PersonId | PersonaId |
| WorkSchedules | PersonId | PersonaId |
| PersonAuthMethods | PersonId | PersonaId |
| PersonBiometricSettings | PersonId | PersonaId |
| DailyAttendanceSummaries | PersonId | PersonaId |
| ScheduleAssignments | PersonId | PersonaId |

### 11.8 Migracion de Datos

Para migrar datos existentes de User/Person a Persona:

```sql
-- Ejemplo de migracion (pseudo-codigo)
INSERT INTO Personas (PersonaId, TenantId, FirstName, LastName, Email, ...)
SELECT
    p.PersonId as PersonaId,
    p.TenantId,
    p.FirstName,
    p.LastName,
    u.Email,
    u.Username,
    u.PasswordHash,
    u.PasswordSalt,
    CASE WHEN u.UserId IS NOT NULL THEN 1 ELSE 0 END as HasCredentials,
    ...
FROM Persons p
LEFT JOIN Users u ON u.PersonId = p.PersonId;
```

### 11.9 Notas Importantes

1. **Compatibilidad**: Los endpoints legacy (`/api/users`, `/api/persons`) fueron removidos. Usar solo `/api/personas`.

2. **HasCredentials**: No todas las personas tienen credenciales. Trabajadores que solo se marcan por supervisor no necesitan login.

3. **Roles**: Los roles se asignan via `PersonaRoles`. Una persona puede tener multiples roles con diferentes prioridades.

4. **Enrollment**: El flujo de enrollment ahora esta unificado en Persona. El campo `EnrollmentStatus` indica el estado.

---

**FIN DEL DOCUMENTO**
