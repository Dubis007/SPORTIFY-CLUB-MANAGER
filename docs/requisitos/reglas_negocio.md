# Reglas de Negocio — SPORTIFY CLUB MANAGER

## Introducción

Las reglas de negocio definen las condiciones y restricciones bajo las cuales opera el sistema. Estas reglas son invariantes y deben ser aplicadas tanto en el **frontend** (para experiencia de usuario) como en el **backend** (como única fuente de verdad de seguridad).

---

## Catálogo de Reglas de Negocio

| ID    | Nombre                                    | Descripción                                                                                       | Módulos Afectados           |
|-------|-------------------------------------------|---------------------------------------------------------------------------------------------------|-----------------------------|
| RN-01 | Correo único por usuario activo           | Un correo electrónico no puede pertenecer a dos usuarios activos simultáneamente.                 | Auth, Usuarios              |
| RN-02 | Bloqueo de usuario inactivo               | Un usuario desactivado no puede autenticarse en el sistema.                                       | Auth                        |
| RN-03 | Restricción de inscripción por morosidad  | Un miembro con membresía vencida o estado moroso no puede inscribirse a competencias.             | Inscripciones, Competencias |
| RN-04 | Aprobación de pago activa membresía       | Se paga mes vencido: al aprobar un pago se cubre la cuota más antigua y la membresía se activa si no debe otras vencidas. Todo pago no manual exige comprobante adjunto para aprobarse; el mínimo en pagos, abonos y costo de competencia es $1.000 COP. | Pagos, Membresías, Competencias |
| RN-05 | Rechazo de pago requiere comentario       | Un pago solo puede rechazarse si se proporciona un comentario explicativo obligatorio.            | Pagos                       |
| RN-06 | Borrado lógico para registros críticos    | Los registros críticos no se eliminan físicamente salvo excepciones controladas: sedes y planes sin historial (RN-12, RN-13) y membresías al día sin saldo comprometido (`delete-check`); con deuda o pagos en revisión la membresía solo se desactiva. | Todos los módulos |
| RN-07 | Control de usuarios exclusivo del ADMIN   | Solo el rol ADMIN puede crear, editar, activar y desactivar usuarios.                             | Usuarios                    |
| RN-08 | Validación de pagos por CONTADOR y ADMIN  | Solo los roles CONTADOR y ADMIN pueden aprobar o rechazar pagos, registrar ingresos manuales y visualizar comprobantes de cualquier miembro. | Pagos, Comprobantes |
| RN-09 | Asistencia registrada por el ENTRENADOR   | Solo el ENTRENADOR responsable de una actividad puede registrar asistencia en ella.               | Asistencia, Entrenamientos  |
| RN-10 | Comprobantes cargados solo por el MIEMBRO | Solo el MIEMBRO puede cargar el comprobante de su propio pago.                                    | Comprobantes                |
| RN-11 | Código QR del carnet siempre vigente      | Si cambian los datos que muestra el carnet se genera otro código QR y el anterior deja de servir. | Carnet                      |
| RN-12 | Sedes y modalidades oficiales ESCUELA/CLUB| Cada club posee sus propias modalidades oficiales ESCUELA y CLUB (`CodigoOficial`) y puede crear sedes adicionales aisladas. Una sede común se activa, desactiva o elimina solo sin historial; ESCUELA y CLUB no se eliminan, pero se puede desactivar una trasladando sus deportistas a la otra oficial del mismo club (nunca ambas a la vez). | Sedes, Multi-Club |
| RN-13 | Al menos un plan activo                   | Un plan se activa o desactiva cuando se quiera y se elimina si ninguna membresía lo usa, pero siempre queda al menos un plan activo dentro de cada club. | Planes |
| RN-14 | Aviso de documento provisional por rol    | El aviso/toast para actualizar documento provisional (`PROV-`) se muestra únicamente a MIEMBRO y ENTRENADOR, nunca a ADMIN, CONTADOR ni SUPERADMIN. | Alertas, Perfil |
| RN-15 | Aislamiento total Multi-Club (`ClubId`)   | Cada organización deportiva cliente (p. ej. Hormigueros, Panteras) opera con datos 100 % aislados por `ClubId` (usuarios, sedes, planes, membresías, pagos, entrenamientos, competencias, bitácora, MS1 y MS2). Los intentos cruzados responden `404` y la cabecera `X-Sportify-Club-Id` se ignora para roles que no sean `SUPERADMIN`. | Transversal, Multi-Club |
| RN-16 | Gobierno `SUPERADMIN` y suspensión en cascada | Solo `SUPERADMIN` gestiona clubes, licencias SaaS y cobros. Suspender un club bloquea inmediatamente en cascada el login, renovación y JWT activos de todos sus roles (`403 CLUB_SUSPENDED`) sin afectar a otros clubes. `SUPERADMIN` puede entrar en Modo Soporte Operativo sobre un club auditando su identidad real. | SuperAdmin, Auth, Auditoría |
| RN-17 | Carnet QR dinámico en club suspendido     | Mientras un club está suspendido en cascada, la verificación pública de cualquiera de sus carnets QR responde `EstadoCarnet = CLUB_SUSPENDIDO` (*«CLUB SUSPENDIDO TEMPORALMENTE»*) y `aptoBeneficiosComerciales = false`, recuperando `ACTIVO` al reactivarse el club. | Carnet QR, SuperAdmin |

