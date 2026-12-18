# PUNTUALITO - Resumen Completo de Features

## Sistema

Plataforma SaaS multi-tenant de gestión de asistencia, turnos y costos laborales. Arquitectura Clean Architecture (.NET 8 backend + React/Vite frontend + Flutter mobile), desplegada en Azure. App móvil offline-first con reconocimiento facial on-device (ML Kit + TensorFlow Lite), geofencing, y autenticación biométrica.

---

## ROLES Y JERARQUÍA

| Rol | Nivel | Alcance | Quién lo crea |
|-----|-------|---------|---------------|
| **SUPER_ADMIN** | 1 | Global (todo el sistema) | Sistema (seed) |
| **ADMIN** | 5 | Tenant (toda la organización) | SUPER_ADMIN |
| **DIRECTOR** | 10 | Tenant (opera sobre su grupo) | SUPER_ADMIN, ADMIN |
| **LEADER** | 20 | Grupo | SUPER_ADMIN, ADMIN, DIRECTOR |
| **WORKER** | 30 | Solo él mismo | Cualquier rol superior |

---

## SUPER_ADMIN

### Dashboard
- Total de tenants activos/inactivos
- Asistencias de hoy en toda la plataforma
- Gráfico de tendencia de asistencia (últimos 30 días)
- Top tenants por actividad

### Gestión de Tenants (Clientes)
- CRUD completo de organizaciones
- Configurar por tenant:
  - **Info básica**: nombre, código, email, teléfono, industria
  - **Límites**: máx. usuarios, máx. personas
  - **Biometría**: habilitar/deshabilitar, umbral de confianza
  - **Geolocalización**: habilitar/deshabilitar, radio de validación
  - **Modos de asistencia**: habilitar/configurar modos por tenant
- Reset de password del admin del tenant

### Auditoría
- Logs de toda la plataforma
- Filtros: fecha, tenant, usuario, acción, tipo de entidad
- Detalle de cada log (request/response, IP, user agent)

### Permisos
`tenants:manage`, `users:manage`, `groups:create`, `reports:view` (todo a nivel Global)

---

## ADMIN (Tenant)

### Dashboard
- Grupos activos, personas registradas, asistencias de hoy
- Gráfico de distribución de asistencia (pie chart)
- Top grupos por rendimiento
- Aprobaciones pendientes
- Accesos rápidos (crear grupo, crear persona, ver reportes)

### Gestión de Grupos
- CRUD de grupos dentro del tenant
- Asignar Director y Líder a cada grupo
- Tipo de grupo configurable
- Soporte para jerarquía (grupo padre)
- **Ubicaciones/Geofencing**: múltiples ubicaciones por grupo, mapa con picker de coordenadas, radio de geofence
- Ver roster de personas del grupo
- Ver asistencias recientes del grupo
- Reset password del director

### Gestión de Personas
- CRUD completo de personas
- Datos personales: nombre, documento, email, teléfono, número de empleado
- Datos laborales: grupo, puesto, departamento, centro de costo, tipo de empleo (full-time/part-time/contractor), fecha inicio/fin
- Roles: asignar uno o más roles, prioridad
- Categoría de empleado (Jr, SSr, Sr, Lead, Estrella)
- Foto de perfil y enrolamiento biométrico
- Credenciales: habilitar/deshabilitar login, username, password
- Acceso móvil: habilitar/deshabilitar
- Puede marcar asistencia propia: toggle
- **Perfil de persona** (4 tabs):
  - Info: datos completos
  - Horarios: grilla semanal con turnos asignados
  - Asistencias: historial con filtros (30/60/90 días)
  - Acceso: credenciales, permisos, roles, estado biométrico

### Categorías de Empleados
- CRUD de categorías (nombre, código, descripción, nivel, color)
- Cada persona se asigna a una categoría
- Las categorías se usan para resolución de tarifas

### Gestión de Asistencias (2 tabs)
- **Historial**: tabla con filtros (grupo, persona, fecha, estado, geo, biometría), estadísticas del día (total, a tiempo, tarde, ausente)
- **Estados en tiempo real**: vista de estado actual de cada persona (IN/OUT/BREAK/OVERTIME), filtrable por grupo y estado, muestra último check-in/check-out, minutos trabajados, sesiones del día
- **Aprobaciones pendientes**: asistencias fuera de horario que requieren aprobación, selección individual o masiva, aprobar/rechazar con notas

