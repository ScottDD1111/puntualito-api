# ARQUITECTURA Y GUIA DE DESARROLLO - PUNTUALITO

## Para que sirve este documento

Si llegaste aca es porque:
- Sos nuevo en el proyecto y necesitas entender como funciona
- Necesitas agregar una feature y no sabes donde empezar
- No tenes acceso a Claude o se te acabaron los tokens
- Queres entender por que algo esta donde esta

---

## ESTRUCTURA GENERAL

```
Puntualito/
├── puntualito_backend/     ← API REST (.NET 8, C#)
├── puntualito_frontend/    ← Web app (React + Vite + TypeScript)
├── puntualito_mobile/      ← App movil (Flutter/Dart)
└── puntualito-simulator/   ← Motor de testing (Node.js + TypeScript)
```

---

## BACKEND (.NET 8, Clean Architecture)

### Estructura de carpetas

```
puntualito_backend/src/
├── Domain/                 ← Entidades y enums (no depende de nada)
│   ├── Entities/           ← Persona.cs, Attendance.cs, Tenant.cs, etc.
│   ├── Enums/              ← AttendanceType.cs, RateType.cs, etc.
│   ├── Helpers/            ← ShiftTimeHelper.cs (calculos de turno)
│   └── Common/             ← BaseAuditableEntity.cs (base con Created/Modified)
│
├── Application/            ← Logica de negocio (Commands, Queries, DTOs)
│   ├── Common/
│   │   ├── Interfaces/     ← IApplicationDbContext, IUser, IDailyAttendanceService, etc.
│   │   └── Models/         ← PaginatedList.cs
│   ├── Attendances/
│   │   ├── Commands/       ← MarkAttendance/, ApproveOvertime/, etc.
│   │   └── Queries/        ← GetAttendanceHistory/, etc.
│   ├── AttendanceSummaries/
│   │   ├── Commands/       ← RecalculateSummary/
│   │   └── Queries/        ← GetAttendanceSummaries/, GetPendingOvertime/
│   ├── Devices/
│   │   ├── Commands/       ← CreateDevice/, UpdateDevice/, DeleteDevice/
│   │   └── Queries/        ← GetDevices/, GetDeviceById/
│   ├── HourlyRates/
│   ├── Tenant/
│   └── ApiKeys/
│
├── Infrastructure/         ← Implementaciones (DB, servicios externos)
│   ├── Data/
│   │   ├── ApplicationDbContext.cs
│   │   ├── Configurations/ ← PersonaConfiguration.cs, etc. (Fluent API)
│   │   └── Migrations/     ← Migraciones de EF Core
│   ├── Services/
│   │   ├── Schedule/       ← DailyAttendanceService.cs (calcula summaries)
│   │   ├── Earnings/       ← EarningsCalculationService.cs (costos)
│   │   └── DeviceAttendance/ ← DeviceAttendanceProcessor.cs (webhook)
│   └── Middleware/         ← TenantMiddleware.cs
│
└── Web/                    ← Endpoints HTTP, middleware, config
    ├── Endpoints/          ← Attendances.cs, HourlyRates.cs, PublicApi.cs, etc.
    ├── Middleware/          ← ApiKeyAuthMiddleware.cs
    ├── Infrastructure/     ← EndpointGroupBase.cs (base para endpoints)
    └── Program.cs          ← Pipeline de middleware, DI, startup
```

### Patrones clave

**CQRS con MediatR:**
- Commands = modifican datos (POST, PUT, DELETE)
- Queries = solo leen (GET)
- Cada command/query tiene su handler en un archivo separado

**Ejemplo:** Para agregar un endpoint nuevo:
1. Crear el Command/Query en `Application/`
2. Crear el Handler en el mismo archivo
3. Registrar el endpoint en `Web/Endpoints/`

**Flujo de un request:**
```
HTTP Request
  → Program.cs (middleware pipeline)
    → Authentication (JWT o API Key)
    → TenantMiddleware (extrae TenantId del JWT)
    → Endpoint (Web/Endpoints/*.cs)
      → MediatR.Send(command/query)
        → Handler (Application/*/Commands/ o Queries/)
          → DbContext (Infrastructure/Data/)
          → Services (Infrastructure/Services/)
        → Response
```

