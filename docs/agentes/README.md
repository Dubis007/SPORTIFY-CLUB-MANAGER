# Agentes inteligentes de Sportify

Sportify tiene **dos agentes independientes**. No se comunican entre sí y cada uno hace una tarea concreta del club:

| | Agente 1: Vigilante de membresías | Agente 2: Asesor de retención |
|---|---|---|
| **Clasificación** | Reactivo simple | Deliberativo (basado en metas y utilidad), ciclo **ReAct** |
| **Autonomía** | Automático (corre solo cada N minutos) | Semiautomático (propone; un administrador aprueba) |
| **"Cerebro"** | Tabla de reglas condición → acción | LLM Claude (`claude-opus-5-5`) con herramientas; respaldo: planificador por reglas de utilidad |
| **Memoria / modelo del mundo** | No tiene: decide solo con lo que percibe en el ciclo | Mantiene el historial de la conversación (razonamiento + observaciones) durante el análisis |
| **Código** | `backend/Sportify.Infrastructure/Agents/MembershipRules.cs`, `MembershipWatcherAgent.cs` | `RetentionAdvisorAgent.cs`, `RetentionTools.cs`, `RulePlanner.cs` |
| **Pruebas** | `backend/Sportify.Tests/Agents/MembershipRulesTests.cs` (7) | `backend/Sportify.Tests/Agents/RulePlannerTests.cs` (5) |

En la interfaz: **Admin → Agentes IA** (`/admin/agents`).

---

## 1. Vigilante de membresías (reactivo)

**Problema que resuelve:** antes ningún proceso cambiaba una membresía a `VENCIDA` cuando pasaba su fecha fin, y nadie avisaba de los pagos que llevaban días sin revisar.

### PEAS

| | |
|---|---|
| **P**erformance (desempeño) | 0 membresías activas con fecha vencida; avisos a tiempo |
| **E**ntorno | Base de datos MySQL (tablas `Membresias` y `Pagos`) |
| **A**ctuadores | Cambiar el estado a `VENCIDA`; registrar eventos en `AgenteEventos` |
| **S**ensores | Consultas a membresías `ACTIVA` y pagos `PENDIENTE` |

### Reglas (condición → acción)

| Regla | Condición | Acción |
|---|---|---|
| R1 | Membresía `ACTIVA` y `FechaFin < ahora` | Pasa a `VENCIDA` y registra el evento `MEMBRESIA_VENCIDA` |
| R2 | Membresía `ACTIVA` que vence en ≤ 3 días | Registra el evento `POR_VENCER` (una sola vez por membresía) |
| R3 | Pago `PENDIENTE` con más de 5 días | Registra el evento `PAGO_ESTANCADO` para el contador (una sola vez) |

**Por qué es reactivo:** no planifica ni persigue una meta. En cada ciclo **percibe → aplica reglas → actúa**. La misma percepción produce siempre la misma acción.

**Cómo corre:** es un `BackgroundService` de ASP.NET Core con `PeriodicTimer`. Ejecuta un ciclo al arrancar la API y luego cada `Agents:MembershipWatcher:IntervalMinutes` (60 por defecto). Si la BD falla, registra el error y reintenta en el siguiente ciclo, sin tumbar la API. Para una demostración se puede forzar un ciclo con `POST /api/agents/membership-watcher/run`.

---

## 2. Asesor de retención (deliberativo, ReAct)

**Problema que resuelve:** detectar a los miembros con riesgo de no renovar y proponer qué hacer con cada uno. Complementa la predicción de `renueva` hecha con Weka (`analitica/weka/`).

### PEAS

| | |
|---|---|
| **P**erformance | Miembros en riesgo detectados con una acción justificada; renovaciones logradas |
| **E**ntorno | BD de Sportify, a la que accede solo mediante herramientas |
| **A**ctuadores | `proponer_accion` (registra una propuesta); después de la aprobación humana, extender la membresía |
| **S**ensores | `listar_membresias_por_vencer`, `historial_asistencia`, `historial_pagos` |

### Ciclo ReAct (Reason + Act), como en las diapositivas

