# Especificación UI - Sistema de Turnos y Horarios

## Instrucciones para el Desarrollador Frontend

### Branch
```bash
git checkout -b feature/shift-schedules-system
```

### Backend Branch
El backend ya está implementado en la rama `feature/shift-schedules-system` (ya mergeado a `develop`).

### Base URL
```
Desarrollo: http://localhost:5000/api
Staging: https://api-staging.puntualito.com/api
```

### Autenticación
Todos los endpoints requieren JWT Bearer token en el header:
```
Authorization: Bearer <token>
```

---

## Resumen Ejecutivo

El sistema de turnos permite a los administradores definir plantillas de horarios y asignarlas a grupos o personas. Los empleados pueden ver su horario semanal, y los líderes pueden ver reportes de asistencia con tardanzas y ausencias.

---

## Roles y Permisos

| Rol | Puede Ver | Puede Editar |
|-----|-----------|--------------|
| **TENANT_ADMIN** | Todo | Todo |
| **LEADER** | Horarios de su grupo, Reportes de su grupo | Asignaciones de su grupo |
| **MEMBER** | Solo su propio horario | Nada |

---

## Pantallas a Diseñar

### 1. Gestión de Plantillas de Turno
**Ruta sugerida:** `/admin/shift-templates`
**Rol:** TENANT_ADMIN
**Prioridad:** Alta

#### Descripción
Lista de plantillas de turno predefinidas que se pueden reutilizar (ej: "Turno Mañana", "Turno Tarde", "Turno Noche").

#### Wireframe Conceptual
```
┌─────────────────────────────────────────────────────────────────┐
│  Plantillas de Turno                          [+ Nueva Plantilla]│
├─────────────────────────────────────────────────────────────────┤
│                                                                  │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │ 🟢 Turno Mañana (MORNING)                                │   │
│  │    08:00 - 17:00  |  Tolerancia: 15 min  |  [Editar][❌] │   │
│  └──────────────────────────────────────────────────────────┘   │
│                                                                  │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │ 🔵 Turno Tarde (AFTERNOON)                               │   │
│  │    14:00 - 22:00  |  Tolerancia: 10 min  |  [Editar][❌] │   │
│  └──────────────────────────────────────────────────────────┘   │
│                                                                  │
│  ┌──────────────────────────────────────────────────────────┐   │
│  │ 🟣 Turno Noche (NIGHT)                                   │   │
│  │    22:00 - 06:00  |  Tolerancia: 10 min  |  [Editar][❌] │   │
│  └──────────────────────────────────────────────────────────┘   │
│                                                                  │
└─────────────────────────────────────────────────────────────────┘
```

#### Modal: Crear/Editar Plantilla
```
┌─────────────────────────────────────────────────┐
│  Nueva Plantilla de Turno                    ✕  │
├─────────────────────────────────────────────────┤
│                                                 │
│  Nombre *                                       │
│  ┌─────────────────────────────────────────┐   │
│  │ Turno Mañana                            │   │
│  └─────────────────────────────────────────┘   │
│                                                 │
│  Código *                    Color              │
│  ┌──────────────────┐       ┌────────────┐    │
│  │ MORNING          │       │ 🟢 #4CAF50 │    │
│  └──────────────────┘       └────────────┘    │
│                                                 │
│  Hora Inicio *              Hora Fin *         │
│  ┌──────────────────┐       ┌──────────────┐  │
│  │ 08:00            │       │ 17:00        │  │
│  └──────────────────┘       └──────────────┘  │
│                                                 │
│  Tolerancia Tardanza        Tolerancia Entrada │
│  ┌──────────────────┐       ┌──────────────┐  │
│  │ 15 minutos       │       │ 30 minutos   │  │
│  └──────────────────┘       └──────────────┘  │
│                                                 │
│  ☐ Turno Flexible                              │
│    (Si es flexible, mostrar campo de horas     │
│     mínimas requeridas)                        │
│                                                 │
│  Descripción (opcional)                        │
│  ┌─────────────────────────────────────────┐   │
│  │ Turno estándar de oficina               │   │
│  └─────────────────────────────────────────┘   │
│                                                 │
│              [Cancelar]  [Guardar]             │
└─────────────────────────────────────────────────┘
```

#### Campos del Formulario
| Campo | Tipo | Requerido | Validación |
|-------|------|-----------|------------|
| name | text | Sí | max 200 chars |
| code | text | Sí | max 50 chars, solo letras/números/guiones |
| startTime | time picker | Sí | formato HH:mm |
| endTime | time picker | Sí | formato HH:mm |
| graceMinutesLate | number | No | 0-120, default 10 |
| graceMinutesEarly | number | No | 0-120, default 30 |
| isFlexible | checkbox | No | default false |
| minHoursRequired | number | Condicional | Solo si isFlexible, 1-24 |
| color | color picker | No | hex color |
| description | textarea | No | max 500 chars |

#### API Endpoints
```
GET    /api/shift-templates              → Lista (paginada)
POST   /api/shift-templates              → Crear
PUT    /api/shift-templates/{id}         → Actualizar
DELETE /api/shift-templates/{id}         → Eliminar
```

---

### 2. Asignación de Horarios (Vista Calendario)
**Ruta sugerida:** `/admin/schedules` o `/schedules`
**Rol:** TENANT_ADMIN, LEADER
**Prioridad:** Alta

