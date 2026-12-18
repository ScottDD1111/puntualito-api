# API PUBLICA DE PUNTUALITO
## Documentacion Tecnica Completa

**Version:** 1.0
**Fecha:** Abril 2026
**Proyecto:** Puntualito
**Base URL:** `https://puntualito-backend-a5cqfrd9ahe7c7h8.canadacentral-01.azurewebsites.net/api/v1`

---

## 1. RESUMEN

La API publica de Puntualito permite que sistemas externos (ERP, nomina, BI, dashboards) accedan a los datos de asistencia de un tenant de forma segura y limitada (solo lectura).

### Caracteristicas

- Autenticacion via API Key (header `X-API-Key`)
- Scopes granulares por key (que endpoints puede acceder)
- Solo lectura (no puede modificar datos)
- Paginacion en todos los endpoints
- Filtro incremental (`updatedSince`) para sync eficiente
- Rate limiting (100 req/min por key)
- Audit log de cada request
- Expiracion y restriccion por IP

---

## 2. AUTENTICACION

### API Key

Cada request debe incluir el header `X-API-Key` con una key valida:

```bash
curl -H "X-API-Key: pk_live_xxxxx..." \
  "https://.../api/v1/tenant"
```

### Generar una API Key

1. Ir a **Panel Admin → API → Nueva API Key**
2. Poner nombre (ej: "Integracion SAP")
3. Seleccionar scopes (permisos)
4. Opcionalmente: expiracion y restriccion de IPs
5. Copiar la key (se muestra una sola vez)

### Quien puede generar keys

- **Admin del tenant**: genera y revoca keys de su propio tenant
- **Super admin**: puede generar, ver y revocar keys de cualquier tenant

### Formato de la key

```
pk_live_3d4955f7b46014f23b2bdf06938eec4c7f7178d05aa9aaaf62608a5cb5038089
```

- Prefijo `pk_live_` para identificar
- 64 caracteres hex aleatorios
- Se guarda hasheada (SHA256) en la base de datos — no se puede recuperar

---

## 3. SCOPES (PERMISOS)

Cada API key tiene scopes que determinan a que endpoints puede acceder:

| Scope | Endpoint | Que permite |
|-------|----------|------------|
| `read:attendance` | `/attendance-summaries` | Consultar asistencias |
| `read:persons` | `/persons` | Consultar personas |
| `read:earnings` | `/labor-costs` | Consultar costos laborales |
| `read:groups` | `/groups` | Consultar grupos |
| `read:devices` | `/devices` | Consultar dispositivos |
| `read:tenant` | `/tenant` | Consultar info del tenant |
| `read:all` | Todos | Acceso completo (lectura) |

Si la key no tiene el scope necesario, el endpoint devuelve `403 INSUFFICIENT_SCOPE`.

---

## 4. ENDPOINTS

### 4.1 Info del Tenant

```
GET /api/v1/tenant
```

**Scope:** `read:tenant`

**Respuesta:**
```json
{
  "data": {
    "tenantId": "601f03bc-...",
    "name": "PRUEBA",
    "tenantCode": "TENANT_PRUEBA",
    "timezone": "America/Montevideo",
    "overtimeEnabled": true,
    "overtimePaymentMode": "RequiresApproval"
  },
  "meta": {
    "tenant": "TENANT_PRUEBA",
    "generatedAt": "2026-04-08T02:11:56Z",
    "requestId": "51e77bc5-..."
  }
}
```

### 4.2 Asistencias

```
GET /api/v1/attendance-summaries
```

**Scope:** `read:attendance`

**Parametros:**

| Param | Tipo | Requerido | Descripcion |
|-------|------|-----------|-------------|
| startDate | string | Si | Fecha inicio (YYYY-MM-DD) |
| endDate | string | Si | Fecha fin (YYYY-MM-DD) |
| groupId | GUID | No | Filtrar por grupo |
| personId | GUID | No | Filtrar por persona |
| page | int | No | Pagina (default 1) |
| pageSize | int | No | Registros por pagina (default 50, max 200) |
| updatedSince | datetime | No | Solo registros modificados desde esta fecha (ISO 8601) |
| sort | string | No | Ordenar: `workDate:asc`, `personName:desc` |

