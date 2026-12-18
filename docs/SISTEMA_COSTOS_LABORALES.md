# Sistema de Costos Laborales — Guia de Configuracion

## Resumen

El sistema calcula cuanto se le paga a cada persona en base a dos conceptos:

1. **Tarifa Horaria** — cuanto vale la hora de trabajo de una persona
2. **Multiplicador de Turno** — cuanto mas se paga por trabajar en cierto horario

Ambos se combinan multiplicativamente. Si no se configura nada extra, todo se paga al rate base sin recargos.

---

## Concepto 1: Tarifa Horaria

### Que es

Es el valor monetario que se paga por hora de trabajo. Se configura en **Admin > Tarifas por Hora**.

### Campos

| Campo | Descripcion | Ejemplo |
|---|---|---|
| Nivel de aplicacion | A quien aplica la tarifa | Tenant, Grupo, Categoria, Persona |
| Tarifa por hora | Monto por hora | $2,500 |
| Moneda | Divisa | ARS, USD, EUR |
| Tipo de tarifa | Clasificacion | Regular, Horas Extra, Fin de Semana, Feriado |
| Vigente desde | Cuando empieza a aplicar | 2026-01-01 |
| Vigente hasta | Cuando deja de aplicar (opcional) | 2026-12-31 o vacio para indefinida |
| Descripcion | Nota libre | "Tarifa para desarrolladores senior" |
| Configurar horas extra | Toggle opcional de overtime | Ver seccion abajo |

### Jerarquia de resolucion

Cuando el sistema necesita calcular el pago de una persona, busca la tarifa mas especifica que aplique:

```
1. Persona (mas especifica)
2. Categoria de Empleado
3. Grupo
4. Tenant (mas general)
```

**Ejemplo**: Si Juan tiene una tarifa asignada directamente, se usa esa. Si no tiene, el sistema busca si su categoria (ej: "Senior") tiene tarifa. Si tampoco, busca la tarifa del grupo al que pertenece. Si nada, usa la tarifa default del tenant.

### Overtime (Horas Extra) integrado

Cada tarifa puede opcionalmente tener una politica de horas extra. Se activa con el toggle "Configurar horas extra" en el formulario:

| Campo | Descripcion | Ejemplo |
|---|---|---|
| Despues de (minutos) | Threshold a partir del cual se considera overtime | 480 (= 8 horas) |
| Multiplicador OT | Factor que se aplica al rate base por las horas extra | 1.5 |

**Importante**: El overtime viaja junto con la tarifa y se resuelve con la misma jerarquia. Si configuras overtime en la tarifa del grupo, aplica a todos los del grupo. Si una persona tiene su propia tarifa con overtime diferente, se respeta la de ella.

---

## Concepto 2: Multiplicador de Turno

### Que es

Es un factor que indica cuanto mas se paga por trabajar en un tipo de turno especifico. Se configura en **Admin > Turnos**, dentro de cada plantilla de turno.

### Presets disponibles

| Preset | Multiplicador | Uso tipico |
|---|---|---|
| Normal | 1.0x | Turno diurno estandar |
| Nocturno | 1.3x | Turno de noche |
| Extendido | 1.5x | Jornada larga o guardia |
| Feriado | 2.0x | Dia feriado |
| Personalizado | Cualquier valor | Casos especiales |

### Diferencia con la tarifa

- **Tarifa** = cuanto vale la hora de **una persona** (depende de quien es)
- **Multiplicador** = cuanto mas vale **ese horario** (depende de cuando trabaja)

Son conceptos independientes que se combinan.

---

## Como se calcula el pago

### Formula general

```
Pago Regular  = tarifaBase x multiplicadorTurno x horasRegulares
Pago Overtime = tarifaBase x multiplicadorTurno x multiplicadorOT x horasExtra
Pago Total    = Pago Regular + Pago Overtime
```

### Ejemplo completo

**Configuracion:**
- Juan pertenece al Grupo "Operaciones"
- Tarifa del grupo: $2,000/h (ARS), con overtime despues de 480 min a 1.5x
- Turno asignado: Nocturno (1.3x)
- Juan trabajo 600 minutos (10 horas)

**Calculo:**