#### Descripción
Vista de calendario semanal donde se asignan turnos a grupos o personas específicas. Esta es la pantalla MÁS IMPORTANTE y debe ser muy visual e intuitiva.

#### Wireframe Conceptual - Vista por Grupo
```
┌──────────────────────────────────────────────────────────────────────────────┐
│  Asignación de Horarios                                                       │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                               │
│  Ver por: [Grupo ▼]     Grupo: [Ventas ▼]      Semana: [< 20-26 Ene 2026 >]  │
│                                                                               │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                               │
│        │  Lun 20  │  Mar 21  │  Mié 22  │  Jue 23  │  Vie 24  │  Sáb 25  │   │
│  ──────┼──────────┼──────────┼──────────┼──────────┼──────────┼──────────┤   │
│        │          │          │          │          │          │          │   │
│  GRUPO │ 🟢Mañana │ 🟢Mañana │ 🟢Mañana │ 🟢Mañana │ 🟢Mañana │   ---    │   │
│ Ventas │ 08-17    │ 08-17    │ 08-17    │ 08-17    │ 08-17    │          │   │
│        │          │          │          │          │          │          │   │
│  ──────┼──────────┼──────────┼──────────┼──────────┼──────────┼──────────┤   │
│        │          │          │          │          │          │          │   │
│  Juan  │    ↑     │    ↑     │ 🔵Tarde  │    ↑     │    ↑     │   ---    │   │
│  Pérez │ (grupo)  │ (grupo)  │ 14-22    │ (grupo)  │ (grupo)  │          │   │
│        │          │          │ PERSONAL │          │          │          │   │
│  ──────┼──────────┼──────────┼──────────┼──────────┼──────────┼──────────┤   │
│        │          │          │          │          │          │          │   │
│  María │    ↑     │    ↑     │    ↑     │    ↑     │    ↑     │   ---    │   │
│  López │ (grupo)  │ (grupo)  │ (grupo)  │ (grupo)  │ (grupo)  │          │   │
│        │          │          │          │          │          │          │   │
│  ──────┼──────────┼──────────┼──────────┼──────────┼──────────┼──────────┤   │
│        │          │          │          │          │          │          │   │
│  Pedro │    ↑     │    ↑     │    ↑     │    ↑     │    ↑     │ 🟢Mañana │   │
│  García│ (grupo)  │ (grupo)  │ (grupo)  │ (grupo)  │ (grupo)  │ 08-17    │   │
│        │          │          │          │          │          │ PERSONAL │   │
└──────────────────────────────────────────────────────────────────────────────┘

Leyenda:
  ↑ (grupo) = Hereda del horario del grupo
  🟢🔵🟣 = Color del turno
  PERSONAL = Asignación individual (tiene prioridad sobre grupo)
```

#### Interacciones
1. **Click en celda vacía del GRUPO** → Modal para asignar turno al grupo ese día
2. **Click en celda vacía de PERSONA** → Modal para asignar turno personal ese día
3. **Click en turno existente** → Modal para editar/eliminar asignación
4. **Drag & Drop** (opcional) → Arrastrar turno de un día a otro
5. **Botón derecho** → Menú contextual (Copiar, Pegar, Eliminar)

#### Modal: Asignar Turno
```
┌─────────────────────────────────────────────────┐
│  Asignar Turno - Miércoles 22 Ene              ✕│
├─────────────────────────────────────────────────┤
│                                                 │
│  Asignar a:                                     │
│  ○ Grupo completo (Ventas)                      │
│  ● Persona específica: Juan Pérez               │
│                                                 │
│  Plantilla de Turno *                           │
│  ┌─────────────────────────────────────────┐   │
│  │ 🔵 Turno Tarde (14:00 - 22:00)      ▼  │   │
│  └─────────────────────────────────────────┘   │
│                                                 │
│  Vigencia                                       │
│  Desde: [22/01/2026]  Hasta: [Indefinido ▼]    │
│                                                 │
│  Prioridad: [100] (menor = mayor prioridad)    │
│                                                 │
│  ☐ Repetir todos los miércoles                 │
│                                                 │
│              [Cancelar]  [Asignar]             │
└─────────────────────────────────────────────────┘
```

#### Lógica de Prioridad (mostrar en UI)
- **Asignación Personal** siempre gana sobre asignación de grupo
- Si hay múltiples asignaciones, gana la de **menor número de prioridad**
- Mostrar indicador visual cuando hay override personal

#### API Endpoints
```
GET    /api/schedule-assignments                              → Lista con filtros
GET    /api/schedule-assignments/person/{personId}/weekly     → Horario semanal
POST   /api/schedule-assignments                              → Crear asignación
DELETE /api/schedule-assignments/{id}                         → Eliminar
```

---

### 3. Mi Horario (Vista Empleado)
**Ruta sugerida:** `/my-schedule`
**Rol:** MEMBER, LEADER (para ver el propio)
**Prioridad:** Alta

#### Descripción
Vista simple y limpia del horario semanal del empleado autenticado. Solo lectura.

