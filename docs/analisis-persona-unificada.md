# Análisis: Cambios Funcionales con Persona Unificada

## Resumen Ejecutivo

La unificación de `User` + `Person` en una sola entidad `Persona` **simplifica** los flujos pero cambia el orden de algunas operaciones.

---

## Comparación de Flujos

### Crear un Grupo

#### ANTES (User + Person separados)

```
1. Admin crea User con rol DIRECTOR
   └─ POST /api/users
      {
        "email": "director@empresa.com",
        "password": "xxx",
        "firstName": "Juan",
        "lastName": "Pérez",
        "roleId": 3  // DIRECTOR
      }
   └─ Respuesta: UserId = "abc-123"

2. Admin crea el Group
   └─ POST /api/groups
      {
        "name": "Operaciones",
        "directorUserId": "abc-123",  // ← Obligatorio
        "leaderUserId": null,          // Opcional
        "modeKey": "SUPERVISOR_ASSISTED"
      }

3. Si quiere líder, primero crear User con rol LEADER
   └─ POST /api/users { ... roleId: 4 }
   └─ Luego PATCH /api/groups/{id} { "leaderUserId": "def-456" }

4. Crear Persons para los trabajadores
   └─ POST /api/persons
      {
        "firstName": "María",
        "lastName": "González",
        "documentNumber": "32456789",
        "groupId": "group-id",
        "userId": null  // Sin login, o vincular a un User existente
      }
```

**Problemas:**
- 2 llamadas mínimo para tener un grupo funcional
- Si el director necesita aparecer en asistencia, hay que crear TAMBIÉN un Person
- Confusión: ¿el director es User o Person? ¿Ambos?

---

#### DESPUÉS (Persona unificada)

```
1. Admin crea Persona con rol DIRECTOR
   └─ POST /api/personas
      {
        "firstName": "Juan",
        "lastName": "Pérez",
        "documentNumber": "28123456",  // Ahora todos tienen documento
        "roleKey": "DIRECTOR",
        "hasCredentials": true,         // ← Checkbox "¿Tiene login?"
        "email": "director@empresa.com",
        "password": "xxx",
        "canMarkOwnAttendance": false   // El director no marca asistencia
      }
   └─ Respuesta: PersonaId = "abc-123"

2. Admin crea el Group
   └─ POST /api/groups
      {
        "name": "Operaciones",
        "directorPersonaId": "abc-123",  // ← Cambió el nombre del campo
        "leaderPersonaId": null,
        "modeKey": "SUPERVISOR_ASSISTED"
      }

3. Crear Personas para los trabajadores
   └─ POST /api/personas
      {
        "firstName": "María",
        "lastName": "González",
        "documentNumber": "32456789",
        "groupId": "group-id",
        "roleKey": "WORKER",
        "hasCredentials": false,        // SUPERVISOR_ASSISTED no necesita login
        "canMarkOwnAttendance": false
      }
```

**Ventajas:**
- Mismo flujo para TODOS (director, líder, worker)
- Una sola entidad, una sola tabla
- El checkbox `hasCredentials` determina si necesita email/password

---

## Matriz de Cambios por Rol

| Rol | Antes | Después | Cambio Principal |
|-----|-------|---------|------------------|
| **SUPER_ADMIN** | User sin Person, sin Tenant | Persona sin Tenant ni Group | Ahora tiene documento (opcional) |
| **ADMIN** | User sin Person (generalmente) | Persona sin Group | Puede tener `canMarkOwnAttendance` |
| **DIRECTOR** | User obligatorio, Person opcional | Persona con `hasCredentials: true` | Ya no necesita Person separado |
| **LEADER** | User obligatorio, Person opcional | Persona, credentials según modo | Simplificado |
| **WORKER Self-Service** | Person con User vinculado | Persona con `hasCredentials: true` | Una sola entidad |
| **WORKER Supervisor** | Person sin User | Persona con `hasCredentials: false` | Sin cambio conceptual |

---

## Cambios en la API

### Endpoints que DESAPARECEN

```
DELETE /api/users          → Reemplazado por /api/personas
DELETE /api/users/{id}     → Reemplazado por /api/personas/{id}
DELETE /api/persons        → Reemplazado por /api/personas
DELETE /api/persons/{id}   → Reemplazado por /api/personas/{id}
```