---

## Detalle por Regla

### RN-01 — Correo único por usuario activo

**Condición:**
```
SELECT COUNT(*) FROM usuarios 
WHERE correo = :correo AND activo = true
```
Si COUNT > 0, rechazar el registro o actualización.

**Aplicación:**
- Backend: Validación en `UserService.CreateUser()` antes de insertar
- Base de datos: Índice UNIQUE en `usuarios.correo` (solo para activos mediante lógica de aplicación)
- Frontend: Mensaje de error descriptivo

---

### RN-02 — Bloqueo de usuario inactivo

**Condición:** Al intentar login:
```
IF usuario.activo = false → Retornar 401 Unauthorized con mensaje "Cuenta desactivada"
```

**Aplicación:**
- Backend: Validación en `AuthService.LoginAsync()` tras verificar contraseña y en `RenewAsync()` al renovar la sesión
- No debe revelar si el correo existe o no (seguridad)

---

### RN-03 — Restricción de inscripción por morosidad

**Condición:** Antes de inscribir a un miembro en una competencia:
```
SELECT estado FROM membresias 
WHERE usuario_id = :id 
ORDER BY fecha_fin DESC 
LIMIT 1
```
Si `estado != 'ACTIVA'`, rechazar inscripción.

**Aplicación:**
- Backend: Validación en `RegistrationService.CreateRegistration()`
- Frontend: Deshabilitar botón de inscripción si membresía no está activa

---

### RN-04 — Aprobación de pago activa membresía

**Mes vencido:** el pago cubre el periodo que ya terminó (el de enero se paga en febrero).
- `fecha_fin` es el último día del periodo sin pagar más antiguo; al crear la membresía, el del primero.
- La cuota se paga desde que el periodo termina hasta el día 15 siguiente. Desde el 16 está vencida y el carnet queda
  inactivo, salvo autorización para entrenar en mora.
- Vale la liquidación de asistencias de su mes o el precio del plan, sin intereses, impuestos ni recargos. Un mes
  liquidado en $0 no es una cuota.
- Al cancelarse o reemplazarse una membresía se cobran los periodos que terminaron y la deuda no crece más. Del periodo en
  curso solo se cobran los días entrenados liquidados como `CASO_ESPECIAL` (por ejemplo, un accidente a mitad de mes).