#### Wireframe Conceptual
```
┌──────────────────────────────────────────────────────────────────────────────┐
│  Mi Horario                                          Semana: [< 20-26 Ene >] │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                               │
│  ┌─────────┬─────────┬─────────┬─────────┬─────────┬─────────┬─────────┐    │
│  │   Lun   │   Mar   │   Mié   │   Jue   │   Vie   │   Sáb   │   Dom   │    │
│  │   20    │   21    │   22    │   23    │   24    │   25    │   26    │    │
│  ├─────────┼─────────┼─────────┼─────────┼─────────┼─────────┼─────────┤    │
│  │         │         │         │         │         │         │         │    │
│  │ ┌─────┐ │ ┌─────┐ │ ┌─────┐ │ ┌─────┐ │ ┌─────┐ │         │         │    │
│  │ │🟢   │ │ │🟢   │ │ │🔵   │ │ │🟢   │ │ │🟢   │ │  LIBRE  │  LIBRE  │    │
│  │ │     │ │ │     │ │ │     │ │ │     │ │ │     │ │         │         │    │
│  │ │08:00│ │ │08:00│ │ │14:00│ │ │08:00│ │ │08:00│ │         │         │    │
│  │ │  -  │ │ │  -  │ │ │  -  │ │ │  -  │ │ │  -  │ │         │         │    │
│  │ │17:00│ │ │17:00│ │ │22:00│ │ │17:00│ │ │17:00│ │         │         │    │
│  │ │     │ │ │     │ │ │     │ │ │     │ │ │     │ │         │         │    │
│  │ │Mañana│ │ │Mañana│ │ │Tarde│ │ │Mañana│ │ │Mañana│ │         │         │    │
│  │ └─────┘ │ └─────┘ │ └─────┘ │ └─────┘ │ └─────┘ │         │         │    │
│  │         │         │         │         │         │         │         │    │
│  └─────────┴─────────┴─────────┴─────────┴─────────┴─────────┴─────────┘    │
│                                                                               │
│  Resumen de la Semana:                                                        │
│  • Días laborales: 5                                                          │
│  • Horas programadas: 41 horas                                                │
│  • Tolerancia de entrada: 15 minutos                                          │
│                                                                               │
└──────────────────────────────────────────────────────────────────────────────┘
```

#### Alternativa: Vista Lista (Mobile-Friendly)
```
┌────────────────────────────────────────┐
│  Mi Horario              [< Semana >]  │
├────────────────────────────────────────┤
│                                        │
│  📅 Lunes 20 Enero                     │
│  ┌──────────────────────────────────┐  │
│  │ 🟢 Turno Mañana                  │  │
│  │    08:00 - 17:00 (9 hrs)         │  │
│  │    Tolerancia: 15 min            │  │
│  └──────────────────────────────────┘  │
│                                        │
│  📅 Martes 21 Enero                    │
│  ┌──────────────────────────────────┐  │
│  │ 🟢 Turno Mañana                  │  │
│  │    08:00 - 17:00 (9 hrs)         │  │
│  └──────────────────────────────────┘  │
│                                        │
│  📅 Miércoles 22 Enero                 │
│  ┌──────────────────────────────────┐  │
│  │ 🔵 Turno Tarde                   │  │
│  │    14:00 - 22:00 (8 hrs)         │  │
│  │    ⚠️ Horario especial           │  │
│  └──────────────────────────────────┘  │
│                                        │
│  📅 Sábado 25 Enero                    │
│  ┌──────────────────────────────────┐  │
│  │ 😎 Día Libre                     │  │
│  └──────────────────────────────────┘  │
│                                        │
└────────────────────────────────────────┘
```

#### API Endpoint
```
GET /api/schedule-assignments/person/{personId}/weekly?weekStartDate=2026-01-20
```

#### Respuesta esperada
```json
{
  "personId": "...",
  "personName": "Juan Pérez",
  "weekStart": "2026-01-20",
  "weekEnd": "2026-01-26",
  "days": [
    {
      "dayOfWeek": 1,
      "dayOfWeekName": "Lunes",
      "date": "2026-01-20",
      "hasSchedule": true,
      "shiftName": "Turno Mañana",
      "shiftCode": "MORNING",
      "startTime": "08:00:00",
      "endTime": "17:00:00",
      "color": "#4CAF50",
      "resolutionSource": "GROUP"
    },
    ...
  ]
}
```

---

### 4. Reporte de Asistencia / Dashboard
**Ruta sugerida:** `/reports/attendance` o `/dashboard/attendance`
**Rol:** TENANT_ADMIN, LEADER
**Prioridad:** Media-Alta

#### Descripción
Dashboard con métricas de asistencia: tardanzas, ausencias, puntualidad. Permite filtrar por fechas, grupos, personas.