### Reportes (3 tabs)
- **Resumen**: estadísticas generales, tendencia día a día, desglose por grupo
- **Por Grupo**: seleccionar grupo + rango de fechas (máx 3 meses), cards de métricas (asistencia %, presentismo, personas, ausencias), **Matriz de Asistencia** (grilla persona×día con símbolos: ✓ completo, E solo entrada, S solo salida, ✗ ausente, - no programado; tooltips con detalle de horarios; tasa por persona con color semáforo)
- **Costos Laborales**: seleccionar grupo + fechas, muestra costo total, personas, horas totales, tabla simplificada (Persona, Horas, Días, Costo), totales por moneda, exportar CSV

### Turnos (2 tabs)
- **Plantillas de turno**: CRUD (nombre, código, hora inicio/fin, minutos de break, gracia para tardanza/temprano, flexible, color)
- **Asignaciones de horario**: vista calendario, asignar turnos a personas o grupos, por día de la semana, con fechas de vigencia, prioridad

### Tarifas por Hora
- CRUD de tarifas con alcance: Tenant, Grupo, Categoría, Persona
- Tipos: Regular, Horas Extra, Fin de Semana, Feriado
- Moneda configurable (ARS, USD, EUR, BRL, CLP, MXN, UYU)
- Fechas de vigencia
- Panel de reporte de earnings

### Permisos
`users:create/view`, `groups:create/view`, `reports:view`, `attendance:view`, `persons:create/edit/delete/view/import` (todo a nivel Tenant)

---

## DIRECTOR

### Dashboard
- Nombre del grupo asignado
- Resumen de hoy: presentes, ausentes, tardanzas, porcentajes
- Asistencias recientes del grupo
- Aprobaciones pendientes
- Accesos rápidos (crear persona, ver reportes)

### Gestión de Personas (de su grupo)
- Mismas capacidades que Admin pero filtrado a su grupo
- Crear, editar, ver personas de su grupo
- **NO puede eliminar personas** (diferencia con Admin)
- Gestionar credenciales, reset password
- Ver perfil completo (4 tabs)

### Asistencias (de su grupo)
- Historial filtrado a su grupo
- Aprobar/rechazar asistencias pendientes (individual y masivo)

### Reportes (2 tabs)
- **Hoy**: resumen del día, métricas, tabla de asistencias recientes
- **Métricas**: estadísticas semanales, tendencias, indicadores de rendimiento, gráficos

### Horarios
- Ver/gestionar horarios de su grupo
- Interfaz calendario
- Asignar turnos a personas del grupo

### Permisos
`users:create/view`, `groups:create/view`, `reports:view`, `attendance:view`, `persons:create/edit/view/import` (Tenant scope, filtrado a su grupo en la práctica)

---

## LEADER

### Capacidades backend
- Liderar su grupo (`groups:lead`)
- Supervisar asistencias del grupo (`attendance:supervise`)
- Ver asistencias del grupo (`attendance:view`)
- Marcar su propia asistencia (`attendance:mark`)
- Crear, editar, ver personas de su grupo (`persons:create/edit/view`)
- Marcar asistencia de otros - supervisor-assisted (`attendance:mark_others`)

### App Móvil — Modo SUPERVISOR_ASSISTED
- **Dashboard de grupo**: listado de trabajadores del grupo con búsqueda por nombre/documento, estadísticas (pendientes, total, activos, con foto), controles de sincronización
- **Marcación de asistencia por reconocimiento facial (1:N)**: cámara en tiempo real con detección facial (ML Kit), generación de embeddings (TensorFlow Lite), matching contra todos los embeddings del grupo, overlay de rectángulo facial con confianza, ventana de confirmación de 2 segundos para estabilidad, diálogo de éxito con nombre del trabajador reconocido
- **Selector de tipo de marcación**: elegir CHECK_IN o CHECK_OUT antes de marcar
- **Sincronización de grupo**: descarga paginada (20 por página) de miembros del grupo, carga de fotos, generación local de embeddings faciales, almacenamiento en SQLite, estadísticas de sync (procesados/generados/fallidos)
- **Perfil de trabajador**: ver historial de asistencia individual, filtros por fecha y tipo, descarga de registros
- **Marcación propia**: el líder puede marcar su propia asistencia (modo self-service) además de la de su grupo
- **Historial de marcaciones del supervisor**: registros pendientes y sincronizados (últimos 30 días), agrupados por fecha