**Flujo al aprobar pago** (en una transacción, con la cuenta del titular bloqueada):
1. Verificar que el pago está en estado `PENDIENTE`
2. **Comprobante obligatorio en pagos no manuales (`1fb31c2c`, `79ffc211`):** `PATCH /api/payments/{id}/approve` rechaza con `400 ProblemDetails` cualquier pago radicado por un deportista que no tenga un comprobante adjunto (`ComprobantesPago`). En pantalla, «Aprobar» queda deshabilitado con el motivo (`aria-disabled="true"`). Los ingresos registrados en caja mediante `POST /api/payments/manual` nacen directamente en estado `APROBADO` sin exigir archivo adjunto.
3. Cambiar estado del pago a `APROBADO`
4. Cubrir la cuota más antigua: `fecha_fin` avanza un periodo. Un abono se acumula hasta completarla
5. Cambiar el estado de la membresía a `ACTIVA` si ya no debe cuotas vencidas. Una cancelada o reemplazada no se reactiva
6. Registrar lo que sobró como saldo a favor del deportista

**Abonos y saldo a favor:**
- Solo los abonos aprobados descuentan de la cuota. Los que esperan revisión se muestran aparte.
- Lo que sobra de un pago no pasa a la cuota siguiente: queda como saldo a favor. También lo que se había abonado a una cuota
  cuando la membresía se cancela o se reemplaza sin deber, o cuando el mes se liquida por menos de lo abonado.
- Administración o contabilidad aplican el saldo a favor a la cuota más antigua (`POST /api/payments/credit/{usuarioId}/apply`),
  hasta lo que falte de ella. No es un ingreso nuevo: no crea otro pago.
- El saldo es la suma de los movimientos de `movimientos_saldo_favor`: lo generado menos lo aplicado.

**Montos:**
- Las cuotas, los abonos y el saldo a favor van en pesos enteros. El valor de una cuota (la liquidación de su mes o el
  precio del plan) se redondea al peso, mitad hacia arriba: la liquidación de media mensualidad (`MITAD`) de un plan de
  $50.001 da $25.000,50 y la cuota queda en $25.001.
- **Mínimo $1.000 COP (`23fbfb10`, `4e9f26c5`):** todo pago, abono parcial, ingreso manual y costo de inscripción de competencia debe estar entre **$1.000 y $999.999.999 COP**, validado tanto en la API (`400 ProblemDetails` en `MoneyLimits`) como en los formularios del frontend (con mensajes de error enlazados vía `aria-describedby`). Un pago de cuota o abono no acepta centavos; el pago de una competencia con costo debe coincidir con ese costo.
- El precio de un plan va de $1.000 a $999.999.999 COP.
- La API lee los montos con punto para los centavos y sin separador de miles, también los que llegan en un formulario,
  como el del comprobante; otro formato responde 400 con el motivo.

La regla está en `Sportify.Domain/Rules/MembershipDebtRules.cs` y
`Sportify.Application/Services/MemberCreditService.cs`; los topes de los montos, en
`Sportify.Application/DTOs/MoneyLimits.cs`, y su formato, en `Sportify.Api/ModelBinding/InvariantDecimalModelBinder.cs`.

---

### RN-05 — Rechazo de pago requiere comentario

**Validación:**
```
IF comentario == null || comentario.Trim() == "" → Error de validación
```

**Aplicación:**
- Backend: Validación en `RejectPaymentDto` con `[Required]` y `[MinLength(10)]`
- Frontend: Campo de comentario obligatorio en modal de rechazo

---

### RN-06 — Borrado lógico

**Implementación en todas las entidades críticas:**
```csharp
// En lugar de eliminar:
entidad.Activo = false;
entidad.ActualizadoEn = DateTime.UtcNow;
await _context.SaveChangesAsync();
```

**Entidades con borrado lógico:**
- `usuarios` → campo `activo`
- `pagos` → campo `activo`
- `membresias` → campo `estado`
- `competencias` → campo `activo`
- `entrenamientos` → campo `activo`
- `planes_membresia` → campo `activo`; un plan que ninguna membresía usa también se puede eliminar (RN-13)
- `sedes` → campo `activo`; una sede sin historial también se puede eliminar (RN-12)