#### Wireframe Conceptual
```
┌──────────────────────────────────────────────────────────────────────────────┐
│  Reporte de Asistencia                                                        │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                               │
│  Filtros:                                                                     │
│  Desde: [01/01/2026]  Hasta: [26/01/2026]  Grupo: [Todos ▼]  [🔍 Filtrar]   │
│                                                                               │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                               │
│  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐  ┌──────────────┐     │
│  │     85%      │  │     12%      │  │      3%      │  │    +45 hrs   │     │
│  │  ──────────  │  │  ──────────  │  │  ──────────  │  │  ──────────  │     │
│  │  Puntualidad │  │   Tardanzas  │  │   Ausencias  │  │  Horas Extra │     │
│  │     ✅       │  │      ⚠️      │  │      ❌      │  │      ⏰      │     │
│  └──────────────┘  └──────────────┘  └──────────────┘  └──────────────┘     │
│                                                                               │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                               │
│  Detalle por Persona                                           [Exportar CSV]│
│  ┌────────────────────────────────────────────────────────────────────────┐  │
│  │ Persona      │ Grupo   │ Días │ Puntual │ Tarde │ Ausente │ Min.Tarde │  │
│  ├──────────────┼─────────┼──────┼─────────┼───────┼─────────┼───────────┤  │
│  │ Juan Pérez   │ Ventas  │  20  │   18    │   2   │    0    │    45     │  │
│  │ María López  │ Ventas  │  20  │   20    │   0   │    0    │     0     │  │
│  │ Pedro García │ Soporte │  20  │   15    │   3   │    2    │    85     │  │
│  │ Ana Martínez │ Soporte │  20  │   19    │   1   │    0    │    12     │  │
│  └──────────────┴─────────┴──────┴─────────┴───────┴─────────┴───────────┘  │
│                                                                               │
│                                              [1] [2] [3] ... [10]  [Siguiente]│
│                                                                               │
└──────────────────────────────────────────────────────────────────────────────┘
```

#### Vista: Detalle de Persona (expandible o nueva página)
```
┌──────────────────────────────────────────────────────────────────────────────┐
│  ← Volver    Asistencia de Juan Pérez - Enero 2026                           │
├──────────────────────────────────────────────────────────────────────────────┤
│                                                                               │
│  ┌────────────────────────────────────────────────────────────────────────┐  │
│  │ Fecha      │ Turno   │ Esperado │ Entrada │ Salida  │ Estado  │ Notas  │  │
│  ├────────────┼─────────┼──────────┼─────────┼─────────┼─────────┼────────┤  │
│  │ 20/01/2026 │ Mañana  │ 08:00    │ 07:55   │ 17:05   │ ✅      │        │  │
│  │ 21/01/2026 │ Mañana  │ 08:00    │ 08:08   │ 17:00   │ ✅      │ Gracia │  │
│  │ 22/01/2026 │ Tarde   │ 14:00    │ 14:25   │ 22:00   │ ⚠️ +25m │        │  │
│  │ 23/01/2026 │ Mañana  │ 08:00    │ 08:00   │ 18:30   │ ✅ +90m │ Extra  │  │
│  │ 24/01/2026 │ Mañana  │ 08:00    │ --:--   │ --:--   │ ❌      │ Falta  │  │
│  └────────────┴─────────┴──────────┴─────────┴─────────┴─────────┴────────┘  │
│                                                                               │
│  Resumen del Período:                                                         │
│  • Días trabajados: 18/20                                                     │
│  • Puntualidad: 90%                                                           │
│  • Minutos tarde acumulados: 45                                               │
│  • Horas extra: 2.5 hrs                                                       │
│                                                                               │
└──────────────────────────────────────────────────────────────────────────────┘
```

#### Indicadores de Estado
| Estado | Icono | Color | Significado |
|--------|-------|-------|-------------|
| Puntual | ✅ | Verde #4CAF50 | Llegó a tiempo o dentro del período de gracia |
| Tarde | ⚠️ | Naranja #FF9800 | Llegó después del período de gracia |
| Ausente | ❌ | Rojo #F44336 | No marcó entrada teniendo turno asignado |
| Extra | ⏰ | Azul #2196F3 | Trabajó horas extra |
| Justificado | 📝 | Gris #9E9E9E | Ausencia o tardanza justificada |

#### API Endpoints
```
GET /api/attendance-summaries?startDate=2026-01-01&endDate=2026-01-26&groupId=xxx
GET /api/attendance-summaries?personId=xxx&startDate=2026-01-01&endDate=2026-01-31
```

---

## Componentes Reutilizables

### 1. ShiftBadge
Muestra un turno con su color y horario
```
┌─────────────────┐
│ 🟢 Mañana       │
│ 08:00 - 17:00   │
└─────────────────┘
```

### 2. WeekNavigator
Selector de semana con flechas
```
[<]  20 - 26 Enero 2026  [>]
```

### 3. AttendanceStatusChip
Chip de estado de asistencia
```
[✅ Puntual]  [⚠️ Tarde +15m]  [❌ Ausente]
```

### 4. ShiftSelector
Dropdown para seleccionar plantilla de turno
```
┌─────────────────────────────────┐
│ Seleccionar turno...         ▼  │
├─────────────────────────────────┤
│ 🟢 Turno Mañana (08:00-17:00)  │
│ 🔵 Turno Tarde (14:00-22:00)   │
│ 🟣 Turno Noche (22:00-06:00)   │
└─────────────────────────────────┘
```

---

## Flujos de Usuario

### Flujo 1: Admin configura horario de un grupo

```
1. Admin va a /admin/schedules
2. Selecciona el grupo "Ventas"
3. Ve la semana actual vacía
4. Click en la celda de la fila "GRUPO" para el Lunes
5. Se abre modal de asignación
6. Selecciona "Turno Mañana"
7. Marca "Repetir todos los lunes"
8. Click en "Asignar"
9. El turno aparece en todos los lunes
10. Repite para Mar, Mié, Jue, Vie
11. El grupo tiene horario semanal configurado
```

### Flujo 2: Admin asigna horario especial a una persona

