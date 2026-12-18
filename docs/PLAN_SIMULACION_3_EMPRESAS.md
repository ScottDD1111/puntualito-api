# PLAN DE SIMULACION: 3 Empresas + Motor de Testing

## Objetivo

Crear un motor de simulacion automatizado que:
- Levante 3 empresas con datos realistas
- Genere 2 semanas de operacion (marcaciones, overtime, ausencias)
- Pruebe la API publica como un cliente real
- Inyecte caos (duplicados, datos corruptos, orden incorrecto, fallas de red)
- Verifique resultados automaticamente (via DB + via API)
- Mida performance (latencia p50/p95/p99, throughput)
- Reporte bugs y metricas
- Sea determinista y reproducible (seed-based random)
- Escale con `--scale=N` para stress testing

---

## ARQUITECTURA DEL MOTOR

```
puntualito-simulator/
├── config/
│   ├── constructora.json
│   ├── techflow.json
│   └── clinica.json
├── src/
│   ├── run-all.ts             # Ejecutar todo
│   ├── setup.ts               # Fase 1: Crear tenants, personas, turnos
│   ├── simulator.ts           # Fase 2: Generar marcaciones dia a dia
│   ├── api-client.ts          # Fase 3: Probar API publica
│   ├── chaos.ts               # Fase 4: Chaos testing
│   ├── verifier.ts            # Fase 5: Verificar resultados (DB + API)
│   ├── stress.ts              # Fase 6: Stress testing (--scale=N)
│   ├── reporter.ts            # Generar reporte final
│   └── cleanup.ts             # Limpiar datos de simulacion
├── utils/
│   ├── http.ts                # Wrapper con retry, timeout, latencia, fallas simuladas
│   ├── random.ts              # Seeded random para reproducibilidad
│   ├── db.ts                  # Conexion a DB para verificacion interna
│   ├── logger.ts              # Log estructurado por evento (timeline)
│   └── perf.ts                # Medicion de latencia p50/p95/p99
├── results/
│   ├── report-YYYY-MM-DD.json
│   └── timeline-YYYY-MM-DD.jsonl  # Eventos para debugging
├── package.json
└── README.md
```

**Stack:** Node.js + TypeScript + axios
**Ejecutar:** `npx tsx src/run-all.ts` o `npx tsx src/run-all.ts --scale=10 --chaos`

---

## DETERMINISMO (Seeded Random)

Cada operacion aleatoria usa un seed derivado del contexto:

```typescript
// utils/random.ts
class SeededRandom {
  constructor(seed: string) { ... }
  next(): number { ... }                    // 0-1
  between(min: number, max: number): number // min-max
  chance(probability: number): boolean      // true con N% probabilidad
  pick<T>(array: T[]): T                   // elegir uno del array
}

// Uso:
const rng = new SeededRandom("constructora-day-3-person-2002");
const arrivalOffset = rng.between(-10, 5); // siempre da el mismo resultado
```

Mismo seed → mismos datos → bugs reproducibles.

---

## TIMELINE LOGGING

Cada evento se loguea en formato estructurado:

```typescript
// utils/logger.ts
interface TimelineEvent {
  timestamp: string;
  tenant: string;
  person: string;
  event: "CHECK_IN" | "CHECK_OUT" | "ABSENT" | "API_CALL" | "WEBHOOK" | "ERROR" | "CHAOS";
  source: "simulator" | "webhook" | "api" | "chaos";
  details: Record<string, any>;
  requestId?: string;
  latencyMs?: number;
}
```

Se guarda en `results/timeline-YYYY-MM-DD.jsonl` (una linea por evento).
Permite reconstruir exactamente que paso y en que orden.

---

## HTTP CLIENT CON FALLAS SIMULADAS

```typescript
// utils/http.ts
interface HttpClientOptions {
  simulateNetworkIssues: boolean;  // activar fallas
  failRate: number;                // 10% de requests fallan
  timeoutRate: number;             // 5% timeout
  duplicateRate: number;           // 2% se envian 2 veces (retry del dispositivo)
  retryAttempts: number;           // reintentar N veces en caso de falla
  retryDelayMs: number;
}

// Cada request mide latencia:
const start = performance.now();
const response = await axios(config);
const latencyMs = performance.now() - start;
perfCollector.record(endpoint, latencyMs);
```

---

## MEDICION DE PERFORMANCE

```typescript
// utils/perf.ts
class PerfCollector {
  record(endpoint: string, latencyMs: number): void;
  getStats(endpoint: string): {
    count: number;
    p50: number;
    p95: number;
    p99: number;
    avg: number;
    max: number;
  };
  getAllStats(): Record<string, Stats>;
}
```

Al final del reporte muestra:

```
PERFORMANCE:
  POST /webhook/iclock/cdata    p50=120ms  p95=450ms  p99=890ms  (150 calls)
  GET  /api/v1/tenant           p50=45ms   p95=120ms  p99=200ms  (3 calls)
  GET  /api/v1/labor-costs      p50=350ms  p95=800ms  p99=1200ms (3 calls)
  GET  /api/v1/persons          p50=60ms   p95=150ms  p99=250ms  (6 calls)
```