**Excepciones aprobadas (1 y 2 de diciembre de 2026):**
- **Sedes (RN-12) y planes (RN-13):** se desactivan como las demás entidades y solo se eliminan de la base cuando no tienen historial. ESCUELA y CLUB no se eliminan, pero sí se permite desactivar una trasladando sus deportistas a la otra oficial; siempre queda al menos una modalidad oficial activa y al menos un plan activo.
- **Membresías (`39911931`, `9de31d68`):** solo el `ADMIN` puede eliminar físicamente una membresía (`DELETE /api/memberships/{id}`), y únicamente cuando el pre-chequeo (`GET /api/memberships/{id}/delete-check`) confirma que está **al día** (0 cuotas vencidas, 0 cuotas por pagar, 0 pagos en revisión y sin saldo a favor ya aplicado en otra membresía). Si tiene deuda o pagos pendientes, la API responde `400 ProblemDetails`, la pantalla muestra el monto pendiente, deshabilita «Eliminar» (`aria-disabled="true"`) y ofrece **Desactivar** (`SUSPENDIDA`), congelando la deuda y conservando el historial. Al eliminarse físicamente una membresía al día, sus comprobantes en disco se borran sin dejar archivos huérfanos.

---

### RN-07 a RN-10 — Control de acceso por rol

Implementado mediante atributos de autorización en ASP .NET Core:

```csharp
[Authorize(Roles = "ADMIN")]           // RN-07
public class UsersController { }

[Authorize(Roles = "CONTADOR")]        // RN-08
public class PaymentsController { }

[Authorize(Roles = "ENTRENADOR")]      // RN-09
public class AttendanceController { }

// RN-10: validado en lógica de negocio comparando usuario del JWT con pago.UsuarioId
```

---

### RN-11 — Código QR del carnet siempre vigente

- El código se genera con los datos que muestra el carnet: nombre, rol, modalidad, categoría y foto. La huella de esos datos
  queda en `usuarios.carnet_qr_huella`.
- Si alguno cambia, el código anterior deja de servir aunque el titular no haya abierto su carnet. Al abrirlo recibe otro.
- El estado (activo, en mora, autorizado) no cambia el código: se calcula cada vez que alguien lo lee.

---

### RN-12 — Sedes y modalidades oficiales ESCUELA / CLUB

- Desactivar una sede común no borra nada: deja de ofrecerse para nuevos entrenamientos y para asignar usuarios, conserva su
  historial y se puede activar de nuevo (`PATCH /api/locations/{id}/status`).
- Eliminarla (`DELETE /api/locations/{id}`) la borra de la base, así que solo se permite si ningún usuario, de cualquier rol
  o estado, la tiene asignada y si no tiene entrenamientos, ni siquiera borrados. Las claves foráneas no borran en cascada; si
  alguien la vincula mientras se elimina, la base rechaza el borrado y se responde con el mismo aviso.
- **Modalidades oficiales ESCUELA (Id 1) y CLUB (Id 2) (`b72fd8f3`, `b6db0de3`):** no se pueden eliminar (`DELETE` responde `400 ProblemDetails` y la pantalla oculta el botón Eliminar). Sí se puede desactivar **una** de las dos (`PATCH /api/locations/{id}/status`): la operación traslada atómicamente en base de datos a todos los deportistas vinculados hacia la otra modalidad oficial activa, recalcula su categoría cuando no fue asignada manualmente y devuelve el resumen del traslado. En pantalla exige **doble confirmación** (con foco seguro en «Cancelar» en ambos pasos). No se permite desactivar la última modalidad oficial activa (`400 ProblemDetails` y botón deshabilitado con motivo). Se reactiva directamente desde la misma pantalla.
- En la pantalla, el botón Eliminar de una sede común con historial queda deshabilitado y dice cuántos usuarios y entrenamientos
  la usan.

---

### RN-13 — Al menos un plan activo

- Desactivar un plan (`PATCH /api/plans/{id}/status`) solo impide asignarlo en membresías nuevas. Las membresías que ya lo
  usan no cambian y el plan se puede activar de nuevo.