```
1. Admin ve que Juan necesita turno tarde el miércoles
2. Click en la celda de Juan en el miércoles
3. Se abre modal, por defecto marca "Persona específica"
4. Selecciona "Turno Tarde"
5. Deja "Hasta: Indefinido" o pone fecha específica
6. Click en "Asignar"
7. El miércoles de Juan ahora muestra "Tarde" en lugar de "Mañana"
8. Se indica visualmente que es asignación personal
```

### Flujo 3: Empleado revisa su horario

```
1. Empleado abre la app
2. Ve widget/card de "Próximo turno: Hoy 08:00 - 17:00"
3. Click para ver horario completo
4. Ve su semana con turnos asignados
5. Nota que el miércoles tiene turno diferente
6. Puede navegar a semanas futuras para planificar
```

### Flujo 4: Líder revisa tardanzas de su equipo

```
1. Líder va a /reports/attendance
2. Por defecto ve datos de su grupo
3. Ve que Pedro tiene 3 tardanzas este mes
4. Click en Pedro para ver detalle
5. Ve las fechas exactas y minutos de tardanza
6. Puede exportar a CSV para RR.HH.
```

---

## Consideraciones Técnicas para Frontend

### Estados de Carga
- Mostrar skeleton loaders en calendario mientras carga
- Cache local de horarios para navegación rápida entre semanas

### Responsive Design
- Desktop: Vista calendario completa
- Tablet: Calendario comprimido o scroll horizontal
- Mobile: Vista lista (un día a la vez)

### Colores de Turnos
- Permitir cualquier color hex en plantillas
- Asegurar contraste para legibilidad
- Default colors: Verde, Azul, Morado, Naranja

### Zona Horaria
- Mostrar horarios en zona horaria local del usuario
- Los tiempos se guardan como TimeOnly (sin zona)

### Permisos en UI
```javascript
// Lógica de permisos sugerida
const canEditSchedules = user.role === 'TENANT_ADMIN' ||
                         (user.role === 'LEADER' && group.leaderId === user.id);

const canViewGroupReport = user.role === 'TENANT_ADMIN' ||
                           (user.role === 'LEADER' && group.leaderId === user.id);

const canViewOwnSchedule = true; // Todos pueden ver su horario
```

---

## Resumen de Pantallas

| # | Pantalla | Ruta | Roles | Prioridad |
|---|----------|------|-------|-----------|
| 1 | Plantillas de Turno | /admin/shift-templates | TENANT_ADMIN | Alta |
| 2 | Asignación de Horarios | /admin/schedules | TENANT_ADMIN, LEADER | Alta |
| 3 | Mi Horario | /my-schedule | Todos | Alta |
| 4 | Reporte de Asistencia | /reports/attendance | TENANT_ADMIN, LEADER | Media-Alta |

---

## Librería de Calendario Recomendada

Para React/Next.js:
- **FullCalendar** - Muy completo, soporta drag & drop
- **react-big-calendar** - Más ligero, fácil de personalizar
- **@schedule-x/react** - Moderno, buen soporte TypeScript

Para Vue:
- **vue-cal** - Ligero y personalizable
- **FullCalendar Vue** - Mismo que React

---

## Preguntas para el Diseñador

1. ¿Prefieren un calendario tipo Google Calendar o una grilla más simple?
2. ¿El drag & drop es necesario o click-to-assign es suficiente?
3. ¿Necesitan vista mensual además de semanal?
4. ¿Los colores de turno deben ser fijos o configurables por el admin?
5. ¿Exportación a PDF además de CSV?

---

## API Reference Completa

### Shift Templates (Plantillas de Turno)

#### GET /api/shift-templates
Lista todas las plantillas de turno del tenant.

**Query Params:**
| Param | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| pageNumber | int | 1 | Página actual |
| pageSize | int | 10 | Items por página |

**Response 200:**
```json
{
  "items": [
    {
      "shiftTemplateId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "name": "Turno Mañana",
      "code": "MORNING",
      "startTime": "08:00:00",
      "endTime": "17:00:00",
      "graceMinutesLate": 15,
      "graceMinutesEarly": 30,
      "isFlexible": false,
      "minHoursRequired": null,
      "color": "#4CAF50",
      "description": "Turno estándar de oficina",
      "isActive": true
    }
  ],
  "pageNumber": 1,
  "totalPages": 1,
  "totalCount": 3,
  "hasPreviousPage": false,
  "hasNextPage": false
}
```

#### GET /api/shift-templates/{id}
Obtiene una plantilla por ID.

**Response 200:**
```json
{
  "shiftTemplateId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "name": "Turno Mañana",
  "code": "MORNING",
  "startTime": "08:00:00",
  "endTime": "17:00:00",
  "graceMinutesLate": 15,
  "graceMinutesEarly": 30,
  "isFlexible": false,
  "minHoursRequired": null,
  "color": "#4CAF50",
  "description": "Turno estándar de oficina",
  "isActive": true
}
```

#### POST /api/shift-templates
Crea una nueva plantilla de turno.

**Request Body:**
```json
{
  "name": "Turno Tarde",
  "code": "AFTERNOON",
  "startTime": "14:00:00",
  "endTime": "22:00:00",
  "graceMinutesLate": 10,
  "graceMinutesEarly": 30,
  "isFlexible": false,
  "minHoursRequired": null,
  "color": "#2196F3",
  "description": "Turno de tarde"
}
```

**Response 200:**
```json
{
  "shiftTemplateId": "7fa85f64-5717-4562-b3fc-2c963f66afa6"
}
```