**Ejemplo:**
```bash
curl -H "X-API-Key: pk_live_xxx" \
  "https://.../api/v1/attendance-summaries?startDate=2026-04-01&endDate=2026-04-07"
```

**Respuesta:**
```json
{
  "data": [
    {
      "workDate": "2026-04-07",
      "personId": "3dedcbb5-...",
      "personName": "Carlos Garcia",
      "documentNumber": "11111111",
      "employeeNumber": "1001",
      "shiftName": "Turno dia",
      "checkIn": "08:50",
      "checkOut": "18:10",
      "minutesWorked": 480,
      "minutesOvertime": 20,
      "wasLate": false,
      "minutesLate": 0,
      "wasAbsent": false,
      "isCheckOutMissing": false,
      "overtimeApproved": false,
      "minutesOvertimeApproved": 0
    }
  ],
  "meta": {
    "totalCount": 7,
    "page": 1,
    "pageSize": 50,
    "totalPages": 1,
    "tenant": "TENANT_PRUEBA",
    "generatedAt": "2026-04-08T02:12:21Z",
    "requestId": "99247f17-..."
  }
}
```

### 4.3 Personas

```
GET /api/v1/persons
```

**Scope:** `read:persons`

**Parametros:**

| Param | Tipo | Requerido | Descripcion |
|-------|------|-----------|-------------|
| groupId | GUID | No | Filtrar por grupo |
| isActive | bool | No | Filtrar por estado activo |
| page | int | No | Pagina (default 1) |
| pageSize | int | No | Registros por pagina (default 50, max 200) |

**Respuesta:**
```json
{
  "data": [
    {
      "personId": "a73bbe3f-...",
      "firstName": "Maximiliano",
      "lastName": "Diaz",
      "documentNumber": "55035418",
      "employeeNumber": "555",
      "position": "Delantero",
      "groupId": "86571038-...",
      "groupName": "URUGUAY",
      "isActive": true
    }
  ],
  "meta": { ... }
}
```

### 4.4 Costos Laborales y Metricas de Asistencia

```
GET /api/v1/labor-costs
```

**Scope:** `read:earnings`

Este endpoint combina costos laborales con metricas de asistencia en una sola respuesta. Ideal para sistemas de nomina y RRHH.

**Parametros:**

| Param | Tipo | Requerido | Descripcion |
|-------|------|-----------|-------------|
| startDate | string | Si | Fecha inicio (YYYY-MM-DD) |
| endDate | string | Si | Fecha fin (YYYY-MM-DD) |
| groupId | GUID | No | Filtrar por grupo |

**Respuesta:**
```json
{
  "data": [
    {
      "personId": "3dedcbb5-...",
      "personName": "Carlos Garcia",
      "scheduledDays": 10,
      "daysWorked": 10,
      "daysAbsent": 0,
      "daysLate": 0,
      "attendanceRate": 100.0,
      "hoursWorked": 80.0,
      "overtimeHours": 5.23,
      "currency": "USD",
      "regularEarnings": 2000.00,
      "overtimeEarnings": 0.00,
      "totalEarnings": 2000.00
    }
  ],
  "meta": { ... }
}
```

**Campos de metricas de asistencia:**

| Campo | Tipo | Descripcion |
|-------|------|-------------|
| scheduledDays | int | Dias que tenia turno asignado |
| daysWorked | int | Dias que efectivamente trabajo |
| daysAbsent | int | Dias que falto |
| daysLate | int | Dias que llego tarde |
| attendanceRate | double | Porcentaje de asistencia (daysWorked / scheduledDays * 100) |

**Campos de costos:**