```
Tarifa base:            $2,000/h
Multiplicador turno:    1.3x (nocturno)
Threshold overtime:     480 min (8h)
Multiplicador OT:       1.5x

Minutos regulares:      480 min → 8 horas
Minutos overtime:       120 min → 2 horas

Rate regular efectivo:  $2,000 x 1.3 = $2,600/h
Rate overtime efectivo: $2,000 x 1.3 x 1.5 = $3,900/h

Pago regular:   8h x $2,600 = $20,800
Pago overtime:  2h x $3,900 = $7,800
                              --------
Total:                        $28,600
```

### Ejemplo sin overtime

Si la tarifa no tiene overtime configurado y el turno es normal (1.0x):

```
Tarifa base: $2,000/h
Multiplicador turno: 1.0x
Trabajo 10 horas

Pago = $2,000 x 1.0 x 10h = $20,000
```

Todo se paga igual. Sin recargos, sin splits. Comportamiento por defecto.

---

## Guia paso a paso

### Paso 1: Crear tarifa base del tenant

1. Ir a **Admin > Tarifas por Hora**
2. Click en **Crear Tarifa**
3. Nivel: **Todo el Tenant (Default)**
4. Tarifa por hora: el valor base (ej: $1,500)
5. Moneda: ARS
6. Tipo: Regular
7. Vigente desde: fecha de inicio
8. Guardar

Esta tarifa aplica como fallback para cualquier persona que no tenga una tarifa mas especifica.

### Paso 2 (opcional): Crear tarifas por grupo o categoria

Si un grupo o categoria tiene un rate diferente:

1. Crear nueva tarifa
2. Nivel: **Un Grupo Especifico** o **Una Categoria de Empleados**
3. Seleccionar el grupo/categoria
4. Completar tarifa y guardar

### Paso 3 (opcional): Configurar overtime

En cualquier tarifa (tenant, grupo, categoria o persona):

1. Editar la tarifa o crear una nueva
2. Activar toggle **Configurar horas extra**
3. Despues de: 480 minutos (8 horas)
4. Multiplicador: 1.5
5. Guardar

### Paso 4 (opcional): Configurar multiplicador de turno

1. Ir a **Admin > Turnos**
2. Crear o editar un turno
3. En **Multiplicador de Tarifa**, seleccionar el preset o ingresar valor personalizado
4. Guardar

### Paso 5: Ver reportes

1. Ir a **Admin > Reportes > Costos Laborales**
2. Seleccionar rango de fechas y grupo (opcional)
3. El reporte muestra para cada persona:
   - Horas trabajadas
   - Tarifa aplicada y su origen (Tenant/Grupo/Categoria/Persona)
   - Total a pagar

---

## Escenarios comunes

### Empresa simple (todos ganan igual)

Solo necesitas una tarifa a nivel Tenant. No configures overtime ni multiplicadores de turno.

### Empresa con categorias (Junior, Semi-Senior, Senior)

1. Crear categorias en Admin > Categorias de Empleados
2. Asignar categorias a personas
3. Crear una tarifa por cada categoria

### Empresa con turnos rotativos

1. Crear plantillas de turno con sus multiplicadores (Diurno 1.0x, Nocturno 1.3x)
2. Crear una tarifa base a nivel Tenant o Grupo
3. El sistema aplica el multiplicador segun el turno asignado cada dia

### Persona con tarifa especial

1. Crear tarifa a nivel Persona
2. Seleccionar la persona
3. Esta tarifa tiene prioridad sobre cualquier otra

### Overtime diferente por grupo

1. Grupo "Fabrica": tarifa $1,800/h, overtime despues de 480 min a 1.5x
2. Grupo "Oficina": tarifa $2,500/h, overtime despues de 540 min a 1.25x
3. Cada grupo tiene su propia regla

---

## Preguntas frecuentes

**Si no configuro overtime, que pasa?**
Nada. Todas las horas se pagan al rate base (tarifa x multiplicador de turno). Sin splits.

**Puedo tener overtime diferente para una persona vs su grupo?**
Si. Crea una tarifa a nivel Persona con su propio overtime. La tarifa personal tiene prioridad.

**El multiplicador de turno afecta al overtime?**
Si. Se stackean multiplicativamente. Nocturno (1.3x) + overtime (1.5x) = 1.3 x 1.5 = 1.95x sobre la tarifa base.

**Puedo cambiar la tarifa en el medio del mes?**
Si. Usa las fechas de vigencia. La tarifa vieja sigue aplicando hasta su fecha de fin, y la nueva empieza desde su fecha de inicio.

**Que pasa si no hay ninguna tarifa configurada?**
El sistema no puede calcular costos. El reporte mostrara $0 para esas personas.