---

## LAS 3 EMPRESAS

### EMPRESA 1: "Constructora del Sur" (Uruguay)
- **15 empleados**, 3 grupos (Obra Centro, Obra Norte, Oficina)
- **Timezone:** America/Montevideo (UTC-3)
- **Turno obra:** 07:00-15:00, break 30 min, tolerancia 10 min
- **Turno oficina:** 09:00-18:00, break 60 min, tolerancia 15 min
- **Overtime:** Pagar con aprobacion, minimo 30 min
- **Dispositivo:** 1 ZKTeco en obra
- **Tarifas:** UYU 250-400/hora
- **Comportamiento:** obreros con overtime frecuente, ausencias por lluvia los lunes

### EMPRESA 2: "TechFlow Solutions" (Mexico)
- **8 empleados**, 2 grupos (Desarrollo, Soporte)
- **Timezone:** America/Mexico_City (UTC-6)
- **Turno dev:** 09:00-18:00, tolerancia 30 min (flexible)
- **Turno soporte:** 08:00-17:00, tolerancia 10 min
- **Overtime:** Pagar automaticamente, minimo 0
- **Dispositivo:** ninguno (solo app movil)
- **Tarifas:** MXN 200-450/hora
- **Comportamiento:** devs llegan tarde y se quedan mucho, uno olvida marcar salida

### EMPRESA 3: "Clinica Santa Rosa" (Argentina)
- **20 empleados**, 4 grupos (Enf. Manana, Tarde, Noche, Admin)
- **Timezone:** America/Argentina/Buenos_Aires (UTC-3)
- **Turno manana:** 06:00-14:00, tolerancia 5 min
- **Turno tarde:** 14:00-22:00, tolerancia 5 min
- **Turno noche:** 22:00-06:00 (cruza medianoche), tolerancia 5 min
- **Overtime:** Pagar con aprobacion, minimo 15 min
- **Dispositivos:** 2 ZKTeco
- **Tarifas:** ARS 2800-3500/hora, noche x2.0
- **Comportamiento:** muy puntuales, cambios de turno con overlap, sabados

---

## FASES DE EJECUCION

### FASE 1: Setup (`setup.ts`)

Para cada empresa:
1. Crear tenant via Super Admin API
2. Crear admin con credenciales, login, obtener JWT
3. Crear grupos con leader/director
4. Crear personas con roles y EmployeeNumber
5. Crear turnos (ShiftTemplates)
6. Asignar turnos a grupos (lun-vie, + sabado para clinica)
7. Crear tarifas por persona/grupo
8. Registrar dispositivos
9. Crear API key
10. Guardar todo en `state.json`

### FASE 2: Simulacion (`simulator.ts`)

Para cada dia (10 dias habiles):
  Para cada empresa:
    Para cada persona:
      1. Seed: `"${tenantCode}-day-${dayNum}-person-${empNo}"`
      2. Determinar comportamiento:
         - 85% trabaja normal
         - 5% ausente
         - 5% llega tarde (15-45 min)
         - 3% se va temprano
         - 2% olvida marcar salida
      3. Generar checkIn/checkOut con offsets aleatorios (seeded)
      4. Decidir fuente: webhook (70%) o SQL directo (30%)
      5. Si webhook: POST via http.ts (con fallas simuladas)
      6. Si SQL: INSERT directo
      7. Log en timeline
      8. Recalcular summary

### FASE 3: API Client (`api-client.ts`)

Para cada empresa:
1. Verificar /tenant (nombre, timezone)
2. Verificar /groups (cantidad)
3. Verificar /persons (cantidad, datos)
4. Verificar /attendance-summaries (datos existen)
5. Verificar /labor-costs (dias trabajados, costos, moneda)
6. Verificar /devices
7. **Aislamiento:** key de empresa A no ve datos de empresa B
8. **Paginacion:** pageSize=3, verificar totalPages
9. **updatedSince:** dos requests, segunda devuelve <= primera
10. **Scope limitado:** key con solo read:tenant, intentar /persons → 403
11. **Verificacion dual:** comparar datos API vs datos DB

### FASE 4: Chaos Testing (`chaos.ts`)

14 tests:

| # | Test | Que hace | Que verifica |
|---|------|----------|-------------|
| 1 | Duplicados | Misma marca 5 veces via webhook | Solo 1 Attendance creada |
| 2 | Orden incorrecto | Checkout antes de checkin | Summary coherente |
| 3 | PIN inexistente | PIN "9999" via webhook | UnmatchedDeviceLog creado |
| 4 | Device no registrado | SN "FAKE-001" | 404 |
| 5 | API key expirada | Key con expiracion pasada | 401 EXPIRED_API_KEY |
| 6 | API key revocada | Crear, revocar, usar | 401 INVALID_API_KEY |
| 7 | Rate limiting | 200 requests en 10 seg | Headers X-RateLimit-* |
| 8 | Datos corruptos | Body con tabs faltantes, vacio, caracteres raros | Server OK, loggea error |
| 9 | Timezone edge | 23:59 MX = 05:59 UTC dia siguiente | WorkDate correcto |
| 10 | Doble marca mismo segundo | 2 checkins en 1 seg | Toma el primero |
| 11 | Persona archivada | Marcar via webhook | No crea Attendance |
| 12 | Cambio de grupo | Checkin grupo A, cambiar, checkout grupo B | Summary coherente |
| 13 | Concurrencia | 3 devices simultaneos | Sin race conditions |
| 14 | Sin API key | Request sin header | 401 |
| 15 | Timeout simulado | Request con 10s delay | Retry funciona |
| 16 | Retry duplicado | Falla, reintenta, llega 2 veces | Idempotencia |

### FASE 5: Verificacion (`verifier.ts`)

**Via DB (internal):**
- Aislamiento: personas por tenant matchean config
- Summaries: no hay tiempos negativos, MinutesWorked <= 24*60
- Costos: TotalEarnings >= 0, Regular + OT = Total
- Idempotencia: no hay Attendances duplicadas (mismo hash)
- Timezone: Timestamps en UTC

**Via API (external, lo que ve el cliente):**
- Mismas verificaciones pero consultando la API publica
- Compara resultados DB vs API → deben ser iguales

### FASE 6: Stress Testing (`stress.ts`)

Activar con `--scale=N`:
- `--scale=1`: 43 personas, ~430 marcas (default)
- `--scale=5`: 215 personas, ~2150 marcas
- `--scale=10`: 430 personas, ~4300 marcas
- `--scale=50`: 2150 personas, ~21500 marcas

Multiplica las personas de cada grupo (clona con nombres generados).
Mide: throughput, latencia, errores, locks, timeouts.

---

## REPORTE FINAL

```
============================================================
PUNTUALITO SIMULATION REPORT
============================================================
Date: 2026-04-08
Duration: 2m 35s
Seed: "simulation-2026-04-08"
Scale: 1x (43 persons, 430 attendances)

TENANTS:
  Constructora del Sur (UY)  15 persons  150 marks  92.5% attendance  UYU 875,000
  TechFlow Solutions (MX)     8 persons   80 marks  88.0% attendance  MXN 245,000
  Clinica Santa Rosa (AR)    20 persons  200 marks  95.0% attendance  ARS 4,200,000

CHAOS TESTS: 14/16 passed
  [FAIL] Rate limiting not enforced (no 429 returned)
  [FAIL] Checkout before checkin: negative minutes in summary

API TESTS: 11/11 passed
  Tenant isolation: PASS
  Pagination: PASS
  Scope validation: PASS
  updatedSince: PASS
  Dual verification (DB vs API): PASS

PERFORMANCE:
  POST /webhook/iclock/cdata    p50=120ms  p95=450ms  p99=890ms
  GET  /api/v1/labor-costs      p50=350ms  p95=800ms  p99=1200ms
  GET  /api/v1/attendance-sum   p50=180ms  p95=400ms  p99=700ms

BUGS FOUND: 2
  [HIGH] Rate limiting not enforced - no 429 returned after 200 requests
  [MED]  Checkout before checkin produces negative MinutesWorked

NETWORK SIMULATION:
  Total requests: 512
  Simulated failures: 48 (9.4%)
  Retries: 52
  Duplicate sends: 12
  All duplicates correctly rejected: YES

SUGGESTIONS:
  - Implement real rate limiting middleware
  - Handle negative minutes gracefully
============================================================
```

---

## EJECUCION

```bash
# Setup + simular + verificar (completo)
npx tsx src/run-all.ts

# Solo chaos testing
npx tsx src/chaos.ts

# Stress test con 10x escala
npx tsx src/run-all.ts --scale=10

# Con fallas de red simuladas
npx tsx src/run-all.ts --chaos

# Todo junto
npx tsx src/run-all.ts --scale=5 --chaos

# Limpiar y repetir
npx tsx src/cleanup.ts && npx tsx src/run-all.ts

# Reproducir un run especifico
npx tsx src/run-all.ts --seed="simulation-2026-04-08"
```

---

## METRICAS DE EXITO

| Test | Criterio | Peso |
|------|----------|------|
| Multitenancy | 0 cruces de datos | Critico |
| Timezone MX/UY/AR | Timestamps correctos | Critico |
| Turno nocturno | 22:00-06:00 calcula bien | Critico |
| Idempotencia | 0 duplicados | Critico |
| API aislamiento | Tenant A no ve tenant B | Critico |
| Costos correctos | Moneda y monto correcto por tenant | Alto |
| Datos corruptos | Server no crashea | Alto |
| API scopes | 403 cuando no tiene scope | Alto |
| Concurrencia | Sin race conditions | Alto |
| Performance p95 | < 1 segundo | Medio |
| Stress 10x | Sin errores | Medio |
| Rate limiting | Headers correctos | Bajo |