- Eliminarlo (`DELETE /api/plans/{id}`) lo borra de la base, así que solo se permite si ninguna membresía, de cualquier
  estado o titular, lo usa. La clave foránea no borra en cascada; si una membresía lo toma mientras se elimina, la base
  rechaza el borrado y se responde con el mismo aviso.
- Sin un plan activo no se pueden asignar membresías, así que no se desactiva ni se elimina el último activo, ni se elimina
  un plan mientras no haya ninguno activo. Estos cambios pasan de a uno (las filas de los planes quedan bloqueadas mientras
  se comprueba), para que dos peticiones simultáneas no dejen el club sin planes activos.
- **Condiciones pactadas solo hacia adelante (`6dcfe338`, `889a58c5`):** al asignar una membresía se guardan su precio y su duración pactados (`PrecioPactadoCOP` y `DuracionDiasPactada`, con *backfill* automático para membresías heredadas). Editar el precio o la duración de un plan **solo aplica a membresías nuevas** y no altera cuotas ni deudas de membresías ya existentes.
- **Sesión obligatoria y filtro de desactivados (`6dcfe338`):** tanto `GET /api/plans` como `GET /api/memberships/plans` exigen sesión autenticada (`401` sin JWT). Los roles no `ADMIN` reciben únicamente planes activos; `ADMIN` recibe todos (activos e inactivos) con conteo de uso para gestionarlos.
- En la pantalla, los botones bloqueados quedan deshabilitados y dicen por qué: cuántas membresías usan el plan o que es
  el único activo.

---

### RN-14 — Aviso de documento provisional según rol

- El aviso y el toast inmediato para reemplazar un número de documento provisional (`PROV-`) en `GET /api/alerts` (`requiereActualizarDocumentoPropio` y `ACTUALIZAR_DOCUMENTO_PROVISIONAL`) aplica **exclusivamente** a los roles `MIEMBRO` y `ENTRENADOR` (`2e2116a4`, `2e488812`).
- Los roles `ADMIN`, `CONTADOR` y `SUPERADMIN` nunca reciben ese aviso ni el toast en su campana de alertas.

---

### RN-15 — Aislamiento total Multi-Club (`ClubId`) y sedes independientes por club

- Cada club cliente (`Clubes`) tiene datos 100 % independientes: usuarios, sedes (sus propias modalidades oficiales `ESCUELA` y `CLUB` identificadas por `Sedes.CodigoOficial` más sedes adicionales propias), planes, membresías, pagos, comprobantes, saldo a favor, liquidaciones mensuales, entrenamientos, asistencias, competencias, inscripciones, evaluaciones, fichas médicas y bitácora (`3f9c9d73`).
- `SportifyDbContext` aplica filtros globales por `ClubId` y sella automáticamente el `ClubId` del club actual en cada inserción. Las consultas cruzadas entre clubes por ID responden `404 Not Found` y la cabecera `X-Sportify-Club-Id` se ignora por completo para cualquier rol distinto de `SUPERADMIN`.
- Microservicio 1 (`:5101`) aísla la telemetría de sesiones por `club_id`, y Microservicio 2 (`:5102`) agrega únicamente las métricas del club autenticado o del club seleccionado en Modo Soporte Operativo (`86bdb5f8`).

---

### RN-16 — Gobierno `SUPERADMIN`, suspensión en cascada y Modo Soporte Operativo

