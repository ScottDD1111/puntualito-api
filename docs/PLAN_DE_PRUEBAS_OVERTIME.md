# PLAN DE PRUEBAS - Sistema de Overtime y Tolerancia

**Fecha:** Marzo 2026
**Tenant:** PRUEBA (601f03bc-40f8-46e0-ac10-92446b5fe9fd)
**Turno:** Turno dia 09:00-18:00, break 60 min
**Personas:** Pepe Pedro, Maximiliano Diaz
**Config actual:** OT habilitado, minimo 30 min, requiere aprobacion, PaymentMode=RequiresApproval

---

## PREPARACION

### Paso 0: Limpiar datos de prueba anteriores

Ejecutar en consola del browser (logueado como admin):

```js
var t = JSON.parse(localStorage.getItem("auth-storage")).state.token
var u = "https://puntualito-backend-a5cqfrd9ahe7c7h8.canadacentral-01.azurewebsites.net"
```

---

## PRUEBA 1: Tolerancia no afecta overtime

**Objetivo:** Verificar que la tolerancia solo afecta puntualidad, no overtime.

**Escenario:** Pepe llega 08:55, sale 18:20
- Esperado: OT Pre = 5 min, OT Post = 20 min, Total = 25 min
- Puntualidad: Puntual (08:55 esta dentro de tolerancia)

**Recalcular:**
```js
fetch(u + "/api/attendance-summaries/1a5f426b-aa29-47f4-a58f-fd4f4f6149ee/recalculate?date=2026-03-11", {method: "POST", headers: {"Authorization": "Bearer " + t}}).then(function(r){return r.json()}).then(function(d){console.log("OT Pre:", d.summary.minutesOvertimePre, "OT Post:", d.summary.minutesOvertimePost, "Total:", d.summary.minutesOvertime, "Puntual:", d.summary.wasOnTime, "Tarde:", d.summary.wasLate)})
```

**Validar:**
- [ ] `minutesOvertimePre = 5`
- [ ] `minutesOvertimePost = 20`
- [ ] `minutesOvertime = 25`
- [ ] `wasOnTime = true`
- [ ] `wasLate = false`

---

## PRUEBA 2: Overtime sobre umbral minimo

**Objetivo:** Verificar que overtime >= 30 min genera payable y queda pendiente.

**Escenario:** Maxi llega 08:50, sale 18:45
- Esperado: OT Pre = 10, OT Post = 45, Total = 55, Payable = 55

**Recalcular:**
```js
fetch(u + "/api/attendance-summaries/a73bbe3f-b2af-4c0e-bccd-00a5d84c0e14/recalculate?date=2026-03-11", {method: "POST", headers: {"Authorization": "Bearer " + t}}).then(function(r){return r.json()}).then(function(d){console.log("OT:", d.summary.minutesOvertime, "Payable:", d.summary.minutesOvertimePayable, "BelowThreshold:", d.summary.overtimeBelowMinimumThreshold, "Pending:", d.summary.hasPendingOvertimeApproval)})
```

**Validar:**
- [ ] `minutesOvertime = 55`
- [ ] `minutesOvertimePayable = 55`
- [ ] `overtimeBelowMinimumThreshold = false`
- [ ] `hasPendingOvertimeApproval = true`

---

## PRUEBA 3: Overtime bajo umbral minimo

**Objetivo:** Verificar que overtime < 30 min queda pendiente con flag "bajo umbral".

**Escenario:** Pepe con 25 min OT (datos ya insertados de prueba 1)

**Recalcular (mismo que prueba 1):**
```js
fetch(u + "/api/attendance-summaries/1a5f426b-aa29-47f4-a58f-fd4f4f6149ee/recalculate?date=2026-03-11", {method: "POST", headers: {"Authorization": "Bearer " + t}}).then(function(r){return r.json()}).then(function(d){console.log("OT:", d.summary.minutesOvertime, "Payable:", d.summary.minutesOvertimePayable, "BelowThreshold:", d.summary.overtimeBelowMinimumThreshold, "Pending:", d.summary.hasPendingOvertimeApproval)})
```

