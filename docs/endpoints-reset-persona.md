# Endpoints de Reset para Persona

Endpoints administrativos para resetear configuración de dispositivo y enrollment de una persona.

## Resumen

| Endpoint | Caso de Uso | Qué Resetea |
|----------|-------------|-------------|
| `POST /api/personas/{id}/reset-device` | Cambié de celular | Dispositivo asignado |
| `POST /api/personas/{id}/reset-enrollment` | Olvidé mi PIN / quiero cambiar foto | Enrollment completo |

---

## POST /api/personas/{id}/reset-device

Desvincula el dispositivo físico de una persona, permitiéndole loguearse desde un nuevo dispositivo.

### Caso de Uso

> "Cambié de celular y no puedo loguearme porque el sistema dice que ya tengo otro dispositivo asignado"

### Campos que Resetea

| Campo | Valor Anterior | Valor Nuevo |
|-------|----------------|-------------|
| `DeviceAssignedId` | UUID del dispositivo | `null` |
| `ConfigurationSent` | `true` | `false` |

También desvincula la persona del registro en la tabla `Devices` (`AssignedPersonaId` → `null`).

### Request

```http
POST /api/personas/{id}/reset-device
Authorization: Bearer {token}
```

No requiere body.

### Response (200 OK)

```json
{
  "succeeded": true,
  "personaId": "ee9b9ddb-0c2f-439c-bf5d-75daef40c485",
  "previousDeviceId": "ABC123-DEVICE-ID",
  "message": "Dispositivo reseteado exitosamente. La persona puede loguearse desde un nuevo dispositivo."
}
```

### Response (400 Bad Request)

```json
{
  "title": "Error al resetear dispositivo",
  "detail": "Persona no encontrada",
  "status": 400
}
```

### Qué NO Resetea

- Enrollment (PIN, estado de enrollment, fotos)
- Credenciales (email, password)
- Datos personales

---

## POST /api/personas/{id}/reset-enrollment

Resetea el proceso de enrollment de una persona, requiriendo que vuelva a configurar su PIN y opcionalmente su foto.

### Casos de Uso

> "Olvidé mi PIN y no puedo marcar asistencia"

> "Quiero cambiar mi foto de perfil"

> "El reconocimiento facial no me reconoce"

### Campos que Resetea

| Campo | Valor Anterior | Valor Nuevo |
|-------|----------------|-------------|
| `EnrollmentStatus` | `Enrolled` | `Pending` |
| `PinCode` | Hash del PIN | `null` |
| `EnrolledAt` | Fecha de enrollment | `null` |
| `EnrolledBy` | ID de quien enrolló | `null` |

Si se envía `clearPhotos: true`, también resetea:

| Campo | Valor Nuevo |
|-------|-------------|
| `ProfilePhotoUrl` | `null` |
| `ThumbnailUrl` | `null` |
| `PhotoFileHash` | `null` |

### Request

```http
POST /api/personas/{id}/reset-enrollment
Authorization: Bearer {token}
Content-Type: application/json
```

**Body (opcional):**

```json
{
  "clearPhotos": false
}
```

| Parámetro | Tipo | Default | Descripción |
|-----------|------|---------|-------------|
| `clearPhotos` | boolean | `false` | Si es `true`, también borra las fotos de perfil |

### Response (200 OK)

```json
{
  "succeeded": true,
  "personaId": "ee9b9ddb-0c2f-439c-bf5d-75daef40c485",
  "message": "Enrollment reseteado exitosamente. La persona debe completar el proceso de enrollment nuevamente."
}
```

### Qué NO Resetea

- Dispositivo asignado (`DeviceAssignedId`)
- Credenciales (email, password)
- Datos personales
- Roles y permisos

---

## Flujo Post-Reset

### Después de reset-device

1. La persona abre la app en su nuevo dispositivo
2. Se loguea con email/password
3. El sistema registra el nuevo `PhysicalDeviceId`
4. Si ya tiene enrollment completo, puede marcar asistencia inmediatamente

### Después de reset-enrollment

1. La persona abre la app (mismo o nuevo dispositivo)
2. Se loguea con email/password
3. La app detecta `EnrollmentStatus: Pending`
4. Se muestra el flujo de enrollment:
   - Configurar nuevo PIN (4-6 dígitos)
   - Tomar foto de perfil (si aplica al modo del grupo)
5. Al completar, `EnrollmentStatus` cambia a `Enrolled`
6. La persona puede marcar asistencia

---

## Permisos Requeridos

Ambos endpoints requieren autenticación y permisos de administración sobre la persona:

- `SUPER_ADMIN`: puede resetear cualquier persona
- `ADMIN`: puede resetear personas de su tenant
- `DIRECTOR`: puede resetear personas de sus grupos

---

## Ejemplo con cURL

### Reset Device

```bash
curl -X POST "https://api.puntualito.com/api/personas/ee9b9ddb-0c2f-439c-bf5d-75daef40c485/reset-device" \
  -H "Authorization: Bearer {token}"
```

### Reset Enrollment (sin borrar fotos)

```bash
curl -X POST "https://api.puntualito.com/api/personas/ee9b9ddb-0c2f-439c-bf5d-75daef40c485/reset-enrollment" \
  -H "Authorization: Bearer {token}" \
  -H "Content-Type: application/json" \
  -d '{}'
```

### Reset Enrollment (borrando fotos)

```bash
curl -X POST "https://api.puntualito.com/api/personas/ee9b9ddb-0c2f-439c-bf5d-75daef40c485/reset-enrollment" \
  -H "Authorization: Bearer {token}" \
  -H "Content-Type: application/json" \
  -d '{"clearPhotos": true}'
```