### Permisos
Scope de Grupo

---

## WORKER

### Capacidades backend
- Marcar su propia asistencia (`attendance:mark`) - check-in/check-out
- Ver su propio horario semanal (`/mi-horario`)
- Ver su historial de asistencias

### App Móvil — Modo SELF_SERVICE
- **Pantalla de entrada/salida**: botones de Check-in y Check-out, reloj en tiempo real, banner con turno del día, indicador de sincronización de registros pendientes, notificaciones de aprobación
- **Autenticación para marcar** (3 métodos configurables):
  - **Huella dactilar**: sensor biométrico del dispositivo vía LocalAuthentication
  - **PIN**: código de 6 dígitos verificado localmente
  - **Reconocimiento facial (1:1)**: cámara con detección facial, matching contra embedding propio, confirmación de 2 segundos
- **Historial de asistencias**: lista paginada agrupada por fecha, filtros por tipo (CHECK_IN/CHECK_OUT/ALL) y rango de fechas, indicadores de estado de sync, detalle de ubicación (coordenadas toggle), pull-to-refresh
- **Horario semanal**: vista de 7 días con turnos asignados, nombre de turno, horarios, color, fuente (individual vs grupo)
- **Configuración**: cambio de contraseña, selección de método de autenticación preferido

### Permisos
Solo `attendance:mark` a nivel Self

---

## FEATURES COMPARTIDAS (todos los roles autenticados)

### Mi Horario (`/mi-horario`)
- Vista semanal personal
- Navegador de semanas
- Grilla de 7 días con turnos asignados (nombre, hora, fuente: individual vs grupo)
- Color por turno

### Login
- **Web**: Email/username + password
- **Móvil**: Email/password + device ID tracking, login offline como fallback (credenciales cacheadas), checkbox "Recordarme", password hasheado con salt del dispositivo
- JWT token con claims (PersonaId, TenantId, Roles)
- Validación de credenciales
- Carga de configuración del tenant al login (umbrales biométricos, ubicación, modos)
- Carga de asignaciones de horario al login

### Tour interactivo (web)
- Se activa en primer login
- Pasos específicos por rol explicando cada sección

---

## SISTEMA DE ASISTENCIA

### Tipos de marcación
- CheckIn (entrada)
- CheckOut (salida)
- BreakStart (inicio de break)
- BreakEnd (fin de break)

### Máquina de estados
```
OUT → IN (CheckIn)
IN → BREAK (BreakStart)
BREAK → IN (BreakEnd)
IN → OUT (CheckOut)
```

### Validaciones
- **Geolocalización**: valida que esté dentro del radio del geofence del grupo
- **Biometría**: verifica confianza de huella/rostro vs umbral del tenant
- **Secuencia de estados**: no permite transiciones inválidas
- **Horario**: si marca fuera de turno asignado → requiere aprobación

### Flujo de aprobación
```
Marca → Si dentro de horario → Synced (auto-aprobado)
      → Si fuera de horario → PendingApproval → Director aprueba/rechaza
```

### Resumen diario (DailyAttendanceSummary)
- Hora real de entrada/salida vs esperada
- Minutos trabajados (descontando break del turno)
- Minutos tarde (después de gracia)
- Minutos temprano
- Minutos overtime (después de hora de salida)
- Flags: ausente, a tiempo, tarde, excusado

---

## SISTEMA DE TURNOS Y HORARIOS

### Plantillas de turno
Nombre, hora inicio/fin, gracia para tarde/temprano, minutos de break, flexible, color.

### Asignaciones
Por persona o por grupo, día de la semana, fechas de vigencia, prioridad.

### Resolución de horario (por día)
1. Asignación individual (máxima prioridad)
2. Asignación de grupo
3. Sin asignación → no programado