### Archivos criticos (donde esta la logica importante)

| Archivo | Que hace | Cuando tocarlo |
|---------|----------|---------------|
| `Infrastructure/Services/Schedule/DailyAttendanceService.cs` | Calcula summaries: puntualidad, overtime, horas trabajadas | Cambiar calculo de overtime, tolerancia, turnos nocturnos |
| `Infrastructure/Services/Earnings/EarningsCalculationService.cs` | Calcula costos laborales | Cambiar como se pagan horas, multiplicadores |
| `Infrastructure/Services/DeviceAttendance/DeviceAttendanceProcessor.cs` | Procesa marcas de dispositivos biometricos | Cambiar procesamiento de webhooks, idempotencia |
| `Domain/Helpers/ShiftTimeHelper.cs` | Helpers para turnos (midnight crossing, query ranges) | Cambiar logica de turnos nocturnos |
| `Web/Endpoints/PublicApi.cs` | API publica v1 (read-only con API key) | Agregar endpoints publicos |
| `Web/Middleware/ApiKeyAuthMiddleware.cs` | Autenticacion por API key | Cambiar seguridad de API publica |
| `Web/Program.cs` | Pipeline de middleware, orden de ejecucion | Agregar middleware, cambiar orden |

### Como se conecta a la DB

- Connection string en `appsettings.json` (local) o Azure Key Vault (produccion)
- EF Core con SQL Server
- `IApplicationDbContext` es la interfaz, `ApplicationDbContext` la implementacion
- Si agregas una entidad nueva: agregar DbSet en ambos (interfaz + clase)

### Migraciones

Las migraciones se aplican manualmente en Azure SQL con `sqlcmd`. No se usa `dotnet ef` en produccion porque el app startup intenta aplicar migraciones automaticamente y falla con tablas existentes.

Para crear una migracion:
1. Crear archivo en `Infrastructure/Data/Migrations/` con formato `YYYYMMDDHHMMSS_NombreDescriptivo.cs`
2. Implementar `Up()` y `Down()`
3. Aplicar en Azure: `sqlcmd -S tcp:puntualito-sql-server.database.windows.net,1433 -d PuntualitoDB -U sqladmin -P 'Ruf1n4.11.11.11' -i migration.sql`
4. Registrar en `__EFMigrationsHistory`

### Timestamps y Timezone

**REGLA: Todo timestamp en la DB esta en UTC.**

- La app movil manda UTC (`DateTime.now().toUtc()`)
- El backend guarda UTC
- El DailyAttendanceService convierte UTC a hora local del tenant para comparar con turnos
- El frontend convierte UTC a hora local usando `formatInTimezone()` con la timezone del tenant
- La timezone del tenant esta en `Tenants.Timezone` (IANA format: "America/Montevideo")

### Autenticacion

Dos sistemas:
1. **JWT** — para usuarios (login con email/password). Token en header `Authorization: Bearer xxx`
2. **API Key** — para integraciones externas. Header `X-API-Key: pk_live_xxx`. Solo para rutas `/api/v1/*`

### Roles

| Rol | Nivel | Que puede hacer |
|-----|-------|----------------|
| SUPER_ADMIN | 1 | Todo. Ve todos los tenants |
| ADMIN | 5 | Gestiona su tenant completo |
| DIRECTOR | 10 | Ve su grupo, aprueba overtime |
| LEADER | 20 | Marca por su equipo (supervisor) |
| WORKER | 30 | Marca su propia asistencia |

---

## FRONTEND (React + Vite + TypeScript)

### Estructura de carpetas

