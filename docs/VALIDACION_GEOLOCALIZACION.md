# VALIDACION DE GEOLOCALIZACION EN ASISTENCIAS
## Documentacion Tecnica y de Configuracion

**Version:** 1.0
**Fecha:** Febrero 2026
**Proyecto:** Puntualito

---

## 1. RESUMEN

El sistema de validacion de geolocalizacion verifica server-side si un empleado esta dentro del radio permitido al momento de marcar asistencia. La validacion **nunca bloquea** un marcaje — solo registra la verdad (distancia real, si esta dentro o fuera del radio) para que supervisores y administradores puedan verlo en reportes.

### Principio fundamental

> Siempre se permite marcar. La diferencia es que queda registrado en la base de datos.

---

## 2. COMO CONFIGURARLO

### Paso 1: Configurar los ajustes de geolocalizacion del Tenant

**Endpoint:** `PUT /api/tenants/{tenantId}/geolocation-settings`

| Campo | Tipo | Default | Descripcion |
|-------|------|---------|-------------|
| `validationMode` | enum | `Permissive` | Modo de validacion (ver seccion 3) |
| `defaultRadiusMeters` | int | 500 | Radio por defecto en metros |
| `allowCustomRadiusByGroup` | bool | true | Permitir radio personalizado por ubicacion |
| `geoAccuracyThreshold` | decimal | 50.00 | Precision GPS maxima aceptable en metros |

**Ejemplo:**
```json
{
  "validationMode": "Permissive",
  "defaultRadiusMeters": 500,
  "allowCustomRadiusByGroup": true
}
```

### Paso 2: Crear ubicaciones para cada grupo

**Endpoint:** `POST /api/groups/{groupId}/locations`

| Campo | Tipo | Descripcion |
|-------|------|-------------|
| `name` | string | Nombre de la ubicacion (ej: "Oficina Central") |
| `latitude` | decimal | Latitud del centro |
| `longitude` | decimal | Longitud del centro |
| `radiusMeters` | int | Radio permitido en metros (default: 100) |
| `isActive` | bool | Si esta activa |
| `isDefault` | bool | Si es la ubicacion principal |

**Ejemplo:**
```json
{
  "name": "Oficina Central",
  "latitude": -34.9154947,
  "longitude": -56.1488559,
  "radiusMeters": 200,
  "isActive": true,
  "isDefault": true
}
```

Un grupo puede tener multiples ubicaciones (oficina, deposito, planta, etc.).

### Paso 3: Listo

No hay mas configuracion. Los tres flujos de marcaje (self-service, supervisor y sync offline) validan automaticamente.

---

## 3. MODOS DE VALIDACION

### Disabled (Deshabilitado)

La validacion esta apagada. El sistema se comporta como si no existiera.

- `IsGeoValid = true`
- `GeoDistanceMeters = 0`
- No se calcula nada

**Cuando usarlo:** Tenants que no necesitan control de ubicacion.

### Permissive (Permisivo) — RECOMENDADO

El sistema calcula la distancia real y registra si esta dentro o fuera del radio, pero **no pide aprobacion**. El empleado no nota ninguna diferencia.

**Cuando usarlo:** Para monitorear sin friccionar. El admin puede revisar reportes y detectar patrones sin que los empleados se vean afectados.

### Strict (Estricto)

Igual que Permissive pero ademas marca la asistencia como **pendiente de aprobacion** si el empleado esta fuera del radio. Un supervisor debe aprobar o rechazar esa asistencia.

**Cuando usarlo:** Cuando es critico que el empleado este fisicamente en el lugar de trabajo.

---

## 4. ESCENARIOS DETALLADOS

### Escenario 1: Tenant sin configuracion de geolocalización

**Situacion:** El tenant nunca configuro los ajustes de geolocalizacion.

**Resultado:** Se ignora todo. El marcaje entra como valido. Comportamiento identico al anterior.