---

## SISTEMA DE TARIFAS Y COSTOS

### Resolución de tarifa (por persona, por día)
1. Tarifa individual → 2. Tarifa de categoría → 3. Tarifa de grupo → 4. Tarifa default del tenant

### Tipos de tarifa
Regular, Overtime (default 1.5x si no configurada), Weekend, Holiday.

### Cálculo
`Costo = Σ(minutos_diarios / 60 × tarifa_hora)` para regulares + overtime.

### Multi-moneda
ARS, USD, EUR, BRL, CLP, MXN, UYU.

---

## SISTEMA MULTI-TENANT

- Aislamiento por TenantId en todas las tablas
- Tenant extraído del JWT token
- Cada tenant configura: biometría, geolocalización, modos de asistencia, timezone
- SUPER_ADMIN ve todos los tenants, el resto solo ve su tenant

---

## MATRIZ DE PERMISOS

```
┌──────────────┬──────────────────────────────────────────────────────────────┐
│ SUPER_ADMIN  │ tenants:manage (Global)       users:manage (Global)         │
│ (Level 1)    │ groups:create (Global)        reports:view (Global)         │
│ Scope: Global│ Capabilities: ALL, SYSTEM_ADMIN, MANAGE_TENANTS            │
├──────────────┼──────────────────────────────────────────────────────────────┤
│ ADMIN        │ users:create/view (Tenant)    groups:create/view (Tenant)   │
│ (Level 5)    │ reports:view (Tenant)         attendance:view (Tenant)      │
│ Scope:Tenant │ persons:create/edit/delete/view/import (Tenant)             │
│              │ Capabilities: ALL, MANAGE_TENANT                            │
├──────────────┼──────────────────────────────────────────────────────────────┤
│ DIRECTOR     │ users:create/view (Tenant)    groups:create/view (Tenant)   │
│ (Level 10)   │ reports:view (Tenant)         attendance:view (Tenant)      │
│ Scope:Tenant │ persons:create/edit/view/import (Tenant)                    │
│              │ SIN persons:delete                                          │
├──────────────┼──────────────────────────────────────────────────────────────┤
│ LEADER       │ groups:lead (Group)           attendance:supervise (Group)  │
│ (Level 20)   │ attendance:view/mark (Group/Self)                           │
│ Scope: Group │ persons:create/edit/view (Group)                            │
├──────────────┼──────────────────────────────────────────────────────────────┤
│ WORKER       │ attendance:mark (Self only)                                 │
│ (Level 30)   │ Capabilities: MARK_OWN_ATTENDANCE, SELF_SERVICE             │
│ Scope: Self  │                                                             │
└──────────────┴──────────────────────────────────────────────────────────────┘
```

---

## REGLAS DE CREACIÓN DE USUARIOS

| Creador | Puede crear |
|---------|-------------|
| SUPER_ADMIN | ADMIN, DIRECTOR, LEADER, WORKER (Global) |
| ADMIN | DIRECTOR, LEADER, WORKER (Tenant) |
| DIRECTOR | LEADER, WORKER (Tenant) |
| LEADER | WORKER (Group) |
| WORKER | Nadie |

---

## ENROLLMENT BIOMÉTRICO

### Flujo completo
1. Admin/Director habilita `HasMobileAccess` en la persona
2. La persona (o un supervisor) ejecuta el enrollment desde el dispositivo móvil
3. Se envía: PIN hasheado, método de enrollment (SELF/SUPERVISOR/ADMIN), ID físico del dispositivo, info de plataforma
4. Backend valida autorización, actualiza `EnrollmentStatus = Enrolled`, registra PIN, timestamp, quién enroló
5. Se crea/actualiza el registro de Device asociado a la persona

### Reset de enrollment
- Limpia: estado, PIN, timestamps, dispositivo asignado
- Opcionalmente elimina fotos de perfil (ProfilePhotoUrl, ThumbnailUrl, PhotoFileHash)
- Desactiva el Device si estaba asignado

---

## MODOS DE ASISTENCIA

Catálogo de modos que definen cómo se puede marcar asistencia. Cada tenant habilita/configura los modos que necesita.