```
puntualito_frontend/src/
├── api/                    ← Calls HTTP a cada recurso
│   ├── client.ts           ← Axios instance con base URL e interceptors
│   ├── attendances.api.ts
│   ├── devices.api.ts
│   ├── hourly-rates.api.ts
│   ├── api-keys.api.ts
│   └── tenants.api.ts
│
├── hooks/                  ← React Query hooks (useXxx)
│   ├── useAttendances.ts
│   ├── useAttendanceSummaries.ts
│   ├── useDevices.ts
│   ├── useHourlyRates.ts
│   ├── useApiKeys.ts
│   └── useOvertimeApprovals.ts
│
├── types/                  ← TypeScript interfaces
│   ├── attendance.types.ts
│   ├── attendance-summary.types.ts
│   ├── device.types.ts
│   ├── hourly-rate.types.ts
│   ├── api-key.types.ts
│   ├── tenant.types.ts
│   └── persona.types.ts
│
├── features/               ← Paginas organizadas por rol
│   ├── admin-tenant/       ← Paginas del ADMIN del tenant
│   │   ├── pages/          ← AttendancesPage, DispositivosPage, ApiKeysPage, etc.
│   │   └── components/     ← Componentes especificos por feature
│   │       ├── approvals/  ← UnifiedApprovalsTable, OvertimeApprovalsTable
│   │       ├── devices/    ← DispositivosContent, DispositivoForm, DeviceLogsPanel
│   │       ├── api-keys/   ← ApiKeysContent, CreateApiKeyModal, ApiDocsContent
│   │       ├── settings/   ← OvertimePolicyForm
│   │       └── reports/    ← LaborCostsTab, AttendanceReportTable
│   ├── admin/              ← Paginas del SUPER_ADMIN
│   │   ├── pages/          ← TenantListPage, CreateTenantPage, ApiKeysGlobalPage
│   │   ├── components/
│   │   └── hooks/          ← useTenants
│   └── director/           ← Paginas del DIRECTOR
│       ├── pages/          ← Dashboard, DirectorAttendancesPage
│       └── components/
│
├── components/             ← Componentes compartidos
│   ├── attendances/        ← AttendanceSummaryTable, AttendanceFilters
│   ├── shared/             ← StatCard, LoadingSpinner, PendingApprovalsCard
│   ├── layout/             ← SideBar, AppLayout
│   └── ui/                 ← GenericTable
│
├── store/                  ← Estado global (Zustand)
│   └── auth_store.ts       ← Token, persona, tenant info
│
├── lib/                    ← Utilidades
│   ├── navigation.config.ts ← Items del menu lateral (por rol)
│   ├── dateUtils.ts        ← formatInTimezone(), parseLocalDate()
│   ├── constants.ts        ← QUERY_CONFIG, ATTENDANCE_TYPES, etc.
│   └── apiErrorHandler.ts
│
└── App.tsx                 ← Rutas (React Router v6)
```

### Patron para agregar una feature nueva

**Ejemplo: agregar "Vacaciones"**

1. **Tipo** — `src/types/vacation.types.ts`
   ```typescript
   export interface Vacation {
     vacationId: string;
     personId: string;
     startDate: string;
     endDate: string;
     status: 'pending' | 'approved' | 'rejected';
   }
   ```

2. **API** — `src/api/vacations.api.ts`
   ```typescript
   export const vacationsApi = {
     getAll: async () => { ... },
     create: async (dto) => { ... },
   };
   ```

3. **Hook** — `src/hooks/useVacations.ts`
   ```typescript
   export const useVacations = () => useQuery({ queryKey: ['vacations'], queryFn: vacationsApi.getAll });
   export const useCreateVacation = () => useMutation({ mutationFn: vacationsApi.create, ... });
   ```

4. **Pagina** — `src/features/admin-tenant/pages/VacationsPage.tsx`
   - Importar hook, renderizar tabla

5. **Ruta** — En `App.tsx` agregar `<Route path="/admin/vacaciones" element={<VacationsPage />} />`

6. **Menu** — En `lib/navigation.config.ts` agregar item con icono y roles

### Archivos criticos del frontend

| Archivo | Que hace | Cuando tocarlo |
|---------|----------|---------------|
| `App.tsx` | Todas las rutas | Agregar pagina nueva |
| `lib/navigation.config.ts` | Menu lateral | Agregar item al menu |
| `store/auth_store.ts` | Estado de autenticacion (JWT, persona, tenant) | Cambiar logica de login |
| `lib/dateUtils.ts` | Formateo de fechas con timezone | Cambiar como se muestran fechas |
| `api/client.ts` | Axios instance (base URL, interceptors) | Cambiar URL del backend |
| `components/attendances/AttendanceSummaryTable.tsx` | Tabla de historial de asistencias | Cambiar vista de historial |