| Campo | Tipo | Descripcion |
|-------|------|-------------|
| hoursWorked | double | Total horas trabajadas |
| overtimeHours | double | Total horas extra |
| currency | string | Moneda (USD, ARS, etc.) |
| regularEarnings | decimal | Pago por horas regulares |
| overtimeEarnings | decimal | Pago por horas extra |
| totalEarnings | decimal | Total a pagar |
```

### 4.5 Grupos

```
GET /api/v1/groups
```

**Scope:** `read:groups`

**Respuesta:**
```json
{
  "data": [
    {
      "groupId": "6d8e3f96-...",
      "name": "Operaciones",
      "memberCount": 5,
      "isActive": true
    }
  ],
  "meta": { ... }
}
```

### 4.6 Dispositivos

```
GET /api/v1/devices
```

**Scope:** `read:devices`

**Respuesta:**
```json
{
  "data": [
    {
      "deviceId": "abc123-...",
      "name": "Reloj Entrada Planta",
      "serialNumber": "TEST-ZKTECO-001",
      "groupName": "Operaciones",
      "isActive": true,
      "lastSyncAt": "2026-04-06T19:35:00Z",
      "clockSkewDetected": false
    }
  ],
  "meta": { ... }
}
```

---

## 5. PAGINACION

Todos los endpoints que devuelven listas soportan paginacion:

| Param | Default | Max | Descripcion |
|-------|---------|-----|-------------|
| page | 1 | - | Numero de pagina |
| pageSize | 50 | 200 | Registros por pagina |

La respuesta incluye metadata:

```json
{
  "meta": {
    "totalCount": 84,
    "page": 1,
    "pageSize": 50,
    "totalPages": 2
  }
}
```

---

## 6. SYNC INCREMENTAL

Para integraciones que necesitan sincronizar datos periodicamente, usar el parametro `updatedSince`:

```bash
# Primera vez: pedir todo
curl -H "X-API-Key: pk_live_xxx" \
  "https://.../api/v1/attendance-summaries?startDate=2026-04-01&endDate=2026-04-07"

# Proximas veces: solo lo nuevo
curl -H "X-API-Key: pk_live_xxx" \
  "https://.../api/v1/attendance-summaries?startDate=2026-04-01&endDate=2026-04-07&updatedSince=2026-04-07T10:00:00Z"
```

Los resultados con `updatedSince` estan ordenados por `updatedAt ASC, id ASC` (deterministico). Usar el ultimo `updatedAt` recibido como cursor para la siguiente request.

---

## 7. ERRORES

### Formato de error

```json
{
  "error": {
    "code": "INVALID_API_KEY",
    "message": "Missing or empty X-API-Key header",
    "requestId": "733e6988-..."
  }
}
```

### Codigos de error

| Codigo | HTTP | Cuando |
|--------|------|--------|
| `INVALID_API_KEY` | 401 | Key no existe, revocada, o falta el header |
| `EXPIRED_API_KEY` | 401 | Key expirada |
| `IP_NOT_ALLOWED` | 403 | IP del request no esta en AllowedIps |
| `INSUFFICIENT_SCOPE` | 403 | Key no tiene el scope necesario |
| `RATE_LIMIT_EXCEEDED` | 429 | Supero el limite de requests |
| `INVALID_PARAMS` | 400 | Parametros invalidos (ej: startDate > endDate) |
| `DATE_RANGE_TOO_LARGE` | 400 | Rango de fechas mayor a 90 dias |

### RequestId

Todas las respuestas incluyen `requestId`. Usarlo para soporte: "me fallo la request req_abc123".

---

## 8. RATE LIMITING

- Limite: 100 requests por minuto por API key
- Burst: maximo 20 requests en 1 segundo

Headers en la respuesta:

```
X-RateLimit-Limit: 100
X-RateLimit-Remaining: 57
X-RateLimit-Reset: 1712500000
```

Si se supera el limite → `429 RATE_LIMIT_EXCEEDED`.

---

## 9. SEGURIDAD

### API Key

- Se guarda hasheada (SHA256) en la base de datos
- Se muestra completa una sola vez al crearla
- El prefijo `pk_live_` es visible para identificar la key sin revelarla

### Expiracion

Al crear la key se puede elegir:
- Nunca expira
- 90 dias / 6 meses / 1 ano
- Fecha personalizada

Las keys expiradas dejan de funcionar automaticamente.

### Restriccion por IP

Opcional. Si se configuran IPs permitidas:
- Solo requests de esas IPs son aceptados
- Soporta IP exacta y CIDR (ej: `192.168.1.0/24`)
- Si no se configuran IPs, acepta cualquiera

### Revocacion

- El admin puede revocar una key en cualquier momento
- La revocacion es inmediata
- Las keys revocadas no pueden reactivarse

### Audit

Cada request queda registrado en `ApiKeyUsageLogs`:
- Endpoint, metodo, status code
- IP del request
- Timestamp
- Tiempo de respuesta

Retencion: 90 dias.

---

## 10. TIMEZONE

Las fechas `startDate` y `endDate` se interpretan en la timezone del tenant (configurada en la plataforma). El backend convierte a UTC internamente.

Los timestamps en las respuestas (`generatedAt`, `lastSyncAt`) estan en UTC (formato ISO 8601 con Z).

Las horas de asistencia (`checkIn`, `checkOut`) son hora local del tenant.

---

## 11. VERSIONADO

- La API actual es `v1` (`/api/v1/`)
- Cuando haya cambios que rompan el contrato → se creara `/api/v2/`
- `v1` seguira funcionando por al menos 6 meses despues de lanzar `v2`
- Nunca se rompe `v1` una vez publicada

---

## 12. MODELO DE DATOS

### TenantApiKeys (tabla)

```
TenantApiKeyId      GUID (PK)
TenantId            GUID (FK a Tenant)
KeyHash             string (SHA256)
KeyPrefix           string ("pk_live_3d49...")
Name                string ("Integracion SAP")
Scopes              JSON array (["read:attendance","read:persons"])
IsActive            bool
ExpiresAt           datetime? (null = nunca)
AllowedIps          JSON array? (["190.0.0.1"], null = cualquier IP)
LastUsedAt          datetime?
LastUsedIp          string?
CreatedAt           datetime
CreatedByPersonaId  GUID
RevokedAt           datetime?
RevokedByPersonaId  GUID?
```

### ApiKeyUsageLogs (tabla)

```
Id                  GUID (PK)
TenantApiKeyId      GUID (FK)
Endpoint            string ("/api/v1/tenant")
Method              string ("GET")
StatusCode          int (200, 401, 403)
IpAddress           string
Timestamp           datetime
ResponseTimeMs      int
```

---

## 13. EJEMPLOS PRACTICOS

### Ejemplo 1: Obtener asistencias de la semana

```bash
curl -H "X-API-Key: pk_live_xxx" \
  "https://.../api/v1/attendance-summaries?startDate=2026-04-01&endDate=2026-04-07&groupId=6d8e3f96-..."