**Response 400 (Validación):**
```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "Name": ["El nombre de la plantilla de turno es requerido"],
    "Code": ["El código solo puede contener letras, números, guiones y guiones bajos"]
  }
}
```

#### PUT /api/shift-templates/{id}
Actualiza una plantilla existente.

**Request Body:**
```json
{
  "shiftTemplateId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "name": "Turno Mañana Actualizado",
  "code": "MORNING",
  "startTime": "08:30:00",
  "endTime": "17:30:00",
  "graceMinutesLate": 15,
  "graceMinutesEarly": 30,
  "isFlexible": false,
  "isActive": true,
  "color": "#4CAF50",
  "description": "Turno actualizado"
}
```

**Response 204:** No content (éxito)

#### DELETE /api/shift-templates/{id}
Elimina (soft delete) una plantilla.

**Response 204:** No content (éxito)

---

### Schedule Assignments (Asignaciones de Horario)

#### GET /api/schedule-assignments
Lista asignaciones con filtros.

**Query Params:**
| Param | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| pageNumber | int | 1 | Página actual |
| pageSize | int | 10 | Items por página |
| groupId | Guid? | null | Filtrar por grupo |
| personId | Guid? | null | Filtrar por persona |
| dayOfWeek | int? | null | Filtrar por día (1=Lun, 7=Dom) |

**Response 200:**
```json
{
  "items": [
    {
      "scheduleAssignmentId": "8fa85f64-5717-4562-b3fc-2c963f66afa6",
      "shiftTemplateId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "shiftName": "Turno Mañana",
      "shiftCode": "MORNING",
      "groupId": "1fa85f64-5717-4562-b3fc-2c963f66afa6",
      "groupName": "Ventas",
      "personId": null,
      "personName": null,
      "dayOfWeek": 1,
      "dayOfWeekName": "Lunes",
      "effectiveFrom": "2026-01-01",
      "effectiveTo": null,
      "priority": 100,
      "isActive": true
    }
  ],
  "pageNumber": 1,
  "totalPages": 1,
  "totalCount": 5,
  "hasPreviousPage": false,
  "hasNextPage": false
}
```

#### GET /api/schedule-assignments/person/{personId}/weekly
**⭐ ENDPOINT PRINCIPAL PARA "MI HORARIO"**

Obtiene el horario semanal resuelto de una persona.

**Query Params:**
| Param | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| weekStartDate | DateOnly? | Lunes actual | Fecha de inicio de semana |

**Response 200:**
```json
{
  "isSuccess": true,
  "personId": "5fa85f64-5717-4562-b3fc-2c963f66afa6",
  "personName": "Juan Pérez",
  "weekStart": "2026-01-20",
  "weekEnd": "2026-01-26",
  "days": [
    {
      "dayOfWeek": 1,
      "dayOfWeekName": "Lunes",
      "date": "2026-01-20",
      "hasSchedule": true,
      "shiftTemplateId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "shiftName": "Turno Mañana",
      "shiftCode": "MORNING",
      "startTime": "08:00:00",
      "endTime": "17:00:00",
      "color": "#4CAF50",
      "graceMinutesLate": 15,
      "resolutionSource": "GROUP"
    },
    {
      "dayOfWeek": 2,
      "dayOfWeekName": "Martes",
      "date": "2026-01-21",
      "hasSchedule": true,
      "shiftTemplateId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "shiftName": "Turno Mañana",
      "shiftCode": "MORNING",
      "startTime": "08:00:00",
      "endTime": "17:00:00",
      "color": "#4CAF50",
      "graceMinutesLate": 15,
      "resolutionSource": "GROUP"
    },
    {
      "dayOfWeek": 3,
      "dayOfWeekName": "Miércoles",
      "date": "2026-01-22",
      "hasSchedule": true,
      "shiftTemplateId": "7fa85f64-5717-4562-b3fc-2c963f66afa6",
      "shiftName": "Turno Tarde",
      "shiftCode": "AFTERNOON",
      "startTime": "14:00:00",
      "endTime": "22:00:00",
      "color": "#2196F3",
      "graceMinutesLate": 10,
      "resolutionSource": "PERSON"
    },
    {
      "dayOfWeek": 6,
      "dayOfWeekName": "Sábado",
      "date": "2026-01-25",
      "hasSchedule": false,
      "shiftTemplateId": null,
      "shiftName": null,
      "shiftCode": null,
      "startTime": null,
      "endTime": null,
      "color": null,
      "graceMinutesLate": null,
      "resolutionSource": "NONE"
    },
    {
      "dayOfWeek": 7,
      "dayOfWeekName": "Domingo",
      "date": "2026-01-26",
      "hasSchedule": false,
      "shiftTemplateId": null,
      "shiftName": null,
      "shiftCode": null,
      "startTime": null,
      "endTime": null,
      "color": null,
      "graceMinutesLate": null,
      "resolutionSource": "NONE"
    }
  ]
}
```

**Nota sobre `resolutionSource`:**
- `"GROUP"` = Horario heredado del grupo
- `"PERSON"` = Horario asignado específicamente a la persona (override)
- `"NONE"` = No tiene horario asignado

#### POST /api/schedule-assignments
Crea una nueva asignación de horario.