```
Meta del administrador ──► 1. RAZONA ──► 2. ACTÚA (herramienta) ──► 3. OBSERVA (resultado) ──┐
                              ▲                                                         │
                              └──────────────── ¿falta información? ◄───────────────────┘
                                                      │ no
                                                      ▼
                                   4. PROPONE acciones + resumen ──► el administrador aprueba / rechaza
```

1. El administrador da una **meta** (por defecto: "Reducir el abandono del próximo mes").
2. Claude **decide** qué herramienta usar (por ejemplo, primero lista las membresías por vencer y luego consulta la asistencia de cada candidato).
3. La API ejecuta la herramienta contra la BD y le devuelve la **observación**.
4. El ciclo se repite (máximo 8 iteraciones) hasta que el agente considera cumplida la meta.
5. Cada riesgo detectado queda como **propuesta** `PENDIENTE_APROBACION`: `CONTACTAR`, `EXTENDER_GRACIA_7_DIAS` u `OFRECER_CAMBIO_PLAN`.

La página muestra la **traza** completa (razona / actúa / observa / responde). Es el *tracing* de LLMOps que describen las diapositivas.

### Guardrails aplicados

- **De entrada:** las herramientas solo entregan id, nombre y cifras. Al modelo nunca le llegan correos ni contraseñas.
- **De salida:** `proponer_accion` valida la acción y la prioridad contra listas cerradas, exige justificación y no duplica propuestas pendientes.
- **Humano en el bucle:** el agente no puede modificar datos. La única acción con efecto (`EXTENDER_GRACIA_7_DIAS`: suma 7 días a la membresía y la reactiva si estaba vencida) ocurre **solo** cuando un administrador aprueba la propuesta.
- **Límites:** máximo 8 iteraciones. Se revisa el motivo de parada (`refusal`, `max_tokens`) antes de usar la respuesta.

### Modo simulado (sin costo)

Si no hay `ANTHROPIC_API_KEY`, o si el modelo no responde, el asesor usa `RulePlanner`. Sigue el mismo ciclo (meta → herramientas → evaluación → propuestas) con una **función de utilidad** explícita:

| Factor | Puntos |
|---|---|
| Membresía vencida hace 7 días o menos | +45 |
| Vence en ≤ 3 días / ≤ 7 días / más | +40 / +25 / +10 |
| 0 asistencias en 30 días / menos de 4 | +35 / +20 |
| Cada pago rechazado (máx. 3) | +10 |
| Pagos pendientes | +5 |

Decisión: ≥ 70 → `EXTENDER_GRACIA_7_DIAS` (ALTA); ≥ 45 → `CONTACTAR` (MEDIA); ≥ 30 → `OFRECER_CAMBIO_PLAN` (BAJA); < 30 → no se propone nada. La respuesta indica `"modo": "simulado"`.

---

## API (`[Authorize(Roles = "ADMIN")]`)

| Método | Ruta | Descripción |
|---|---|---|
| GET | `/api/agents/status` | Tipo, intervalo y modo de cada agente |
| POST | `/api/agents/membership-watcher/run` | Ejecuta un ciclo del vigilante ahora |
| POST | `/api/agents/demo-data` | Crea o reinicia los 12 miembros de demostración |
| GET | `/api/agents/events?agente=` | Últimos eventos (vigilante y asesor) |
| POST | `/api/agents/retention/analyze` | `{ "meta": "..." }` → `{ modo, traza[], resumen, propuestas[] }` |
| GET | `/api/agents/proposals` | Propuestas del asesor |
| POST | `/api/agents/proposals/{id}/approve` · `/reject` | Decisión del administrador |

## Configuración

| Variable | Dónde | Efecto |
|---|---|---|
| `ANTHROPIC_API_KEY` | `.env` (Docker) o variable de entorno de Render | Activa el modo LLM del asesor. Vacía → modo simulado |
| `WATCHER_INTERVAL_MINUTES` / `Agents__MembershipWatcher__IntervalMinutes` | `.env` / Render | Frecuencia del vigilante (60 por defecto) |
| `Agents__MembershipWatcher__Enabled` | Render | `false` apaga el vigilante automático |