| Campo | Valor |
|-------|-------|
| IsGeoValid | true |
| GeoDistanceMeters | 0 |
| LocationId | null |
| RequiresApproval | false |

---

### Escenario 2: Modo Disabled

**Situacion:** El tenant tiene la configuracion pero el modo es Disabled.

**Resultado:** Igual que el escenario 1. Como si no existiera.

---

### Escenario 3: Grupo sin ubicaciones cargadas

**Situacion:** El tenant tiene modo Permissive o Strict, pero el grupo del empleado no tiene ninguna ubicacion configurada.

**Resultado:** No hay contra que comparar. Se marca como valido.

| Campo | Valor |
|-------|-------|
| IsGeoValid | true |
| GeoDistanceMeters | 0 |
| LocationId | null |
| RequiresApproval | false |

---

### Escenario 4: Empleado marca dentro del radio

**Situacion:** El empleado esta a 45 metros de la oficina. El radio configurado es 500 metros.

**Resultado:** Todo OK. Marcaje valido.

| Campo | Valor |
|-------|-------|
| IsGeoValid | true |
| GeoDistanceMeters | 45 |
| GeoRadiusUsed | 500 |
| LocationId | (id de la oficina) |
| RequiresApproval | false |

---

### Escenario 5: Empleado marca fuera del radio — Modo Permissive

**Situacion:** El empleado esta en su casa a 5km de la oficina. Modo Permissive.

**Resultado:** Se deja pasar. Queda registrada la distancia real. El empleado no nota nada.

| Campo | Valor |
|-------|-------|
| IsGeoValid | **false** |
| GeoDistanceMeters | **5000** |
| GeoRadiusUsed | 500 |
| LocationId | (ubicacion mas cercana) |
| RequiresApproval | false |
| ApprovalReason | null |

**El admin ve en reportes:** "Maximiliano marco a 5000m de Oficina Central".

---

### Escenario 6: Empleado marca fuera del radio — Modo Strict

**Situacion:** El empleado esta en su casa a 5km de la oficina. Modo Strict.

**Resultado:** Se deja pasar, pero queda como pendiente de aprobacion.

| Campo | Valor |
|-------|-------|
| IsGeoValid | **false** |
| GeoDistanceMeters | **5000** |
| GeoRadiusUsed | 500 |
| LocationId | (ubicacion mas cercana) |
| RequiresApproval | **true** |
| ApprovalReason | "Fuera del radio permitido: 5000m de 'Oficina Central' (radio: 500m)" |
| Status | PendingApproval |

**El supervisor recibe:** notificacion de asistencia pendiente de aprobar.

---

### Escenario 7: GPS con baja precision — Modo Permissive

**Situacion:** El celular reporta precision de GPS de 100 metros. El threshold del tenant es 50 metros.

**Resultado:** Se marca como invalido (no podemos confiar en la ubicacion) pero se deja pasar.

| Campo | Valor |
|-------|-------|
| IsGeoValid | **false** |
| GeoDistanceMeters | 0 |
| RequiresApproval | false |

---

### Escenario 8: GPS con baja precision — Modo Strict

**Situacion:** Misma situacion anterior pero en modo Strict.

**Resultado:** Se marca como invalido y se pide aprobacion.

| Campo | Valor |
|-------|-------|
| IsGeoValid | **false** |
| RequiresApproval | **true** |
| ApprovalReason | "Precision GPS insuficiente (100m > 50m)" |

---

### Escenario 9: Grupo con multiples ubicaciones — Empleado cerca de una

**Situacion:** El grupo tiene "Oficina Central" y "Deposito Norte". El empleado esta a 30 metros del Deposito.

**Resultado:** El sistema calcula la distancia a todas las ubicaciones. Matchea con la mas cercana que lo contenga.

| Campo | Valor |
|-------|-------|
| IsGeoValid | true |
| GeoDistanceMeters | 30 |
| LocationId | (id del Deposito Norte) |