### Modos del sistema
- **SELF_SERVICE** — La persona marca su propia asistencia. En la app móvil muestra: pantalla de Check-in/Check-out, autenticación (huella/PIN/facial 1:1), historial personal, horario semanal, configuración de método de auth
- **SUPERVISOR_ASSISTED** — Un supervisor (LEADER) marca por la persona. En la app móvil muestra: dashboard de grupo, cámara con reconocimiento facial 1:N, selector de tipo de marcación, sync de grupo, perfiles de trabajadores, roster del equipo

### Impacto en la app móvil
El modo asignado a la persona determina qué pantallas y navegación ve en la app Flutter. Un LEADER en modo SUPERVISOR_ASSISTED ve el dashboard de grupo y la cámara de reconocimiento; un WORKER en modo SELF_SERVICE ve la pantalla de marcación propia con autenticación biométrica. El modo se resuelve al login y se almacena en el AuthProvider.

### Configuración por tenant
- Cada tenant habilita/deshabilita modos individualmente
- Configuración específica por modo (vía `PUT /api/tenants/{tenantId}/mode-settings/{modeKey}`)

---

## APP MÓVIL (Flutter)

### Arquitectura
- **Framework**: Flutter (Dart)
- **State Management**: Provider con ChangeNotifierProxyProvider (dependencias entre providers)
- **Base de datos local**: SQLite (sqflite) — offline-first
- **HTTP Client**: Dio con Bearer token
- **Reconocimiento facial**: Google ML Kit Face Detection + TensorFlow Lite (on-device)
- **Biometría nativa**: local_auth (huella/Face ID)
- **Geolocalización**: geolocator

### Providers (state management)
1. **AuthProvider** — Login, sesión, modo (SELF_SERVICE / SUPERVISOR_ASSISTED), config del tenant
2. **EnrollmentProvider** — Estado de enrollment (PENDING/ENROLLED/EXPIRED), flujo de onboarding
3. **ScheduleProvider** — Horario semanal, validación de horario para marcación
4. **AttendanceProvider** — Marcación, historial, sync bidireccional, notificaciones de aprobación
5. **SupervisorProvider** — Gestión de grupo, embeddings faciales, reconocimiento 1:N, stats

### Enrollment y Onboarding
1. Admin/Director habilita `HasMobileAccess` en la persona (web)
2. La persona hace login en la app móvil
3. Se inicia el wizard de onboarding:
   - **Paso 1 — Bienvenida**: introducción al proceso
   - **Paso 2 — Configuración de PIN**: PIN de 6 dígitos (usado para autenticación offline)
   - **Paso 3 — Captura de selfie**: foto facial con detección ML Kit + generación de embedding
   - **Paso 4 — Confirmación**: revisión y envío
4. Se envía al backend: PIN hasheado, método (SELF/SUPERVISOR), device ID, plataforma, embedding facial
5. Backend actualiza `EnrollmentStatus = Enrolled`
6. Registros de asistencia bloqueados (`BLOCKED_NO_ENROLLMENT`) se desbloquean automáticamente
- Soporte para re-enrollment
- Bypass de enrollment en emulador (para desarrollo/testing)

### Reconocimiento Facial
- **ML Kit**: detección de rostros en tiempo real desde cámara
- **TensorFlow Lite**: generación de embeddings (vectores faciales) on-device
- **Modo 1:1 (Self-Service)**: matching contra el embedding propio del usuario
- **Modo 1:N (Supervisor)**: matching contra todos los embeddings del grupo para identificar trabajador
- **Umbral de confianza**: configurable por tenant (default 0.75)
- **Ventana de confirmación**: 2 segundos de reconocimiento estable antes de confirmar
- **Overlay visual**: rectángulo facial con indicador de confianza en tiempo real
- Toggle de cámara frontal/trasera

