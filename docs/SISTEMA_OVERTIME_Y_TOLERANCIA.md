# SISTEMA DE HORAS EXTRA Y TOLERANCIA
## Documentacion Tecnica Completa

**Version:** 1.0
**Fecha:** Marzo 2026
**Proyecto:** Puntualito

---

## 1. RESUMEN EJECUTIVO

### Que es el Sistema de Horas Extra?

El sistema de horas extra (overtime) de Puntualito detecta, calcula y gestiona automaticamente las horas trabajadas fuera del horario asignado. Permite a las organizaciones:

- **Detectar overtime automaticamente**: Cualquier tiempo trabajado antes o despues del turno asignado se registra como hora extra
- **Configurar politicas de pago**: Elegir entre solo registrar, pagar con aprobacion, o pagar automaticamente
- **Aprobar excepciones**: Los supervisores pueden aprobar horas extra que no cumplen la politica (por ejemplo, debajo del umbral minimo)
- **Mantener un historial auditable**: Cada aprobacion queda registrada con quien aprobo, cuando, y por que

---

## 2. CONCEPTOS CLAVE

### 2.1 Tolerancia (Minutos de gracia)

La tolerancia es un margen de gracia que determina si una persona llego **puntual o tarde**. NO afecta el calculo de horas extra.

**Ejemplo con turno 09:00-18:00 y tolerancia de 15 minutos:**

| Situacion | Hora real | Puntualidad | Horas extra |
|-----------|-----------|-------------|-------------|
| Llega temprano dentro de tolerancia | 08:50 | Puntual | 10 min pre-turno |
| Llega a la hora | 09:00 | Puntual | 0 |
| Llega un poco tarde | 09:10 | Puntual (dentro de gracia) | 0 |
| Llega tarde | 09:20 | Tarde (20 min) | 0 |
| Sale a la hora | 18:00 | Normal | 0 |
| Sale un poco despues | 18:10 | Normal | 10 min post-turno |
| Sale mucho despues | 18:45 | Normal | 45 min post-turno |
| Sale antes dentro de tolerancia | 17:50 | Normal | 0 |
| Sale mucho antes | 17:30 | Salida anticipada (30 min) | 0 |

**Regla fundamental**: La tolerancia y el overtime son independientes:
- **Tolerancia** = margen para determinar puntualidad (tarde/a tiempo)
- **Overtime** = tiempo extra trabajado, calculado siempre desde el horario del turno

### 2.2 Tipos de Overtime

| Campo | Descripcion |
|-------|-------------|
| `MinutesOvertimePre` | Minutos trabajados ANTES del inicio del turno |
| `MinutesOvertimePost` | Minutos trabajados DESPUES del fin del turno |
| `MinutesOvertime` | Total = Pre + Post |
| `MinutesOvertimePayable` | Total despues de aplicar politica (minimo, redondeo) |
| `MinutesOvertimeApproved` | Minutos finalmente aprobados para pago |

### 2.3 Seleccion de Marcas

Cuando una persona tiene multiples marcas de entrada o salida en un dia:
- **Entrada**: Se usa la **primera** marca de entrada (la mas temprana)
- **Salida**: Se usa la **ultima** marca de salida (la mas tardia)

Este es el estandar de la industria (Kronos/UKG, ADP, BambooHR) y captura el periodo completo de trabajo.

---

## 3. POLITICA DE OVERTIME (Configuracion por Tenant)

Cada tenant configura como se manejan las horas extra. La configuracion se encuentra en **Super Admin → Clientes → [Tenant] → Editar → Politica de Overtime**.

### 3.1 Presets Disponibles

| Preset | Descripcion | Uso tipico |
|--------|-------------|------------|
| **Solo registrar** | Registra horas extra en reportes pero no se pagan | Escuelas, organizaciones que solo quieren visibilidad |
| **Pagar con aprobacion** | Las horas extra van a una cola de aprobacion | Empresas que quieren control sobre que overtime se paga |
| **Pagar automaticamente** | Toda hora extra se paga sin aprobacion | Fabricas con politica de pago automatico |
| **Personalizado** | Configuracion avanzada con todos los parametros | Organizaciones con reglas especificas |

### 3.2 Campos de Configuracion

| Campo | Tipo | Default | Descripcion |
|-------|------|---------|-------------|
| `OvertimeEnabled` | bool | true | Habilita/deshabilita el registro de overtime |
| `OvertimePaymentMode` | enum | RequiresApproval | TrackOnly, RequiresApproval, Automatic |
| `OvertimeMinimumMinutes` | int | 0 | Minimo de minutos para que cuente como overtime pagable |
| `OvertimeRoundingMinutes` | int | 1 | Incremento de redondeo (1, 15, 30, 60) |
| `OvertimeRoundingMode` | enum | Floor | Floor (abajo), Ceiling (arriba), Nearest (mas cercano) |
| `OvertimeRequiresApproval` | bool | true | Si se requiere aprobacion manual |
| `OvertimeAutoApproveThresholdMinutes` | int | 0 | Auto-aprobar si overtime <= este valor. 0 = nunca |