---

### Escenario 10: Grupo con multiples ubicaciones — Empleado fuera de todas

**Situacion:** El empleado esta a 2km de la oficina y 3km del deposito.

**Resultado:** Se registra contra la ubicacion mas cercana (oficina).

| Campo | Valor |
|-------|-------|
| IsGeoValid | **false** |
| GeoDistanceMeters | 2000 |
| LocationId | (id de Oficina Central) |

---

### Escenario 11: Fuera de horario Y fuera de radio — Modo Strict

**Situacion:** El empleado marca a las 6am (turno empieza a las 9am) y esta a 3km de la oficina. Modo Strict.

**Resultado:** Ambas razones se combinan en el motivo de aprobacion.

| Campo | Valor |
|-------|-------|
| RequiresApproval | **true** |
| ApprovalReason | "Marcaje fuera de horario del turno DIA (09:00-18:00) \| Fuera del radio permitido: 3000m de 'Oficina Central' (radio: 500m)" |
| Status | PendingApproval |

---

### Escenario 12: Error interno del sistema

**Situacion:** La base de datos falla, hay una excepcion inesperada durante la validacion.

**Resultado:** Se ignora la validacion y se deja pasar como valido. Nunca se bloquea un marcaje por un error del sistema.

| Campo | Valor |
|-------|-------|
| IsGeoValid | true |
| GeoDistanceMeters | 0 |
| RequiresApproval | false |

---

## 5. CAMPOS QUE SE GUARDAN EN CADA ASISTENCIA

| Campo | Tipo | Descripcion |
|-------|------|-------------|
| `IsGeoValid` | bool | Si el empleado estaba dentro del radio |
| `GeoDistanceMeters` | decimal | Distancia real en metros a la ubicacion mas cercana |
| `GeoRadiusUsed` | int | Radio que se uso para la validacion |
| `LocationId` | Guid? | Ubicacion contra la que se valido |
| `GeoLat` | decimal | Latitud enviada por el dispositivo |
| `GeoLng` | decimal | Longitud enviada por el dispositivo |
| `GeoAccuracy` | decimal | Precision del GPS reportada por el dispositivo |

---

## 6. FLUJOS QUE VALIDAN

| Flujo | Endpoint | Descripcion |
|-------|----------|-------------|
| Self-Service | `POST /api/attendances/mark` | Empleado marca su propia asistencia |
| Supervisor | `POST /api/attendances/mark/supervisor` | Supervisor marca asistencia de un empleado |
| Sync Offline | `POST /api/attendances/sync` | Sincronizacion de marcajes offline |

Los tres flujos usan la misma logica de validacion (`ValidateGeolocationAsync`).

---

## 7. FORMULA DE CALCULO DE DISTANCIA

Se usa la **formula de Haversine** para calcular la distancia en metros entre dos coordenadas sobre la superficie terrestre:

```
a = sin²(dlat/2) + cos(lat1) * cos(lat2) * sin²(dlng/2)
c = 2 * atan2(sqrt(a), sqrt(1-a))
distancia = R * c
```

Donde `R = 6,371,000 metros` (radio medio de la Tierra).

---

## 8. CONSULTAR CONFIGURACION ACTUAL

**Ajustes del tenant:**
`GET /api/tenants/{tenantId}/geolocation-settings`

**Ubicaciones de un grupo:**
`GET /api/groups/{groupId}/locations`

---

## 9. RESUMEN RAPIDO

| Si queres... | Configura... |
|-------------|-------------|
| No validar ubicacion | `validationMode: "Disabled"` |
| Monitorear sin molestar al empleado | `validationMode: "Permissive"` |
| Que el supervisor apruebe si esta lejos | `validationMode: "Strict"` |
| Radio mas grande | `defaultRadiusMeters: 1000` (o por ubicacion) |
| Aceptar GPS menos preciso | `geoAccuracyThreshold: 100` |