### Sincronización Offline-First
- **Arquitectura**: siempre guarda localmente primero (SQLite), luego intenta sync al servidor
- **Upload (Local → Server)**: busca registros con estado PENDING, envía al servidor, actualiza a SYNCED
- **Download (Server → Local)**: descarga asistencias del servidor (últimos 30 días), merge con registros locales
- **Sync de grupo (Supervisor)**: descarga paginada de miembros (20/página), fotos, generación de embeddings locales
- **Sync de horarios**: descarga asignaciones semanales desde el backend
- **Notificaciones de aprobación**: polling del estado de aprobación, diálogo con resultados
- **Indicadores de sync**: badge con cantidad de registros pendientes, botón de sync manual, pull-to-refresh

### Validaciones de Marcación (cascada)
1. **Reglas de negocio**: enrollment activo, device ID coincide, no VPN, máximo 1 CHECK_IN y 1 CHECK_OUT por día
2. **Horario**: valida si está dentro del turno asignado; si fuera de horario → warning + marcación como `PendingApproval`
3. **Geolocalización**: GPS habilitado y preciso, dentro del radio de trabajo (default 500m), detección de ubicación simulada
4. **Tiempo NTP**: verifica hora del dispositivo contra servidor NTP (previene manipulación de reloj)
5. **Autenticación**: huella dactilar / PIN / reconocimiento facial

### Seguridad
- **Detección de VPN**: bloquea marcación si hay VPN activa
- **Detección de ubicación simulada**: previene mock GPS
- **Validación NTP**: previene manipulación de reloj del dispositivo
- **Binding de dispositivo**: device ID registrado durante enrollment, verificado en cada marcación
- **PIN hasheado**: salt específico por dispositivo
- **Login offline**: credenciales cacheadas con hash seguro

### Base de Datos Local (SQLite)
- **ConfigDB**: sesión de usuario, tokens, device ID, config biométrica, info del tenant
- **PersonDB**: perfiles de trabajadores, estado de enrollment, fotos
- **AttendanceDB**: registros de asistencia con estado de sync y aprobación
- **GroupDB**: grupos con ubicación y radio de geofence
- **GroupPersonDB**: roster del grupo, embeddings faciales (Base64), historial por supervisor
- **ScheduleAssignmentDB**: asignaciones semanales, plantillas de turno
- **EnrollmentDB**: estado de enrollment, PIN hash, estadísticas

### Pantallas y Navegación
| Ruta | Pantalla | Modo |
|------|----------|------|
| `/login` | Login con email/password | Ambos |
| `/onboarding` | Wizard de enrollment (PIN + selfie) | Ambos |
| `/self_marking` | Check-in/Check-out con autenticación | SELF_SERVICE |
| `/attendances` | Historial de asistencias con filtros | SELF_SERVICE |
| `/auth_config` | Selección de método de autenticación | SELF_SERVICE |
| `/config` | Configuración (cambio de password, etc.) | Ambos |
| `/home_supervisor` | Dashboard de grupo con stats y búsqueda | SUPERVISOR_ASSISTED |
| `/marking_selector` | Selector de tipo (CHECK_IN/CHECK_OUT) | SUPERVISOR_ASSISTED |
| `/marking` | Cámara con reconocimiento facial 1:N | SUPERVISOR_ASSISTED |
| `/person_profile` | Perfil y asistencia de un trabajador | SUPERVISOR_ASSISTED |
| `/team_roster` | Listado completo del equipo | SUPERVISOR_ASSISTED |

### Componentes UI Reutilizables
- `AppDrawer` — Menú de navegación lateral
- `AppHeader` — Barra superior con info del usuario
- `OnboardingBanner` — Aviso de completar setup
- `AttendanceCard` — Tarjeta de registro individual
- `SyncIndicator` — Badge de registros pendientes
- `RecognitionPainter` — Overlay de rectángulo facial en cámara
- `FilterOptions` — Filtros de fecha y tipo
- `ResponsiveSizes` / `ScreenBreakpoints` — Sizing adaptivo para distintos dispositivos

### Features en desarrollo / parciales (móvil)
- **Break tracking**: tipos BREAK_START/BREAK_END definidos, no implementados en UI
- **Overtime tracking**: tipos OVERTIME_START/OVERTIME_END definidos, no visibles en flujo de marcación
- **Refresh token automático**: endpoint definido, sin lógica de refresh automático
- **Sync incremental**: campo lastSyncTimestamp existe, no activamente usado
- **Upload de evidencia fotográfica**: campos en modelos, no implementado en UI de marcación