### 3.3 Mapeo de Presets a Campos

| Preset | PaymentMode | Enabled | MinMinutes | Rounding | RequiresApproval |
|--------|-------------|---------|------------|----------|-----------------|
| Solo registrar | TrackOnly | true | - | - | - |
| Pagar con aprobacion | RequiresApproval | true | 0 | 1 min | true |
| Pagar automaticamente | Automatic | true | 0 | 1 min | false |
| Personalizado | - | configurable | configurable | configurable | configurable |

---

## 4. FLUJO DE CALCULO

### 4.1 Flujo Completo

```
Marcas de asistencia (CheckIn/CheckOut con status Synced o Approved)
    |
    v
Seleccionar primera entrada y ultima salida del dia
    |
    v
Resolver turno asignado (persona → grupo → sin turno)
    |
    v
PUNTUALIDAD (usa tolerancia):
- ¿Llego dentro del margen de gracia? → Puntual
- ¿Llego despues del margen? → Tarde (X minutos)
- ¿Salio antes del margen? → Salida anticipada
    |
    v
OVERTIME (usa horario del turno, NO tolerancia):
- OT Pre = max(0, inicio_turno - hora_entrada)
- OT Post = max(0, hora_salida - fin_turno)
- OT Total = Pre + Post
    |
    v
POLITICA DEL TENANT:
- ¿Ya fue aprobado manualmente? → Respetar aprobacion previa
- ¿PaymentMode = TrackOnly? → Payable = 0, sin cola de aprobacion
- ¿OT < minimo? → Payable = 0, flag "bajo umbral", pero queda pendiente
- Aplicar redondeo → Payable final
    |
    v
APROBACION:
- PaymentMode = Automatic → Auto-aprobar
- OT <= umbral auto-aprobacion → Auto-aprobar
- Otro caso → Queda pendiente de aprobacion manual
    |
    v
RESULTADO:
- MinutesWorked = Regular + Aprobado
- MinutesOvertimePayable = lo que la politica determina
- MinutesOvertimeApproved = lo que el supervisor aprobo
```

### 4.2 Aprobaciones Manuales Previas

Si un supervisor ya aprobo manualmente el overtime de un dia, y luego cambia la politica del tenant (por ejemplo, sube el minimo de 0 a 30 min), al recalcular:

- **La aprobacion manual se respeta**. No se pisa con la politica nueva.
- `MinutesOvertimePayable = MinutesOvertimeApproved` (se iguala a lo aprobado)
- Esto permite que decisiones tomadas por supervisores no se pierdan por cambios administrativos posteriores

### 4.3 Overtime Bajo Umbral

Cuando el overtime detectado es menor al minimo configurado:

- `MinutesOvertimePayable = 0` (no es pagable segun la politica)
- `OvertimeBelowMinimumThreshold = true` (flag para el frontend)
- `HasPendingOvertimeApproval = true` (queda en la cola de aprobacion)
- Un supervisor puede aprobarlo como excepcion ("por esta vez, pasa")

Esto permite que la politica sea el default, pero siempre haya espacio para excepciones justificadas.

---

## 5. INTERFAZ DE USUARIO

### 5.1 Tab de Pendientes (Asistencias → Pendientes)

Una sola tab unificada muestra dos tipos de pendientes:

| Tag | Color | Que es | Acciones |
|-----|-------|--------|----------|
| Marca fuera de horario | Naranja | Alguien marco fuera de su turno o zona | Aprobar, Rechazar |
| Horas extra | Azul | Overtime detectado que necesita aprobacion | Aprobar, Ajustar, Rechazar |
| Bajo umbral | Amber | Overtime por debajo del minimo configurado | Aprobar (excepcion), Ajustar, Rechazar |

**Acciones disponibles:**
- **Aprobar**: Aprueba el overtime completo (o la marca)
- **Ajustar**: Permite cambiar la cantidad de minutos aprobados (solo overtime)
- **Rechazar**: Rechaza con motivo obligatorio

### 5.2 Configuracion de Overtime (Editar Tenant)

La seccion "Politica de Overtime" muestra:

1. **Toggle** "Registrar horas extra" (habilitar/deshabilitar)
2. **4 cards seleccionables** con el preset activo
3. Cada card muestra un ejemplo concreto con el escenario 18:00/18:45
4. El preset "Personalizado" expande los campos avanzados
5. El preset "Pagar con aprobacion" muestra campo opcional de auto-aprobacion

---

## 6. SNAPSHOTS (Integridad Historica)

Cuando se calcula un resumen diario, el sistema congela ("snapshot") los valores del turno en ese momento:

```
SnapshotEntryToleranceMinutes    Tolerancia de entrada vigente al momento
SnapshotExitToleranceMinutes     Tolerancia de salida vigente al momento
SnapshotBreakMinutes             Minutos de almuerzo/break vigentes
SnapshotRateMultiplier           Multiplicador de tarifa del turno
SnapshotIsFlexible               Si el turno era flexible
SnapshotMinHoursRequired         Horas minimas requeridas
SnapshotCrossesMidnight          Si el turno cruzaba medianoche
```

