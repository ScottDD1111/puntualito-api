# Integracion con Dispositivos Biometricos

## Que es?

Puntualito puede recibir marcaciones de asistencia desde dispositivos biometricos fisicos (relojes de huella, lectores faciales, etc.) como ZKTeco, Anviz y otros. Los dispositivos envian las marcaciones automaticamente al servidor via HTTP, sin necesidad de la app movil.

---

## Como funciona?

```
Empleado pone el dedo en el reloj
        |
        v
Dispositivo ZKTeco envia HTTP POST al servidor de Puntualito
        |
        v
Puntualito recibe la marca, identifica a la persona por su PIN (EmployeeNumber)
        |
        v
Crea el registro de asistencia y recalcula el resumen del dia
        |
        v
La marca aparece en el historial de asistencias como cualquier otra
```

---

## Protocolo ICLOCK (ZKTeco)

Los dispositivos ZKTeco usan el protocolo ICLOCK para comunicarse:

### 1. Handshake (el dispositivo se presenta)

```
GET /api/webhook/iclock/cdata?SN=SERIAL-DEL-DISPOSITIVO&options=all
```

El servidor responde con la configuracion del protocolo. Esto pasa automaticamente cuando el dispositivo se conecta.

### 2. Push de asistencia (el dispositivo envia marcas)

```
POST /api/webhook/iclock/cdata?SN=SERIAL&table=ATTLOG&Stamp=9999&key=API-KEY
Content-Type: text/plain

1001	2026-04-07 08:50:00	0	1	0	0
1004	2026-04-07 08:55:00	0	1	0	0
```

Cada linea es un registro con campos separados por tabs:
- **PIN**: Numero de empleado (EmployeeNumber en Puntualito)
- **Timestamp**: Fecha y hora del marcaje
- **Status**: 0 = Entrada, 1 = Salida
- **Verify**: 1 = Huella, 2 = Tarjeta, 3 = Codigo, 4 = Facial

El servidor responde `OK` y procesa las marcas.

---

## Endpoint JSON Generico (otros dispositivos)

Para dispositivos que no usan ICLOCK, hay un endpoint JSON:

```
POST /api/webhook/attendance
Content-Type: application/json
X-Device-Key: API-KEY-DEL-DISPOSITIVO

{
  "serialNumber": "DEVICE-001",
  "records": [
    {
      "pin": "1001",
      "timestamp": "2026-04-07T08:50:00",
      "type": "checkin",
      "verifyMethod": "fingerprint"
    }
  ]
}
```

---

## Configuracion paso a paso

### 1. Registrar el dispositivo en Puntualito

Ir a **Dispositivos → Nuevo Dispositivo** y completar:
- Nombre (ej: "Reloj Entrada Planta")
- Numero de Serie (SN) — se encuentra en el menu del dispositivo
- Grupo — a que grupo pertenecen los empleados que marcan ahi
- Zona Horaria — del lugar donde esta el dispositivo

Se genera automaticamente una API Key.

### 2. Configurar el EmployeeNumber de cada persona

Cada persona que va a marcar en el dispositivo necesita tener un **Numero de Empleado** (EmployeeNumber) en Puntualito. Este numero debe coincidir con el PIN que tiene asignado en el dispositivo.

Ir a **Personas → [nombre] → Editar** y completar el campo "Nro de Empleado".

### 3. Configurar el dispositivo ZKTeco

En el menu del dispositivo:
1. Ir a **Comm. → Cloud Server Setting**
2. **Server Address**: poner la URL del webhook (se muestra en el panel de detalle del dispositivo en Puntualito)
3. **Port**: 443
4. Habilitar **Push**

### 4. Cargar empleados en el dispositivo

Cada empleado debe estar registrado en el dispositivo con:
- **PIN**: el mismo EmployeeNumber que tiene en Puntualito
- **Huella/Rostro**: registrar la biometria en el dispositivo

---

## Panel de administracion

En **Dispositivos** el admin puede:

- **Ver listado**: nombre, SN, grupo, estado online/offline, ultima sincronizacion, alertas
- **Ver detalle rapido**: URL del webhook y API Key con boton de copiar
- **Ver logs**: registros raw recibidos del dispositivo (cuantos procesados, cuantos con error)
- **Ver PINs no mapeados**: si el dispositivo manda un PIN que no existe en Puntualito, queda registrado aca para que el admin lo corrija
- **Crear/editar/archivar dispositivos**

---

## Seguridad

- **API Key por dispositivo**: cada dispositivo tiene una clave unica que se valida en cada request
- **Solo dispositivos registrados**: si llega un push de un SN no registrado, se rechaza
- **Idempotencia**: si el dispositivo reenvia las mismas marcas (cosa que hacen seguido), no se duplican. Se usa un hash SHA256 de cada linea para detectar duplicados

---

## Procesamiento

### Flujo interno

1. Llega el push HTTP del dispositivo
2. Se guarda el raw log completo en la tabla `DeviceRawLogs` (para auditoria)
3. Se parsea cada linea:
   - Si el formato es invalido → se loggea el error y se sigue con la siguiente
   - Si el hash ya existe → se ignora (duplicado)
   - Si el PIN no se encuentra → se guarda en `UnmatchedDeviceLogs`
   - Si todo OK → se crea el registro de Attendance
4. Se marcan los dias afectados como "dirty"
5. Se recalculan los DailyAttendanceSummaries de esos dias
6. Se responde `OK` al dispositivo

### Tolerancia a errores

- Si 1 de 100 registros falla, los otros 99 se procesan igual
- El dispositivo siempre recibe `OK` para que no reenvie
- Los errores quedan loggeados en el raw log para que el admin los vea

### Clock Drift Detection

Si el reloj del dispositivo esta desfasado mas de 5 minutos respecto al servidor, se activa una alerta en el panel. El admin ve "Desfase detectado" y puede corregir el reloj del dispositivo.

---

## Mapeo de campos

| Dispositivo ZKTeco | Puntualito |
|---|---|
| SN (serial number) | Device.PhysicalDeviceId |
| PIN | Persona.EmployeeNumber |
| Timestamp | Attendance.Timestamp (hora local) |
| Status 0/1 | CheckIn / CheckOut |
| Verify 1/2/3/4 | Fingerprint / Card / Code / Face |

---

## Tablas de base de datos

### DeviceRawLogs
Todo lo que llega del dispositivo se guarda sin procesar:
- DeviceSerialNumber, TableType, RawBody
- ReceivedAt, Processed, ProcessedCount, ErrorCount, ErrorDetails

### UnmatchedDeviceLogs
PINs que no se pudieron mapear a una persona:
- Pin, DeviceTimestamp, Reason (PIN_NOT_FOUND)
- Resolved (si el admin ya lo corrigio)

### DirtySummaries
Cola de dias que necesitan recalcularse despues de recibir marcas:
- PersonaId, WorkDate

---

## Dispositivos compatibles

### Protocolo ICLOCK (nativo):
- ZKTeco (todos los modelos con push HTTP)
- Anviz (modelos compatibles)
- Otros fabricantes que implementen ICLOCK/ADMS

### Endpoint JSON generico:
- Cualquier dispositivo o sistema que pueda hacer HTTP POST con JSON
- ERPs, sistemas de RRHH de terceros
- Integraciones custom

---

## Troubleshooting

**El dispositivo no aparece online:**
- Verificar que la URL del webhook esta bien configurada en el dispositivo
- Verificar que el puerto 443 esta abierto
- Revisar la API Key

**Las marcas no aparecen:**
- Revisar los logs del dispositivo en el panel (Dispositivos → icono de documento)
- Si hay errores de formato, el dispositivo puede estar mandando datos corruptos
- Si hay PINs no mapeados, falta asignar el EmployeeNumber a la persona

**Duplicados:**
- No deberian pasar gracias al hash de idempotencia
- Si pasan, revisar si hay registros con el mismo timestamp pero diferente contenido de linea

**Reloj desfasado:**
- El panel muestra una alerta si el reloj del dispositivo esta desfasado
- Corregir la hora/fecha en el menu del dispositivo