### Estilos

- **Tailwind CSS** con design system "Apple Frost"
- Colores principales:
  - Primary: `#2563eb` (azul)
  - Text: `#1d1d1f`, `#374151`, `#6b7280`
  - Border: `#e5e7eb`
  - Background: `#f9fafb`
- Border radius: `rounded-xl` (12px) o `rounded-2xl` (16px)
- Iconos: **lucide-react** en componentes, **FontAwesome** solo en navigation.config.ts
- NO usar emojis en el codigo

### Build y deploy

- `npm run build` → compila con `tsc -b && vite build`
- CI/CD: Azure Static Web Apps, se deploya automaticamente al pushear a `develop`
- `tsc -b` es estricto: imports no usados = error. Variables no usadas = error.

---

## MOBILE (Flutter/Dart)

### Estructura

```
puntualito_mobile/lib/
├── providers/              ← State management (ChangeNotifier)
│   ├── attendance_provider.dart    ← Marcaje, historial, sync
│   ├── supervisor_provider.dart    ← Marcaje por supervisor (facial 1:N)
│   ├── auth_provider.dart          ← Login, JWT, modo
│   ├── enrollment_provider.dart    ← Onboarding, PIN, selfie
│   └── schedule_provider.dart      ← Turnos semanales
│
├── screens/                ← Pantallas
│   ├── register_in_out_screen.dart ← Pantalla principal de marcaje
│   ├── marking_screen.dart         ← Camara con reconocimiento facial
│   └── attendances_list_screen.dart
│
├── core/
│   ├── api/                ← HTTP client (Dio)
│   ├── database/           ← SQLite local (offline-first)
│   └── utils/              ← date_formatter.dart, etc.
│
└── main.dart
```

### Offline-first

- Toda marca se guarda primero en SQLite local
- Se sincroniza al servidor cuando hay conexion
- El provider maneja el estado PENDING → SYNCED

### Timestamps

- Marca con `DateTime.now().toUtc()` (UTC siempre)
- Muestra en hora local al usuario

---

## BASE DE DATOS (Azure SQL Server)

### Conexion

```
Server: tcp:puntualito-sql-server.database.windows.net,1433
Database: PuntualitoDB
User: sqladmin
Password: Ruf1n4.11.11.11
```

### Tablas principales

| Tabla | Que guarda |
|-------|-----------|
| Tenants | Organizaciones cliente |
| Personas | Todos los usuarios (empleados, admins, directores) |
| Groups | Departamentos/equipos dentro de un tenant |
| Attendances | Marcas individuales (check-in, check-out) |
| DailyAttendanceSummaries | Resumen diario por persona (horas, OT, puntualidad) |
| ShiftTemplates | Definiciones de turnos (horarios) |
| ScheduleAssignments | Asignacion de turnos a grupos/personas |
| HourlyRates | Tarifas por hora (con jerarquia: persona > categoria > grupo > tenant) |
| Devices | Dispositivos (celulares + terminales biometricas) |
| DeviceRawLogs | Logs raw de dispositivos biometricos |
| UnmatchedDeviceLogs | PINs que no matchearon con ninguna persona |
| TenantApiKeys | API keys para integraciones externas |
| ApiKeyUsageLogs | Audit de uso de API keys |

### Snapshots

Los DailyAttendanceSummaries guardan snapshots de la configuracion del turno al momento del calculo:
- `SnapshotBreakMinutes`, `SnapshotEntryToleranceMinutes`, etc.
- Si cambias el turno despues, los registros viejos NO cambian (integridad historica)

---

## COMO AGREGAR UNA FEATURE NUEVA (paso a paso)

### Backend

1. **Entidad** — Crear en `Domain/Entities/NuevaEntidad.cs`
2. **DbSet** — Agregar en `IApplicationDbContext.cs` y `ApplicationDbContext.cs`
3. **Migracion** — Crear en `Infrastructure/Data/Migrations/`
4. **DTO** — Crear en `Application/NuevaFeature/NuevaFeatureDto.cs`
5. **Command/Query** — Crear en `Application/NuevaFeature/Commands/` o `Queries/`
6. **Endpoint** — Crear en `Web/Endpoints/NuevaFeature.cs` (heredar `EndpointGroupBase`)
7. **Registrar servicio** (si es necesario) — En `Infrastructure/DependencyInjection.cs`
8. **Build** — `dotnet build src/Infrastructure/Infrastructure.csproj --no-restore`

