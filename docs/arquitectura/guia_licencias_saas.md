# Guía Comercial y Operativa de Licenciamiento SaaS Multi-Club — SPORTIFY CLUB MANAGER

> **Última actualización:** 2026-12-04  
> **Audiencia:** Propietario / operador `SUPERADMIN` de Sportify Club Manager en la nube.

---

## 1. Arquitectura Multi-Tenant (Aislamiento Total por Club)

Sportify Club Manager opera bajo un modelo **SaaS Multi-Tenant con aislamiento estricto por `ClubId`** sobre la misma infraestructura en la nube:

- Cada organización deportiva cliente (por ejemplo, **Club Hormigueros** o **Club Panteras**) es un registro independiente en la tabla `Clubes`.
- Al aprovisionar un nuevo club desde `/superadmin`, el sistema crea automáticamente y de forma aislada:
  1. Sus propias modalidades oficiales **`ESCUELA`** y **`CLUB`** (`Sedes.CodigoOficial = 'ESCUELA' | 'CLUB'`), manteniendo además libertad para que el administrador del club cree sus propias sedes adicionales.
  2. Sus planes iniciales de membresía (`Plan Escuela` y `Plan Club`) con precios propios.
  3. Su cuenta de **`ADMIN`** inicial vinculada exclusivamente a ese `ClubId`.
- **Aislamiento reforzado en profundidad (Defense in Depth):**
  - El `JWT` de cada usuario de club incluye el claim `club_id` (y `club_nombre`).
  - `SportifyDbContext` aplica **Global Query Filters por `ClubId`** en usuarios, sedes, planes, membresías, pagos, entrenamientos, competencias, liquidaciones mensuales y bitácora de auditoría.
  - Si un usuario de un club intenta consultar o modificar un ID perteneciente a otro club (IDOR) o falsificar la cabecera `X-Sportify-Club-Id`, el servidor ignora la cabecera para roles no `SUPERADMIN` y responde `404 Not Found`.
  - **Microservicio 1 (`:5101`)** aísla la telemetría de sesiones por `club_id` y expone `POST /auth/revoke-club-sessions` exclusivamente para `SUPERADMIN`.
  - **Microservicio 2 (`:5102`)** consulta las métricas financieras únicamente dentro del alcance del club autenticado (o del club elegido por `SUPERADMIN` en Modo Soporte Operativo).

---

## 2. Suspensión en Cascada y Carnet QR Dinámico

Cuando un club incumple el pago de su licencia SaaS (superando su fecha de corte y días de gracia), el `SUPERADMIN` puede aplicar **suspensión en cascada** desde `/superadmin`:

1. **Bloqueo total en tiempo real:** al marcar el club como `SUSPENDIDO_PAGO` (`Activo = false`), **todos los usuarios del club** (`ADMIN`, `CONTADOR`, `ENTRENADOR` y `MIEMBRO`) pierden acceso inmediato tanto en inicios de sesión nuevos como en tokens JWT ya abiertos y renovaciones (`/api/auth/renew`), recibiendo `403 ProblemDetails` con código `CLUB_SUSPENDED` y motivo claro en español.
2. **Cero impacto a otros clientes:** los demás clubes suscritos (por ejemplo, *Hormigueros* mientras *Panteras* está suspendido) continúan operando con total normalidad.
3. **Carnet QR actualizado en vivo:** cualquier lectura pública (`GET /api/carnet/verify/{qrToken}` o `/carnet/verify/:qrToken`) de los carnets del club suspendido muestra automáticamente **`CLUB SUSPENDIDO TEMPORALMENTE`** y marca `aptoBeneficiosComerciales = false`.
4. **Restauración automática al cobrar:** al registrar el pago de la licencia en `/superadmin` con la casilla *«Reactivar automáticamente el club en cascada»* marcada, se extiende la nueva fecha de vencimiento, se restaura el acceso de todos los usuarios activos del club y los carnets QR regresan a su estado vigente (`ACTIVO`) al instante.
5. **Control granular de administradores:** en el diálogo *«Inspeccionar»* de cada club, el `SUPERADMIN` puede agregar administradores adicionales, restablecer contraseñas o desactivar un administrador individual (con opción explícita de suspender en cascada todo el club si corresponde).

---

## 3. Modo Soporte Operativo (`SUPERADMIN`)

El `SUPERADMIN` cuenta con dos niveles de operación desde la misma sesión:

- **Consola SaaS (`/superadmin`):** indicadores globales, directorio de clubes, aprovisionamiento, suspensión/reactivación en cascada, cobros de licencia, inspección detallada y bitácora global (`/superadmin/audit-logs`).
- **Modo Soporte Operativo («Operar»):** al pulsar **Operar** sobre un club, el frontend fija el contexto temporal `X-Sportify-Club-Id` y abre `/admin/dashboard` operando únicamente sobre los datos de ese club, con un **banner visible en la barra superior** (*«Modo Soporte Operativo SuperAdmin»*) y botón para volver a `/superadmin`. Todas las acciones quedan auditadas en `AuditLogs` bajo la identidad real de `SUPERADMIN` y el `ClubId` intervenido.

---

## 4. Sugerencia de Modelo Comercial para Vender tu Licencia SaaS

### 4.1 Estructura de planes recomendada (mercado deportivo Colombia)

| Plan | Ciclo | Público objetivo | Beneficio comercial sugerido |
| :--- | :--- | :--- | :--- |
| **Mensual** | 30 días | Escuelas en crecimiento o fase de prueba | Menor barrera de entrada; 5 días de gracia tras fecha de corte |
| **Semestral** | 6 meses | Clubes consolidados con 2+ sedes | 10 % de descuento por pago anticipado y soporte prioritario |
| **Anual** | 12 meses | Ligas o clubes con alto volumen de atletas | 15 %–20 % de descuento (equivalente a 2 meses sin costo) |

> **Recomendación de ingreso inicial (Onboarding):** cobra un cargo único de implementación (parametrización de sedes, planes iniciales, carga base y capacitación al `ADMIN` y `CONTADOR`) separado de la mensualidad recurrente.

### 4.2 Niveles sugeridos por tamaño del club (escalonamiento por valor)

Si deseas escalar precios según capacidad sin fragmentar el código:
- **Básico (hasta ~80 deportistas activos):** operación completa de sedes `ESCUELA`/`CLUB`, cartera, carnets QR y reportes PDF.
- **Profesional (81–250 deportistas activos):** todo lo anterior + múltiples sedes adicionales y analítica financiera (MS2).
- **Élite / Liga (250+ deportistas activos):** múltiples administradores, acompañamiento prioritario y soporte operativo asistido.

### 4.3 Protocolo recomendado de cobranza y corte en cascada

1. **Día -7 antes del vencimiento (`POR_VENCER`):** el panel `/superadmin` resalta el club en estado *«Por vencer (≤ 7 días)»*. Envía recordatorio amable al administrador con el enlace o cuenta de pago.
2. **Día 0 a Día +`diasGracia` (`EN_PERIODO_GRACIA`, ej. 5 días):** el servicio sigue operativo sin interrupción mientras envías aviso de vencimiento y fecha límite de suspensión.
3. **Día +6 en adelante (`MORA_VENCIDA`):** aplica **«Suspender»** en cascada desde `/superadmin`. El corte bloquea inmediatamente el acceso de todo el club y marca sus carnets QR como *«Club suspendido temporalmente»*, incentivando la regularización sin perder ningún dato histórico.
4. **Recepción del pago:** recibe transferencia bancaria, Nequi/Daviplata, PSE o pasarela colombiana (Wompi / Mercado Pago), registra el pago en la pestaña **Licencias y Cobros** con su número de referencia y deja activada la reactivación automática.

### 4.4 Checklist legal y operativo antes de comercializar en la nube

- **Términos de servicio (ToS) y Habeas Data (Ley 1581 de 2012 en Colombia):** establece que cada club es el **Responsable del Tratamiento** de los datos personales y fichas médicas de sus deportistas y acudientes, mientras tu plataforma actúa como **Encargado del Tratamiento** con aislamiento por `ClubId` y cifrado AES-256-GCM en reposo.
- **Cláusula explícita de suspensión por mora:** incluye en el contrato de suscripción los días de gracia y la política de suspensión temporal de acceso y verificación QR hasta poner la licencia al día (sin borrado de información durante un periodo de retención acordado, p. ej. 60–90 días).
- **Credenciales de producción:** define `SuperAdmin__Email`, `SuperAdmin__InitialPassword` (contraseña robusta única), `JwtSettings__Secret` y `EncryptionSettings__MasterKey` únicamente mediante variables de entorno del proveedor en la nube, nunca en el repositorio.