### Endpoints NUEVOS

```
GET    /api/personas                    → Lista todas las personas
GET    /api/personas/{id}               → Detalle de persona
POST   /api/personas                    → Crear persona (cualquier rol)
PUT    /api/personas/{id}               → Actualizar persona
DELETE /api/personas/{id}               → Soft delete
POST   /api/personas/{id}/credentials   → Agregar/actualizar credenciales
DELETE /api/personas/{id}/credentials   → Remover acceso (hasCredentials = false)
```

### Endpoints que CAMBIAN

```
POST /api/groups
  ANTES: { "directorUserId": "...", "leaderUserId": "..." }
  DESPUÉS: { "directorPersonaId": "...", "leaderPersonaId": "..." }

POST /api/auth/login
  ANTES: Busca en tabla Users
  DESPUÉS: Busca en tabla Personas WHERE hasCredentials = true AND email = ?

GET /api/attendances
  ANTES: Incluía Person con User opcional
  DESPUÉS: Incluye Persona directamente
```

---

## Cambios en el Frontend

### Formulario de Crear Persona (Unificado)

```
┌─────────────────────────────────────────────────────────────┐
│  Crear Nueva Persona                                        │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  DATOS PERSONALES                                           │
│  ─────────────────                                          │
│  Nombre: [_______________]                                  │
│  Apellido: [_______________]                                │
│  Documento: [_______________]                               │
│                                                             │
│  ROL Y GRUPO                                                │
│  ───────────                                                │
│  Rol: [ADMIN ▼] [DIRECTOR ▼] [LEADER ▼] [WORKER ▼]         │
│  Grupo: [Seleccionar...] (oculto si ADMIN/DIRECTOR)         │
│                                                             │
│  ACCESO AL SISTEMA                                          │
│  ─────────────────                                          │
│  ☐ ¿Tiene acceso al sistema? (hasCredentials)               │
│    └─ Si marca, aparece:                                    │
│       ┌─────────────────────────────────────────┐           │
│       │ Email: [_______________]                │           │
│       │ Contraseña: [_______________]           │           │
│       └─────────────────────────────────────────┘           │
│                                                             │
│  ☐ ¿Marca su propia asistencia? (canMarkOwnAttendance)      │
│    └─ Automático TRUE si grupo es SELF_SERVICE              │
│    └─ Pregunta si es SUPERVISOR_ASSISTED                    │
│                                                             │
│  FOTO (solo si grupo es SUPERVISOR_ASSISTED)                │
│  ────                                                       │
│  [Subir foto]                                               │
│                                                             │
│  [Cancelar]                        [Guardar]                │
└─────────────────────────────────────────────────────────────┘
```

### Lógica del Formulario

```typescript
// Reglas automáticas basadas en rol y modo del grupo

if (rol === 'ADMIN' || rol === 'SUPER_ADMIN') {
  // No muestra selector de grupo
  // hasCredentials = true (obligatorio para login)
  // canMarkOwnAttendance = pregunta (checkbox)
}

if (rol === 'DIRECTOR') {
  // No muestra selector de grupo (dirige, no pertenece)
  // hasCredentials = true (necesita login para gestionar)
  // canMarkOwnAttendance = pregunta
}

if (rol === 'LEADER') {
  // Grupo opcional (puede liderar sin pertenecer)
  // hasCredentials = depende de si marca asistencia
  // canMarkOwnAttendance = pregunta
}

if (rol === 'WORKER') {
  // Grupo OBLIGATORIO
  if (grupo.modeKey === 'SELF_SERVICE') {
    // hasCredentials = true (obligatorio)
    // canMarkOwnAttendance = true (automático)
    // No pide foto
  }
  if (grupo.modeKey === 'SUPERVISOR_ASSISTED') {
    // hasCredentials = false (por defecto)
    // canMarkOwnAttendance = false
    // Pide foto OBLIGATORIA
  }
}
```

---

## Flujo Completo: Configurar una Empresa desde Cero

### ANTES (confuso)