**Request Body (asignar a grupo):**
```json
{
  "shiftTemplateId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "groupId": "1fa85f64-5717-4562-b3fc-2c963f66afa6",
  "personId": null,
  "dayOfWeek": 1,
  "effectiveFrom": "2026-01-01",
  "effectiveTo": null,
  "priority": 100
}
```

**Request Body (asignar a persona):**
```json
{
  "shiftTemplateId": "7fa85f64-5717-4562-b3fc-2c963f66afa6",
  "groupId": null,
  "personId": "5fa85f64-5717-4562-b3fc-2c963f66afa6",
  "dayOfWeek": 3,
  "effectiveFrom": "2026-01-22",
  "effectiveTo": "2026-03-31",
  "priority": 50
}
```

**Response 200:**
```json
{
  "scheduleAssignmentId": "9fa85f64-5717-4562-b3fc-2c963f66afa6"
}
```

**Response 400 (Validación):**
```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": {
    "GroupId/PersonId": ["Debe especificar GroupId O PersonId, pero no ambos ni ninguno"]
  }
}
```

#### DELETE /api/schedule-assignments/{id}
Elimina una asignación.

**Response 204:** No content (éxito)

---

### Attendance Summaries (Resúmenes de Asistencia)

#### GET /api/attendance-summaries
**⭐ ENDPOINT PRINCIPAL PARA REPORTES**

Lista resúmenes de asistencia con filtros.

**Query Params:**
| Param | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| pageNumber | int | 1 | Página actual |
| pageSize | int | 10 | Items por página |
| groupId | Guid? | null | Filtrar por grupo |
| personId | Guid? | null | Filtrar por persona |
| startDate | DateOnly? | null | Fecha desde |
| endDate | DateOnly? | null | Fecha hasta |
| wasLate | bool? | null | Solo tardanzas |
| wasAbsent | bool? | null | Solo ausencias |

**Ejemplo: Obtener tardanzas de enero**
```
GET /api/attendance-summaries?startDate=2026-01-01&endDate=2026-01-31&wasLate=true
```

**Response 200:**
```json
{
  "items": [
    {
      "dailyAttendanceSummaryId": "afa85f64-5717-4562-b3fc-2c963f66afa6",
      "tenantId": "bfa85f64-5717-4562-b3fc-2c963f66afa6",
      "personId": "5fa85f64-5717-4562-b3fc-2c963f66afa6",
      "personName": "Juan Pérez",
      "workDate": "2026-01-22",
      "isScheduledToWork": true,
      "shiftName": "Turno Tarde",
      "expectedStartTime": "14:00:00",
      "expectedEndTime": "22:00:00",
      "actualStartTime": "14:25:00",
      "actualEndTime": "22:00:00",
      "minutesWorked": 455,
      "minutesLate": 25,
      "minutesEarly": 0,
      "minutesOvertime": 0,
      "wasAbsent": false,
      "wasOnTime": false,
      "wasLate": true,
      "wasExcused": false,
      "resolutionSource": "PERSON"
    }
  ],
  "pageNumber": 1,
  "totalPages": 1,
  "totalCount": 1,
  "hasPreviousPage": false,
  "hasNextPage": false
}
```

#### POST /api/attendance-summaries/generate
Genera resúmenes para una fecha (uso administrativo).

**Query Params:**
| Param | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| date | DateOnly? | Hoy | Fecha a generar |

**Response 200:**
```json
{
  "success": true,
  "message": "Se generaron 15 resúmenes de asistencia para 2026-01-26",
  "count": 15,
  "date": "2026-01-26"
}
```

#### POST /api/attendance-summaries/{personId}/recalculate
Recalcula el resumen de una persona para una fecha.

**Query Params:**
| Param | Tipo | Default | Descripción |
|-------|------|---------|-------------|
| date | DateOnly? | Hoy | Fecha a recalcular |

**Response 200:**
```json
{
  "success": true,
  "message": "Resumen recalculado exitosamente",
  "summary": {
    "dailyAttendanceSummaryId": "afa85f64-5717-4562-b3fc-2c963f66afa6",
    "personId": "5fa85f64-5717-4562-b3fc-2c963f66afa6",
    "workDate": "2026-01-26",
    "isScheduledToWork": true,
    "expectedStartTime": "08:00:00",
    "expectedEndTime": "17:00:00",
    "actualStartTime": "08:05:00",
    "actualEndTime": null,
    "minutesWorked": 240,
    "minutesLate": 0,
    "wasAbsent": false,
    "wasOnTime": true,
    "wasLate": false,
    "resolutionSource": "GROUP"
  }
}
```

---

## Ejemplos de Integración Frontend

### React/TypeScript - Hook para Mi Horario

```typescript
// hooks/useMySchedule.ts
import { useQuery } from '@tanstack/react-query';
import { api } from '@/lib/api';

interface DaySchedule {
  dayOfWeek: number;
  dayOfWeekName: string;
  date: string;
  hasSchedule: boolean;
  shiftName: string | null;
  shiftCode: string | null;
  startTime: string | null;
  endTime: string | null;
  color: string | null;
  resolutionSource: 'GROUP' | 'PERSON' | 'NONE';
}

interface WeeklySchedule {
  personId: string;
  personName: string;
  weekStart: string;
  weekEnd: string;
  days: DaySchedule[];
}

export function useMySchedule(personId: string, weekStartDate?: string) {
  return useQuery<WeeklySchedule>({
    queryKey: ['my-schedule', personId, weekStartDate],
    queryFn: async () => {
      const params = weekStartDate ? `?weekStartDate=${weekStartDate}` : '';
      const response = await api.get(
        `/schedule-assignments/person/${personId}/weekly${params}`
      );
      return response.data;
    },
  });
}
```