**Por que importa:**

Si hoy el turno tiene 60 minutos de almuerzo y manana lo cambias a 120, los registros calculados con 60 minutos **no cambian**. Reflejan la realidad de ese dia, no la configuracion actual.

Para que un registro viejo use los valores nuevos, hay que recalcularlo explicitamente. Pero normalmente no se deberia hacer — el snapshot preserva la verdad historica.

**Ejemplo:** Un empleado trabajo 9 horas con 1 hora de almuerzo → 8 horas regulares. Si despues cambias el almuerzo a 2 horas, el registro sigue diciendo 8 horas (no 7). Porque cuando trabajo, el almuerzo ERA de 1 hora.

---

## 7. MODELO DE DATOS

### 7.1 DailyAttendanceSummary (campos de overtime)

```
MinutesRegular              int     Horas regulares del turno
MinutesOvertimePre          int     Overtime antes del turno
MinutesOvertimePost         int     Overtime despues del turno
MinutesOvertime             int     Total (Pre + Post)
MinutesOvertimePayable      int     Despues de aplicar politica
MinutesOvertimeApproved     int     Aprobado por supervisor
MinutesWorked               int     Regular + Aprobado

HasPendingOvertimeApproval  bool    Pendiente de aprobacion
OvertimeBelowMinimumThreshold bool  Bajo el umbral minimo
OvertimeApproved            bool    Fue aprobado
OvertimeApprovedByPersonaId Guid?   Quien aprobo
OvertimeApprovedAt          DateTime? Cuando se aprobo
OvertimeApprovalNotes       string? Notas de aprobacion
```

### 7.2 Tenant (campos de politica)

```
OvertimeEnabled                     bool    Overtime habilitado
OvertimePaymentMode                 enum    TrackOnly/RequiresApproval/Automatic
OvertimeMinimumMinutes              int     Minimo para contar como pagable
OvertimeRoundingMinutes             int     Incremento de redondeo
OvertimeRoundingMode                enum    Floor/Ceiling/Nearest
OvertimeRequiresApproval            bool    Requiere aprobacion manual
OvertimeAutoApproveThresholdMinutes int     Umbral de auto-aprobacion
```

### 7.3 ShiftTemplate (campos de tolerancia)

```
EntryToleranceMinutes       int     Minutos de gracia para entrada (default 15)
ExitToleranceMinutes        int     Minutos de gracia para salida (default 15)
```

---

## 8. ENDPOINTS API

### 7.1 Recalcular Resumen

```
POST /api/attendance-summaries/{personaId}/recalculate?date=YYYY-MM-DD
```

Recalcula el resumen diario de una persona para una fecha especifica. Solo roles ADMIN, SUPER_ADMIN, DIRECTOR, LEADER.

### 7.2 Aprobar Overtime

```
POST /api/attendance-summaries/overtime/{summaryId}/approve
Body: { "notes": "string", "approvedMinutes": number }
```

### 7.3 Rechazar Overtime

```
POST /api/attendance-summaries/overtime/{summaryId}/reject
Body: { "reason": "string" }
```

### 7.4 Listar Overtime Pendiente

```
GET /api/attendance-summaries/overtime/pending?page=1&pageSize=50
```

### 7.5 Actualizar Politica del Tenant

```
PUT /api/tenants/{tenantId}
Body: { "overtimePaymentMode": "TrackOnly" | "RequiresApproval" | "Automatic", ... }
```

---

## 9. EJEMPLOS PRACTICOS

### Ejemplo 1: Escuela que solo quiere visibilidad

**Configuracion**: Preset "Solo registrar"

Un profesor llega a las 07:50 (turno 08:00-14:00) y se va a las 14:30.
- OT Pre: 10 min, OT Post: 30 min, Total: 40 min
- Payable: 0 (modo TrackOnly)
- No aparece en cola de aprobacion
- Se ve en reportes para analisis

### Ejemplo 2: Fabrica con aprobacion y umbral

**Configuracion**: Preset "Pagar con aprobacion", minimo 30 min

Un operario trabaja hasta las 18:20 (turno hasta 18:00).
- OT Post: 20 min
- Payable: 0 (20 < 30 minimo)
- `OvertimeBelowMinimumThreshold = true`
- Aparece en "Pendientes" con tag "Bajo umbral"
- El supervisor puede aprobarlo como excepcion o rechazarlo

Otro operario trabaja hasta las 19:00.
- OT Post: 60 min
- Payable: 60 min (pasa el minimo)
- Aparece en "Pendientes" con tag "Horas extra"
- El supervisor aprueba, ajusta a 45 min, o rechaza

### Ejemplo 3: Empresa con pago automatico

**Configuracion**: Preset "Pagar automaticamente"

Un empleado trabaja hasta las 18:45.
- OT Post: 45 min
- Se auto-aprueba inmediatamente
- `MinutesOvertimeApproved = 45`
- No aparece en cola de aprobacion
- Se refleja directamente en reportes y costos