---

## OTROS

- **Fotos**: almacenamiento local (disk en `/uploads/{tenantId}/{personId}/`), thumbnails automáticos, prevención de directory traversal, endpoint público `GET /api/photos/{*photoPath}`
- **Audit logs**: toda acción queda registrada (IP, user agent, old/new values, duración)
- **Importación masiva**: bulk create de personas (CSV/Excel)
- **Descarga de perfiles**: exportar perfiles del grupo con fotos
- **Sync offline**: sincronizar registros de asistencia cuando el dispositivo recupera conexión
- **Dispositivos**: no tienen CRUD propio; se crean/actualizan como efecto secundario del enrollment biométrico. Campos: PhysicalDeviceId, Platform, Model, IsApproved (auto-true), AssignedPersonaId
- **Hangfire**: infraestructura de jobs configurada (SQL Server storage), sin jobs recurrentes implementados aún
- **Roles custom**: Admin puede crear roles personalizados (`POST /api/roles/custom`). Configurable: RoleKey, Name, Description, RoleLevel, TenantScope (Global/Tenant), ExpiresAt. Validaciones: nivel jerárquico (no puede crear roles de nivel igual o superior al propio), máximo 10 roles custom por tenant, scope no puede ser más permisivo que el del creador. GET/DELETE no implementados aún

---

## ENDPOINTS API (inventario completo)

### Personas (`/api/personas`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| POST | /login | Login (público) |
| POST | / | Crear persona |
| GET | / | Listar personas con filtros |
| GET | /{id} | Detalle de persona |
| PUT | /{id} | Actualizar persona |
| DELETE | /{id} | Eliminar persona |
| GET | /summary | Lista resumida para dropdowns |
| POST | /{id}/reset-password | Reset password |
| POST | /{id}/reset-device | Reset dispositivo |
| POST | /{id}/reset-enrollment | Reset enrolamiento biométrico |
| POST | /{id}/complete-enrollment | Completar enrolamiento con PIN |

### Asistencias (`/api/attendances`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| POST | /mark | Marcar asistencia (público) |
| POST | /mark/supervisor | Marcar por supervisor (público) |
| GET | /history | Historial con filtros |
| GET | /history/person/{personId} | Historial por persona |
| GET | /group/{groupId} | Asistencias del grupo |
| GET | /states | Estados en tiempo real |
| GET | /history/filter | Filtro por tenant o persona |
| GET | /stats | Estadísticas |
| POST | /sync | Sincronizar registros offline |
| GET | /pending-approvals | Aprobaciones pendientes |
| POST | /{id}/approve | Aprobar |
| POST | /{id}/reject | Rechazar |
| POST | /bulk-approve | Aprobar en masa |

### Horarios (`/api/schedule-assignments`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | / | Listar asignaciones |
| GET | /my-weekly | Mi horario semanal |
| GET | /person/{personId}/weekly | Horario semanal de persona |
| POST | / | Crear asignación |
| PUT | /{id} | Actualizar asignación |
| DELETE | /{id} | Eliminar asignación |

### Turnos (`/api/shift-templates`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | / | Listar plantillas |
| GET | /{id} | Detalle |
| POST | / | Crear |
| PUT | /{id} | Actualizar |
| DELETE | /{id} | Eliminar |

### Grupos (`/api/groups`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | /tenant | Grupos del tenant |
| GET | /public/tenant | Grupos públicos |
| GET | /{id} | Detalle |
| GET | /{id}/persons | Personas del grupo |
| GET | /{id}/attendances | Asistencias del grupo |
| GET | /{id}/config | Configuración |
| GET | /tenant/available-modes | Modos disponibles |
| POST | / | Crear grupo |
| PUT | /{id} | Actualizar |
| DELETE | /{id} | Eliminar |
| POST | /persons/bulk | Importar personas masivo |
| GET | /{groupId}/persons/profiles | Descargar perfiles |
| GET | /{id}/locations | Ubicaciones |
| POST | /{id}/locations | Crear ubicación |
| PUT | /{groupId}/locations/{locationId} | Actualizar ubicación |
| DELETE | /{groupId}/locations/{locationId} | Eliminar ubicación |