```

### Ejemplo 2: Obtener empleados activos de un grupo

```bash
curl -H "X-API-Key: pk_live_xxx" \
  "https://.../api/v1/persons?groupId=6d8e3f96-...&isActive=true"
```

### Ejemplo 3: Obtener costos del mes

```bash
curl -H "X-API-Key: pk_live_xxx" \
  "https://.../api/v1/labor-costs?startDate=2026-03-01&endDate=2026-03-31"
```

### Ejemplo 4: Sync incremental diario

```bash
# Guardar el timestamp de la ultima sincronizacion
LAST_SYNC="2026-04-07T00:00:00Z"

curl -H "X-API-Key: pk_live_xxx" \
  "https://.../api/v1/attendance-summaries?startDate=2026-04-01&endDate=2026-04-07&updatedSince=$LAST_SYNC"
```

### Ejemplo 5: Sin API key (error)

```bash
curl "https://.../api/v1/tenant"
# → 401 {"error":{"code":"INVALID_API_KEY","message":"Missing or empty X-API-Key header"}}
```

### Ejemplo 6: Scope insuficiente

```bash
# Key con solo read:tenant intenta acceder a personas
curl -H "X-API-Key: pk_live_xxx" "https://.../api/v1/persons"
# → 403 {"error":{"code":"INSUFFICIENT_SCOPE","message":"..."}}
```

---

## 14. POSTMAN

Se puede descargar una coleccion de Postman con todos los endpoints desde:

**Panel Admin → API → Documentacion → Descargar coleccion Postman**

La coleccion incluye:
- Todos los endpoints con parametros de ejemplo
- Variable `apiKey` para configurar la key
- Base URL pre-configurada

---

## 15. INTERFAZ DE USUARIO

### Panel del Admin (API)

Ubicacion: **Menu → API**

Dos tabs:
- **API Keys**: crear, ver, revocar keys
- **Documentacion**: quick start, endpoints, ejemplos, descargar Postman

### Panel del Super Admin (API Keys Global)

Ubicacion: **Menu → API Keys**

Vista global de todas las keys de todos los tenants:
- Filtro por tenant
- Ver estado, scopes, ultimo uso
- Revocar cualquier key