**Validar:**
- [ ] `minutesOvertime = 25`
- [ ] `minutesOvertimePayable = 0`
- [ ] `overtimeBelowMinimumThreshold = true`
- [ ] `hasPendingOvertimeApproval = true`

---

## PRUEBA 4: Tab unificada de pendientes

**Objetivo:** Verificar que la tab "Pendientes" muestra ambos registros.

**Pasos:**
1. Ir a **Asistencias → Pendientes**
2. Verificar que se ven 2 registros

**Validar:**
- [ ] Tab se llama "Pendientes" (no hay tabs separadas de "Overtime Pendiente")
- [ ] Maxi aparece con tag azul "Horas extra" y muestra "Pagable: 55 min"
- [ ] Pepe aparece con tag "Horas extra" + tag amber "Bajo umbral" y muestra "Pagable: —"
- [ ] Ambos tienen botones Aprobar, Ajustar, Rechazar

---

## PRUEBA 5: Aprobar overtime normal

**Objetivo:** Verificar que aprobar overtime funciona.

**Pasos:**
1. En tab "Pendientes", click **Aprobar** en el registro de Maxi
2. Escribir nota: "Aprobado para pago"
3. Confirmar

**Validar:**
- [ ] El registro de Maxi desaparece de la lista de pendientes
- [ ] Recalcular Maxi y verificar:

```js
fetch(u + "/api/attendance-summaries/a73bbe3f-b2af-4c0e-bccd-00a5d84c0e14/recalculate?date=2026-03-11", {method: "POST", headers: {"Authorization": "Bearer " + t}}).then(function(r){return r.json()}).then(function(d){console.log("Approved:", d.summary.overtimeApproved, "ApprovedMin:", d.summary.minutesOvertimeApproved, "Payable:", d.summary.minutesOvertimePayable, "Notes:", d.summary.overtimeApprovalNotes)})
```

- [ ] `overtimeApproved = true`
- [ ] `minutesOvertimeApproved = 55`
- [ ] `minutesOvertimePayable = 55` (respeta aprobacion)
- [ ] `overtimeApprovalNotes = "Aprobado para pago"`

---

## PRUEBA 6: Aprobar overtime bajo umbral (excepcion)

**Objetivo:** Verificar que un supervisor puede aprobar overtime que no cumple la politica.

**Pasos:**
1. En tab "Pendientes", click **Aprobar** en el registro de Pepe
2. Deberia aparecer aviso amber: "Este overtime esta por debajo del umbral minimo..."
3. Escribir nota: "Excepcion aprobada por gerencia"
4. Confirmar

**Validar:**
- [ ] Aparece el warning amber en el modal
- [ ] El registro desaparece de pendientes
- [ ] Recalcular y verificar que la aprobacion se respeta:

```js
fetch(u + "/api/attendance-summaries/1a5f426b-aa29-47f4-a58f-fd4f4f6149ee/recalculate?date=2026-03-11", {method: "POST", headers: {"Authorization": "Bearer " + t}}).then(function(r){return r.json()}).then(function(d){console.log("Approved:", d.summary.overtimeApproved, "ApprovedMin:", d.summary.minutesOvertimeApproved, "Payable:", d.summary.minutesOvertimePayable)})
```

- [ ] `overtimeApproved = true`
- [ ] `minutesOvertimeApproved = 25`
- [ ] `minutesOvertimePayable = 25` (respeta aprobacion manual)

---

## PRUEBA 7: Ajustar minutos de overtime

**Objetivo:** Verificar que un supervisor puede ajustar la cantidad aprobada.

**Pre-requisito:** Necesitamos un registro nuevo pendiente. Insertar datos para el martes 10/03:

Ejecutar estos SQL en la base de datos (o pedir a Claude que los inserte):

```
-- Pepe: martes 10/03, entrada 08:45, salida 19:00 (60 min OT post + 15 pre = 75 total)
```

**Pasos:**
1. Recalcular Pepe para 2026-03-10
2. En tab Pendientes, click **Ajustar** en el registro
3. Cambiar minutos a 45
4. Nota: "Solo se aprueba reunion, no tiempo muerto"
5. Confirmar