### Tenants (`/api/tenants`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| POST | / | Crear tenant |
| GET | / | Listar tenants |
| GET | /{id} | Detalle |
| PUT | /{id} | Actualizar |
| GET | /{tenantId}/biometric-settings | Config biométrica |
| PUT | /{tenantId}/biometric-settings | Actualizar biométrica |
| GET | /{tenantId}/geolocation-settings | Config geolocalización |
| PUT | /{tenantId}/geolocation-settings | Actualizar geolocalización |
| GET | /{tenantId}/mode-settings | Modos |
| GET | /{tenantId}/mode-settings/{modeKey} | Modo específico |
| PUT | /{tenantId}/mode-settings/{modeKey} | Actualizar modo |

### Resúmenes diarios (`/api/attendance-summaries`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | / | Listar resúmenes |
| POST | /generate | Generar resúmenes |
| POST | /{personaId}/recalculate | Recalcular resumen |

### Reportes (`/api/reports`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | /person/{personId}/attendance-detail | Detalle de asistencia por persona |
| GET | /attendance-consolidated | Reporte consolidado |
| GET | /group/{groupId}/detail | Detalle por grupo |

### Categorías de empleado (`/api/employee-categories`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | / | Listar |
| GET | /select | Para dropdowns |
| GET | /{id} | Detalle |
| POST | / | Crear |
| PUT | /{id} | Actualizar |
| DELETE | /{id} | Eliminar |

### Tarifas (`/api/hourly-rates`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | / | Listar |
| GET | /{id} | Detalle |
| GET | /resolve/{personaId} | Resolver tarifa efectiva |
| GET | /earnings-report | Reporte de costos |
| POST | / | Crear |
| PUT | /{id} | Actualizar |
| DELETE | /{id} | Eliminar |

### Dashboard (`/api/dashboard`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | /super-admin | Dashboard global |
| GET | /tenant | Dashboard del tenant |
| GET | /director | Dashboard del director |

### Audit Logs (`/api/audit-logs`)
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | / | Listar logs (SUPER_ADMIN) |
| GET | /{logId} | Detalle del log |

### Otros
| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | /api/photos/{photoPath} | Obtener foto (público) |
| GET | /api/group-types | Tipos de grupo |
| POST | /api/group-types | Crear tipo de grupo |
| POST | /api/roles/custom | Crear rol custom |

---

## ENTIDADES DEL DOMINIO

- **Persona** - Usuario unificado (empleado, director, admin)
- **Tenant** - Organización/empresa
- **Group** - Grupo dentro de un tenant
- **Attendance** - Registro de asistencia individual
- **AttendanceState** - Estado actual (IN/OUT/BREAK/OVERTIME)
- **DailyAttendanceSummary** - Resumen diario por persona
- **ShiftTemplate** - Plantilla de turno
- **ScheduleAssignment** - Asignación de turno a persona/grupo
- **HourlyRate** - Tarifa por hora
- **EmployeeCategory** - Categoría de empleado
- **Role** - Rol del sistema o custom
- **Permission** - Permiso granular
- **RolePermission** - Relación rol-permiso
- **PersonaRole** - Relación persona-rol
- **UserCreationRule** - Regla de quién puede crear qué rol
- **GroupLocation** - Ubicación con geofence
- **Device** - Dispositivo (tablet/kiosko/móvil) _(sin CRUD propio, gestionado vía enrollment de Persona)_
- **AuditLog** - Log de auditoría
- **GroupTypeDefinition** - Tipo de grupo
- **Mode** - Modo de asistencia
- **TenantMode** - Config de modo por tenant
- **TenantBiometricSettings** - Config biométrica por tenant
- **TenantGeolocationSettings** - Config geo por tenant
- **LeaveRequest** - Solicitud de licencia _(solo entidad, sin endpoints ni lógica — scaffolding para implementación futura)_
- **File** - Archivo de evidencia _(implementado solo para fotos de perfil; estructura soporta categorías EVIDENCE, AVATAR, DOCUMENT pero solo AVATAR tiene flujo completo)_
- **Scope** - Alcance de permisos
- **PermissionCategory** - Categoría de permisos