```
1. Se crea Tenant "ACME Corp"
2. Se crea User admin@acme.com con rol ADMIN
   └─ ¿Este admin tiene Person? No claro.

3. Admin quiere crear grupo "Ventas"
   └─ Necesita primero un Director
   └─ Crea User director@acme.com con rol DIRECTOR
   └─ Ahora sí puede crear el Group

4. Admin quiere que el Director aparezca en reportes de asistencia
   └─ Tiene que crear TAMBIÉN un Person vinculado al User
   └─ Confusión: ¿dónde pongo los datos? ¿User o Person?

5. Admin crea trabajadores
   └─ Si es Self-Service: Crear Person + User + vincularlos
   └─ Si es Supervisor: Crear solo Person
```

### DESPUÉS (claro)

```
1. Se crea Tenant "ACME Corp"
   └─ Automáticamente se crea Persona admin con:
      - hasCredentials: true
      - rol: ADMIN
      - canMarkOwnAttendance: false

2. Admin crea Persona "Juan Pérez" con rol DIRECTOR
   └─ hasCredentials: true (para que pueda loguearse)
   └─ canMarkOwnAttendance: false (no marca asistencia)

3. Admin crea Group "Ventas"
   └─ directorPersonaId: Juan Pérez
   └─ modeKey: SUPERVISOR_ASSISTED

4. Admin crea trabajadores
   └─ Todos son Personas
   └─ hasCredentials: false (supervisor marca por ellos)
   └─ Sube foto de cada uno

5. Si luego quiere que un worker tenga login:
   └─ Edita la Persona
   └─ Marca "hasCredentials: true"
   └─ Agrega email y password
   └─ ¡Listo! No hay que crear entidad nueva
```

---

## Preguntas Frecuentes

### ¿El Director pertenece al grupo?

**NO.** El Director **DIRIGE** el grupo pero no **PERTENECE** a él.

```
Group.directorPersonaId  → Persona que DIRIGE (relación de gestión)
Persona.groupId          → Grupo al que PERTENECE (relación de membresía)
```

Un Director puede:
- Dirigir múltiples grupos (via Group.directorPersonaId)
- No pertenecer a ningún grupo (Persona.groupId = NULL)
- Opcionalmente marcar su propia asistencia (canMarkOwnAttendance)

### ¿Puedo convertir un Worker en Leader?

**SÍ.** Solo cambias el rol:

```
PATCH /api/personas/{id}
{
  "roleKey": "LEADER",
  "groupId": null  // Ya no pertenece, ahora lidera
}
```

### ¿Qué pasa si borro las credenciales de alguien?

La Persona sigue existiendo, solo pierde acceso:

```
DELETE /api/personas/{id}/credentials
// Resultado: hasCredentials = false, email = null, password = null
// La persona sigue en el sistema, sigue en reportes de asistencia
```

### ¿Cómo manejo la migración de datos existentes?

Ver script de migración en el plan. Básicamente:
1. Usuarios sin Person → Persona con hasCredentials=true
2. Persons con User → Persona unificada
3. Persons sin User → Persona con hasCredentials=false

---

## Resumen de Cambios en Base de Datos

### Tablas que DESAPARECEN
- `Users`
- `UserRoles`
- `Persons`

### Tablas NUEVAS
- `Personas` (unifica Users + Persons)
- `PersonaRoles` (reemplaza UserRoles)

### Tablas que CAMBIAN
- `Groups`:
  - `DirectorUserId` → `DirectorPersonaId`
  - `LeaderUserId` → `LeaderPersonaId`
- `Attendances`:
  - `PersonId` → `PersonaId` (o se mantiene nombre)

---

## Conclusión

| Aspecto | Antes | Después |
|---------|-------|---------|
| Entidades para crear director | 1-2 (User + Person opcional) | 1 (Persona) |
| Entidades para crear worker | 1-2 (Person + User opcional) | 1 (Persona) |
| Queries para obtener datos completos | 2-3 JOINs | 1 tabla |
| Confusión User vs Person | Alta | Ninguna |
| Flexibilidad para cambiar acceso | Crear/eliminar User | Toggle hasCredentials |

**El cambio principal es conceptual:** Ya no hay "usuarios" y "personas". Solo hay **Personas**, algunas con credenciales de acceso y otras sin ellas.