Base de datos: migración `20261130022846_AgentesInteligentes`, que crea las tablas `AgenteEventos` y `PropuestasAgente`.

## Datos de demostración

El botón **Cargar datos de demostración** (`POST /api/agents/demo-data`, solo ADMIN) crea 12 miembros ficticios `demo.<nombre>.<apellido>@sportify.com` (contraseña `Demo123!`), con 15 sesiones de entrenamiento pasadas `[Demo] ...`, pagos y asistencias. Si ya existen, **reinicia** su historial y recalcula las fechas desde hoy, así que sirve para dejar la demo lista antes de presentar. No toca otros usuarios.

| Miembro | Situación | Vigilante | Asesor (modo simulado) |
|---|---|---|---|
| Laura Gómez | Venció hace 2 días (sigue ACTIVA), 0 asistencias | R1 → VENCIDA | 80 → Extender gracia (ALTA) |
| Andrés Rojas | Venció hace 1 día, 2 asistencias, 1 pago rechazado | R1 → VENCIDA | 75 → Extender gracia (ALTA) |
| Camila Torres | Vence en 2 días, 0 asistencias | R2 | 75 → Extender gracia (ALTA) |
| Sofía Mejía | Vence en 1 día, 3 asistencias, pago pendiente hace 6 días | R2 + R3 | 65 → Contactar (MEDIA) |
| Daniela Castro | Vence en 9 días, 0 asistencias, 2 pagos rechazados | — | 65 → Contactar (MEDIA) |
| Valentina Ríos | Vence en 6 días, 1 asistencia, pago pendiente reciente | — | 50 → Contactar (MEDIA) |
| Julián Herrera | Vence en 3 días, 6 asistencias | R2 | 40 → Ofrecer cambio de plan (BAJA) |
| Santiago Moreno | Vence en 5 días, 10 asistencias | — | 25 → sin acción |
| Felipe Vargas | Al día, pago pendiente hace 8 días | R3 | fuera de alcance |
| Natalia Ortiz, Tomás Jiménez | Al día, asisten seguido | — | fuera de alcance |
| Miguel Ruiz | Vencida hace 20 días | — | fuera de alcance (> 7 días) |

## Cómo demostrarlo

**Forma rápida (con datos de demostración):** pulsar **Cargar datos de demostración** → **Ejecutar ciclo ahora** (2 vencidas, 3 por vencer, 2 pagos estancados) → **Analizar riesgo** (traza con 8 miembros evaluados y 7 propuestas) → aprobar o rechazar.

**Forma manual (solo con los datos semilla):**

1. `docker compose up -d --build` e iniciar sesión como `admin@sportify.com`.
2. **Reactivo:** vencer a propósito la membresía semilla (la advertencia "Using a password on the command line…" es normal):

   PowerShell:
   ```powershell
   docker compose exec -T db sh -c "mysql -uroot -p`"`$MYSQL_ROOT_PASSWORD`" sportify_db -e 'UPDATE Membresias SET FechaFin = UTC_TIMESTAMP() - INTERVAL 1 DAY WHERE Id = 1'"
   ```

   Bash / Git Bash:
   ```bash
   docker compose exec -T db sh -c 'mysql -uroot -p"$MYSQL_ROOT_PASSWORD" sportify_db -e "UPDATE Membresias SET FechaFin = UTC_TIMESTAMP() - INTERVAL 1 DAY WHERE Id = 1"'
   ```

   Luego, en *Agentes IA*, pulsar **Ejecutar ciclo ahora**: aparece `MEMBRESIA_VENCIDA` y la membresía queda `VENCIDA`.
3. **Deliberativo:** pulsar **Analizar riesgo**. Se ve la traza paso a paso y una propuesta (miembro vencido y sin asistencias → `EXTENDER_GRACIA_7_DIAS`, ALTA).
4. **Aprobar** la propuesta: la membresía vuelve a `ACTIVA` con 7 días más.