### Frontend

1. **Tipo** — Crear en `types/nueva-feature.types.ts`
2. **API** — Crear en `api/nueva-feature.api.ts`
3. **Hook** — Crear en `hooks/useNuevaFeature.ts`
4. **Pagina** — Crear en `features/admin-tenant/pages/NuevaFeaturePage.tsx`
5. **Componentes** — Crear en `features/admin-tenant/components/nueva-feature/`
6. **Ruta** — Agregar en `App.tsx`
7. **Menu** — Agregar en `lib/navigation.config.ts`
8. **Build** — `cd puntualito_frontend && npm run build`

### Ambos

1. Crear rama: `git checkout -b feature/nueva-feature`
2. Desarrollar backend + frontend
3. Probar localmente
4. Push + merge a `develop`
5. CI/CD deploya automaticamente

---

## DEPLOY

### Backend
- Azure Web App (plan Free F1)
- CI/CD: GitHub Actions, deploya al pushear a `develop`
- NSwag post-build: genera swagger (puede fallar por DB local, no critico)

### Frontend
- Azure Static Web Apps
- CI/CD: GitHub Actions, deploya al pushear a `develop`
- `tsc -b` estricto: si hay imports no usados, el CI falla

### Mobile
- Build manual con Flutter
- APK en `puntualito-release.apk`

---

## URLS

| Que | URL |
|-----|-----|
| Backend API | https://puntualito-backend-a5cqfrd9ahe7c7h8.canadacentral-01.azurewebsites.net |
| Frontend Web | https://app.puntualito.com |
| API Publica v1 | /api/v1/* (con X-API-Key header) |
| Webhook ICLOCK | /api/webhook/iclock/cdata |
| Webhook JSON | /api/webhook/attendance |
| GitHub Backend | https://github.com/ScottDD1111/puntualito_backend |
| GitHub Frontend | https://github.com/ScottDD1111/puntualito_frontend |
| GitHub Mobile | https://github.com/ScottDD1111/puntualito_mobile |

---

## ERRORES COMUNES

| Error | Causa | Solucion |
|-------|-------|---------|
| CI falla con TS6133 | Import no usado en frontend | Borrar el import |
| CI falla con NU1902/NU1903 | Paquete NuGet con vulnerabilidad | Agregar al `NoWarn` en `Directory.Build.props` |
| 503 en el backend | App reiniciandose despues del deploy | Esperar 1-2 minutos |
| CORS error en frontend | Backend rechaza origin | Verificar CORS en Program.cs |
| 401 en webhook | Dispositivo sin API key o key incorrecta | Verificar ApiKey en tabla Devices |
| Filtro de fecha no muestra datos | Rango de fechas demasiado corto/largo | Verificar limites en el query (31-90 dias) |
| IP no permitida en SQL | IP cambio | Actualizar firewall: `az sql server firewall-rule update ...` |

---

## DOCUMENTACION RELACIONADA

| Archivo | Que cubre |
|---------|-----------|
| `docs/SISTEMA_OVERTIME_Y_TOLERANCIA.md` | Overtime, tolerancia, snapshots, presets |
| `docs/SISTEMA_DE_TURNOS_DOCUMENTACION.md` | Turnos, asignaciones, resolucion |
| `docs/SISTEMA_COSTOS_LABORALES.md` | Tarifas, jerarquia de rates, calculo de costos |
| `docs/API_PUBLICA.md` | API v1: endpoints, auth, scopes, errores |
| `docs/VALIDACION_GEOLOCALIZACION.md` | Geofencing, validacion de ubicacion |
| `INTEGRACION_DISPOSITIVOS_BIOMETRICOS.md` | Dispositivos ZKTeco, webhook ICLOCK, PINs |
| `PLAN_SIMULACION_3_EMPRESAS.md` | Motor de testing, chaos tests, stress tests |