### React - Componente de Calendario Semanal

```tsx
// components/WeeklySchedule.tsx
import { useMySchedule } from '@/hooks/useMySchedule';

export function WeeklySchedule({ personId }: { personId: string }) {
  const { data, isLoading } = useMySchedule(personId);

  if (isLoading) return <ScheduleSkeleton />;

  return (
    <div className="grid grid-cols-7 gap-2">
      {data?.days.map((day) => (
        <div
          key={day.date}
          className="p-4 rounded-lg border"
          style={{ borderLeftColor: day.color || '#ccc', borderLeftWidth: 4 }}
        >
          <div className="text-sm text-gray-500">{day.dayOfWeekName}</div>
          <div className="text-lg font-semibold">
            {new Date(day.date).getDate()}
          </div>

          {day.hasSchedule ? (
            <>
              <div className="mt-2 font-medium">{day.shiftName}</div>
              <div className="text-sm">
                {day.startTime?.slice(0, 5)} - {day.endTime?.slice(0, 5)}
              </div>
              {day.resolutionSource === 'PERSON' && (
                <span className="text-xs bg-blue-100 text-blue-800 px-1 rounded">
                  Personal
                </span>
              )}
            </>
          ) : (
            <div className="mt-2 text-gray-400">Libre</div>
          )}
        </div>
      ))}
    </div>
  );
}
```

### Tipos TypeScript

```typescript
// types/schedule.ts

export interface ShiftTemplate {
  shiftTemplateId: string;
  name: string;
  code: string;
  startTime: string; // "HH:mm:ss"
  endTime: string;
  graceMinutesLate: number;
  graceMinutesEarly: number;
  isFlexible: boolean;
  minHoursRequired: number | null;
  color: string | null;
  description: string | null;
  isActive: boolean;
}

export interface CreateShiftTemplateRequest {
  name: string;
  code: string;
  startTime: string;
  endTime: string;
  graceMinutesLate?: number;
  graceMinutesEarly?: number;
  isFlexible?: boolean;
  minHoursRequired?: number | null;
  color?: string | null;
  description?: string | null;
}

export interface ScheduleAssignment {
  scheduleAssignmentId: string;
  shiftTemplateId: string;
  shiftName: string;
  groupId: string | null;
  groupName: string | null;
  personId: string | null;
  personName: string | null;
  dayOfWeek: number; // 1-7
  dayOfWeekName: string;
  effectiveFrom: string; // "YYYY-MM-DD"
  effectiveTo: string | null;
  priority: number;
  isActive: boolean;
}

export interface CreateScheduleAssignmentRequest {
  shiftTemplateId: string;
  groupId?: string | null;
  personId?: string | null;
  dayOfWeek: number;
  effectiveFrom: string;
  effectiveTo?: string | null;
  priority?: number;
}

export interface AttendanceSummary {
  dailyAttendanceSummaryId: string;
  personId: string;
  personName: string;
  workDate: string;
  isScheduledToWork: boolean;
  shiftName: string | null;
  expectedStartTime: string | null;
  expectedEndTime: string | null;
  actualStartTime: string | null;
  actualEndTime: string | null;
  minutesWorked: number;
  minutesLate: number;
  minutesEarly: number;
  minutesOvertime: number;
  wasAbsent: boolean;
  wasOnTime: boolean;
  wasLate: boolean;
  wasExcused: boolean;
  resolutionSource: 'GROUP' | 'PERSON' | 'NONE';
}

// Enum para días de la semana
export enum WorkDayOfWeek {
  Monday = 1,
  Tuesday = 2,
  Wednesday = 3,
  Thursday = 4,
  Friday = 5,
  Saturday = 6,
  Sunday = 7,
}
```

---

## Checklist de Implementación Frontend

### Fase 1: Setup
- [ ] Crear rama `feature/shift-schedules-system`
- [ ] Agregar tipos TypeScript
- [ ] Crear hooks/servicios para API

### Fase 2: Plantillas de Turno (Admin)
- [ ] Página lista de plantillas
- [ ] Modal crear plantilla
- [ ] Modal editar plantilla
- [ ] Confirmar eliminar plantilla
- [ ] Color picker para turnos

### Fase 3: Mi Horario (Empleado)
- [ ] Componente calendario semanal
- [ ] Navegación entre semanas
- [ ] Vista responsive (lista en mobile)
- [ ] Indicador de turno personal vs grupo

### Fase 4: Asignación de Horarios (Admin/Leader)
- [ ] Vista calendario con grupos/personas
- [ ] Modal asignar turno a grupo
- [ ] Modal asignar turno a persona
- [ ] Indicador visual de override personal
- [ ] Eliminar asignación

### Fase 5: Reportes (Admin/Leader)
- [ ] Dashboard con métricas
- [ ] Filtros por fecha/grupo/persona
- [ ] Tabla de detalle por persona
- [ ] Vista detalle individual
- [ ] Exportar a CSV

### Fase 6: Testing & Polish
- [ ] Tests de componentes
- [ ] Tests de integración
- [ ] Loading states
- [ ] Error handling
- [ ] Responsive design