- Exclusivo del rol `SUPERADMIN` (`/api/superadmin/*` y `/superadmin`): aprovisionamiento de nuevos clubes con sus sedes oficiales, planes iniciales y administrador inicial; gestión de administradores adicionales, desactivación y restablecimiento de clave; registro de pagos de licencia SaaS (`MENSUAL`, `SEMESTRAL`, `ANUAL`) y bitácora global (`2d8a018a`, `b5f19e6c`).
- **Suspensión en cascada:** al marcar un club como `SUSPENDIDO_PAGO` (`Activo = false`), todos los roles del club (`ADMIN`, `CONTADOR`, `ENTRENADOR`, `MIEMBRO`) son bloqueados de inmediato tanto en login/renovación como en JWT abiertos (`403 ProblemDetails` con `code = "CLUB_SUSPENDED"`), sin impactar a ningún otro club (`c9bed972`). Al registrar el cobro de licencia con reactivación automática (o reactivar manualmente), todos los usuarios activos del club recuperan acceso al instante.
- **Modo Soporte Operativo:** `SUPERADMIN` requiere enviar `X-Sportify-Club-Id` para operar sobre rutas administrativas de un club (sin esa cabecera, la API responde `400`). El frontend muestra un banner visible con botón para salir del modo soporte, y todas las acciones quedan trazadas en `AuditLogs` con la identidad real del `SUPERADMIN` y el `ClubId` intervenido.

---

### RN-17 — Carnet QR dinámico durante suspensión del club

- `GET /api/carnet/verify/{qrToken}` evalúa en vivo el estado operativo del club del titular (`c9bed972`, `b5f19e6c`).
- Si el club está suspendido en cascada (`!Club.EstaOperativo`), la verificación responde `EstadoCarnet = "CLUB_SUSPENDIDO"`, `ClubSuspendido = true` y `AptoBeneficiosComerciales = false`, mostrando *«CLUB SUSPENDIDO TEMPORALMENTE»* en `/carnet/verify/:qrToken`. Al reactivarse el club, el mismo QR retoma automáticamente su estado operativo (`ACTIVO` si el deportista está al día).

---

## Matriz Regla → Implementación

| Regla | Backend (Service)       | Backend (Controller) | Frontend (UI)              | BD (Constraint)     |
|-------|-------------------------|----------------------|----------------------------|---------------------|
| RN-01 | UserService             | UsersController      | Mensaje de error           | Índice UNIQUE       |
| RN-02 | AuthService             | AuthController       | Mensaje "Cuenta inactiva"  | —                   |
| RN-03 | RegistrationService     | RegistrationsCtrl    | Botón deshabilitado        | —                   |
| RN-04 | PaymentService          | PaymentsController   | Mín. $1.000 + soporte req. | Transacción SQL     |
| RN-05 | PaymentService          | PaymentsController   | `<dialog>` obligatorio     | —                   |
| RN-06 | MembershipService       | MembershipsCtrl      | `delete-check` / Desactivar| Borrado controlado  |
| RN-07 | UserService             | [Authorize(ADMIN)]   | Menú oculto                | —                   |
| RN-08 | PaymentService          | [Authorize(ADMIN,CONTADOR)] | Botones auditar pago | —                   |
| RN-09 | AttendanceService       | [Authorize(ENTREN.)] | Menú oculto                | —                   |
| RN-10 | ReceiptService          | ReceiptsController   | Solo su pago               | —                   |
| RN-11 | VirtualCarnetService    | VirtualCarnetCtrl    | Aviso junto al código      | —                   |
| RN-12 | LocationService         | [Authorize(ADMIN)]   | Doble confirmación traslado| FK sin cascada + `CodigoOficial` |
| RN-13 | MembershipPlanService   | [Authorize(ADMIN)]   | Botones con el motivo      | FK sin cascada      |
| RN-14 | AlertService            | AlertsController     | Popover filtrado por rol   | —                   |
| RN-15 | TenantRlsMiddleware / DbContext | Transversal | Aislamiento por sesión / `X-Sportify-Club-Id` | `ClubId` + Global Query Filters |
| RN-16 | SuperAdminService / ClubAccessEvaluator | SuperAdminController | Consola `/superadmin` + Banner Soporte | `Clubes`, `PagosLicenciaClub` |
| RN-17 | VirtualCarnetService    | VirtualCarnetCtrl    | `PublicCarnetVerifyPage` (`CLUB_SUSPENDIDO`) | `Clubes.Activo` / `EstadoLicencia` |