**Validar:**
- [ ] `minutesOvertimeApproved = 45` (no 75)

---

## PRUEBA 8: Rechazar overtime

**Objetivo:** Verificar que rechazar overtime funciona.

**Pre-requisito:** Insertar datos para otro dia con OT.

**Pasos:**
1. Click **Rechazar** en un registro pendiente
2. Motivo: "No fue autorizado"
3. Confirmar

**Validar:**
- [ ] El registro desaparece de pendientes
- [ ] `overtimeApproved = false`
- [ ] `minutesOvertimeApproved = 0`

---

## PRUEBA 9: Cambiar preset a "Pagar automaticamente"

**Objetivo:** Verificar que el preset Automatic auto-aprueba overtime.

**Pasos:**
1. Ir a **Super Admin → Clientes → PRUEBA → Editar**
2. En "Politica de Overtime", seleccionar **"Pagar automaticamente"**
3. Guardar
4. Insertar nuevos registros de asistencia para un dia nuevo
5. Recalcular

**Validar:**
- [ ] `overtimeApproved = true`
- [ ] `minutesOvertimeApproved = minutesOvertimePayable`
- [ ] `overtimeApprovalNotes = "Auto-aprobado"`
- [ ] NO aparece en tab "Pendientes"

---

## PRUEBA 10: Cambiar preset a "Solo registrar"

**Objetivo:** Verificar que TrackOnly registra pero no paga ni genera pendientes.

**Pasos:**
1. Cambiar preset a **"Solo registrar"**
2. Guardar
3. Recalcular un registro con overtime

**Validar:**
- [ ] `minutesOvertime > 0` (se detecta)
- [ ] `minutesOvertimePayable = 0` (no es pagable)
- [ ] `hasPendingOvertimeApproval = false` (no va a cola)
- [ ] NO aparece en tab "Pendientes"

---

## PRUEBA 11: Llegada tarde (fuera de tolerancia)

**Objetivo:** Verificar que la tolerancia marca tarde correctamente.

**Pre-requisito:** Insertar registro con entrada 09:25 (fuera de tolerancia de 15 min).

**Validar:**
- [ ] `wasOnTime = false`
- [ ] `wasLate = true`
- [ ] `minutesLate = 25`
- [ ] `minutesOvertimePre = 0` (llego despues del turno, no hay OT pre)

---

## PRUEBA 12: Salida anticipada

**Objetivo:** Verificar que salir antes de la tolerancia cuenta como salida anticipada.

**Pre-requisito:** Insertar registro con salida 17:30 (30 min antes, fuera de tolerancia de 15 min).

**Validar:**
- [ ] `minutesEarly = 30`
- [ ] `minutesOvertimePost = 0`

---

## PRUEBAS DE UI

### UI-1: Presets de overtime
- [ ] Se muestran 4 cards seleccionables
- [ ] Cada card tiene icono, titulo, descripcion y ejemplo
- [ ] Al seleccionar una, se resalta con borde azul
- [ ] "Personalizado" expande campos avanzados
- [ ] "Pagar con aprobacion" muestra campo de auto-aprobacion
- [ ] Al recargar la pagina, el preset correcto esta seleccionado

### UI-2: Tab Pendientes
- [ ] Solo hay 2 tabs: "Historial" y "Pendientes"
- [ ] Badge muestra conteo total de pendientes
- [ ] Tags de color distinguen tipo (naranja vs azul)
- [ ] Tag "Bajo umbral" aparece en amber cuando corresponde
- [ ] Botones de accion correctos por tipo
- [ ] Modal de aprobacion muestra warning cuando es bajo umbral

### UI-3: Tolerancia en turnos
- [ ] El campo se llama "Minutos de gracia" (no "Tolerancia")
- [ ] Texto de ayuda indica que no afecta horas extra

---

## RESTAURAR CONFIGURACION

Despues de las pruebas, restaurar el preset a "Pagar con aprobacion":

1. Super Admin → Clientes → PRUEBA → Editar
2. Seleccionar "Pagar con aprobacion"
3. Guardar
