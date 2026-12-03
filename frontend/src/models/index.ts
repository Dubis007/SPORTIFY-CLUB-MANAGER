import { UserRole } from './enums';

export * from './enums';

export type DocumentType = 'CC' | 'TI';
export type ModalityType = 'ESCUELA' | 'CLUB';
/** Tema elegido: claro u oscuro fijos, o "system" para seguir el claro u oscuro del dispositivo. */
export type ThemePreference = 'light' | 'dark' | 'system';
/** Tema con el que se pinta la pantalla en este momento. */
export type ColorScheme = 'light' | 'dark';
export type EscuelaCategory = 'PRINCIPIANTE' | 'INTERMEDIO' | 'AVANZADO';
export type ClubCategory =
  | 'PRECLUB'
  | 'MENORES'
  | 'TRANSICION'
  | 'PREJUVENIL'
  | 'JUVENIL'
  | 'MAYORES';
export type SportifyCategory = EscuelaCategory | ClubCategory | string;
export type TipoPago = 'MENSUALIDAD_TOTAL' | 'ABONO_PARCIAL' | 'COMPETENCIA' | 'OTRO';

export interface User {
  id: number;
  clubId?: number | null;
  clubNombre?: string | null;
  nombre: string;
  apellido: string;
  correo: string;
  activo: boolean;
  rol: UserRole;
  roles?: string[];
  tipoDocumento?: DocumentType | string;
  numeroDocumento?: string;
  requiereActualizarDocumento?: boolean;
  sedeId?: number | null;
  sedeNombre?: string | null;
  modalidad?: ModalityType | string;
  categoria?: SportifyCategory | null;
  categoriaAsignadaManualmente?: boolean;
  edad?: number | null;
  preferenciaTema?: ThemePreference | string;
  autorizadoEntrenarEnMora?: boolean;
  tieneFotoCarnet?: boolean;
  fechaNacimiento?: string | null;
  solicitaCambioClave?: boolean;
  creadoEn?: string;
}

export interface ModalityCatalogItem {
  id: number;
  nombre: ModalityType | string;
  categorias: string[];
}

export interface ClubAgeRuleItem {
  categoria: string;
  rangoEdad: string;
  edades: number[];
}

export interface UserCatalogs {
  documentTypes: string[];
  modalities: ModalityCatalogItem[];
  clubAgeRules: ClubAgeRuleItem[];
}

export interface UpcomingBirthday {
  usuarioId: number;
  nombreCompleto: string;
  rol: string;
  mes: number;
  dia: number;
  proximaFecha: string;
  diasFaltantes: number;
  esHoy?: boolean;
  alertaCalendario7Dias?: boolean;
  zonaHoraria?: string;
}

export interface Payment {
  id: number;
  usuarioId: number;
  nombreUsuario: string;
  tipoPago?: TipoPago | string;
  membresiaId?: number | null;
  competenciaId?: number | null;
  competenciaNombre?: string | null;
  descripcionConcepto?: string | null;
  montoCOP: number;
  estado: 'PENDIENTE' | 'APROBADO' | 'RECHAZADO';
  fechaPago: string;
  fechaAprobacion?: string;
  nombreAprobador?: string;
  comentarioRechazo?: string;
  /** El archivo se pide con sesión a `GET /api/receipts/{id}/preview`; no tiene URL pública. */
  tieneComprobante: boolean;
  /** Lo que sobró al aprobarlo y quedó como saldo a favor del deportista. Solo viene al aprobar o registrar. */
  saldoFavorGeneradoCOP?: number;
}

/** Movimiento del saldo a favor: GENERADO (sobró de un pago) o APLICADO (se usó en una cuota). */
export interface MemberCreditMovement {
  id: number;
  tipo: 'GENERADO' | 'APLICADO';
  /** Siempre positivo: el signo lo da `tipo`. */
  montoCOP: number;
  detalle: string;
  fecha: string;
}

/** Saldo a favor de un deportista (`MemberCreditDto`) y la cuota a la que se puede aplicar. */
export interface MemberCredit {
  usuarioId: number;
  nombreCompleto: string;
  saldoFavorCOP: number;
  /** Lo que se aplicaría ahora a la cuota más antigua: el saldo o lo que falta de ella, lo que sea menor. */
  aplicableCOP: number;
  plan?: string | null;
  periodoDesde?: string | null;
  periodoHasta?: string | null;
  saldoCuotaCOP: number;
  movimientos: MemberCreditMovement[];
}

export interface OverduePortfolioItem {
  usuarioId: number;
  nombreCompleto: string;
  tipoDocumento: string;
  numeroDocumento: string;
  modalidad: string;
  categoria?: string | null;
  membresiaId?: number | null;
  estadoMembresia: string;
  fechaFinMembresia?: string | null;
  /** Cuotas de periodos que ya terminaron y todavía se pagan a tiempo, de todas sus membresías. */
  cuotasPorPagar: number;
  porPagarCOP: number;
  /** Último día para pagar a tiempo la próxima cuota de `membresiaId`. */
  fechaLimitePago?: string | null;
  /** Cuotas vencidas de todas sus membresías: periodos del plan sin pagar, no meses calendario. */
  mesesEnMora: number;
  totalLiquidadoSinRecargosCOP: number;
  totalAbonadoAprobadoCOP: number;
  deudaAcumuladaCOP: number;
  autorizadoEntrenarEnMora: boolean;
  /** Valor de la cuota que cubre el próximo pago (la más antigua sin pagar de `membresiaId`). */
  valorCuotaCOP: number;
  /** Lo que falta de esa cuota después de los abonos aprobados. */
  saldoCuotaCOP: number;
  /** Lo que sobró de sus pagos y todavía no se ha aplicado a una cuota. */
  saldoFavorCOP: number;
  /** Tiene o tuvo saldo a favor: hay movimientos que consultar aunque el saldo sea 0. */
  tieneMovimientosSaldoFavor: boolean;
  membresias: OverdueMembershipDetail[];
}

/**
 * Estado de cuenta de una membresía (`OverdueMembershipDetailDto`), sin intereses, impuestos ni recargos. Se paga mes
 * vencido: la cuota de un periodo se paga desde que termina hasta el día 15 siguiente, y desde el 16 está vencida.
 */
export interface OverdueMembershipDetail {
  membresiaId: number;
  plan: string;
  estado: string;
  /** Último día del periodo sin pagar más antiguo. */
  fechaFin: string;
  /** Cuotas de periodos que ya terminaron y todavía se pagan a tiempo. */
  cuotasPorPagar: number;
  porPagarCOP: number;
  cuotasVencidas: number;
  deudaCOP: number;
  /** Periodo y fecha límite de la cuota sin pagar más antigua, la que cubre el próximo pago. */
  periodoDesde: string;
  periodoHasta: string;
  fechaLimitePago: string;
  /** Valor de esa cuota: la liquidación de asistencias de su mes o el precio del plan. */
  valorCuotaCOP: number;
  /** Abonos aprobados que todavía no completan esa cuota. */
  abonadoCuotaCOP: number;
  /** Abonos enviados que el contador aún no revisa: van aparte y no descuentan hasta que se aprueban. */
  abonosPendientesCOP: number;
  saldoCuotaCOP: number;
  /** Hasta qué día se cobra: hoy, o el día de la cancelación o del reemplazo. */
  fechaCorteMora: string;
  /** La membresía se canceló o la reemplazó otra: se cobran los periodos que terminaron y la deuda ya no crece. */
  moraCongelada: boolean;
  /** Falso para una membresía cancelada o reemplazada sin cuotas pendientes: el pago va a la vigente. */
  admitePagos: boolean;
}

export interface AttendanceBillingAuditItem {
  usuarioId: number;
  nombreCompleto: string;
  tipoDocumento: string;
  numeroDocumento: string;
  modalidad: string;
  categoria?: string | null;
  membresiaId?: number | null;
  planNombre: string;
  precioBasePlanCOP: number;
  anio: number;
  mes: number;
  asistenciasEfectivas: number;
  totalPresente: number;
  totalTarde: number;
  totalAusente: number;
  totalExcusa: number;
  tipoLiquidacionSugerida: 'COMPLETO' | 'MITAD' | string;
  montoSugeridoCOP: number;
  montoCasoEspecialSugeridoCOP: number;
  liquidacionGuardadaId?: number | null;
  estadoLiquidacionActual: 'SUGERIDA' | 'LIQUIDADA' | string;
  tipoLiquidacionAplicada: 'COMPLETO' | 'MITAD' | 'CASO_ESPECIAL' | string;
  montoFinalCobrarCOP: number;
  observacionLiquidacion?: string | null;
  fechaLiquidacion?: string | null;
}

export interface SettleMonthlyAttendanceDto {
  usuarioId: number;
  anio: number;
  mes: number;
  tipoLiquidacion: 'COMPLETO' | 'MITAD' | 'CASO_ESPECIAL' | 'AUTOMATICO';
  observacion?: string | null;
}

export interface Membership {
  id: number;
  usuarioId: number;
  planId: number;
  fechaInicio: string;
  fechaFin: string;
  estado: 'ACTIVA' | 'VENCIDA' | 'SUSPENDIDA' | 'PENDIENTE';
}

export interface LoginResponse {
  token: string;
  csrfToken?: string;
  tokenExpira?: string;
  usuario: User;
}

export interface Receipt {
  id: number;
  pagoId: number;
  nombreOriginal: string;
  estado: string;
}

export interface Competition {
  id: number;
  nombre: string;
  descripcion: string;
  fechaInicio: string;
  fechaFin: string;
  ubicacion: string;
  costoInscripcionCOP?: number;
  creadoEn: string;
}

/** Opción de los selectores del formulario de sesiones: identificador y nombre visible. */
export interface TrainingOption {
  id: number;
  nombre: string;
}

/** Sedes activas, entrenadores y categorías que la sesión iniciada puede elegir al programar o editar una sesión. */
export interface TrainingFormOptions {
  sedes: TrainingOption[];
  entrenadores: TrainingOption[];
  categorias?: string[];
}

export interface Training {
  id: number;
  entrenadorId: number;
  /** Nombre completo del entrenador responsable; llega vacío si ese usuario ya no existe. */
  entrenadorNombre?: string | null;
  sedeId: number;
  /** Nombre de la sede o modalidad (ESCUELA / CLUB). */
  sedeNombre?: string | null;
  categoria?: string | null;
  titulo: string;
  descripcion: string;
  fechaHora: string;
  fechaFin: string;
  capacidadMaxima: number;
  estado: string;
}

export type AttendanceStatus = 'PRESENTE' | 'AUSENTE' | 'TARDE' | 'EXCUSA';

export interface AttendanceMember {
  id: number;
  nombre: string;
  apellido: string;
  modalidad?: string;
  categoria?: string | null;
  edad?: number | null;
  asistio: boolean;
  estado?: AttendanceStatus | null;
  observaciones?: string | null;
}

export interface MemberAttendanceSessionDetail {
  entrenamientoId: number;
  titulo: string;
  categoriaEntrenamiento?: string | null;
  fechaHora: string;
  estado: AttendanceStatus | string;
  cuentaParaCobro: boolean;
  observaciones?: string | null;
}

export interface MemberMonthlyAttendanceSummary {
  usuarioId: number;
  nombreCompleto: string;
  tipoDocumento: string;
  numeroDocumento: string;
  modalidad: string;
  categoria?: string | null;
  edad?: number | null;
  anio: number;
  mes: number;
  totalAsistenciasEfectivas: number;
  totalPresente: number;
  totalTarde: number;
  totalAusente: number;
  totalExcusa: number;
  sesiones: MemberAttendanceSessionDetail[];
}

export interface Registration {
  id: number;
  usuarioId: number;
  competenciaId: number;
  fechaInscripcion: string;
  estado: string; // PENDIENTE | CONFIRMADA | PAGO | CANCELADA
  usuarioNombre?: string;
  competenciaNombre?: string;
  tieneEvaluacion?: boolean;
}

export interface PresetObservation {
  id: number;
  texto: string;
}

export interface Evaluation {
  id: number;
  inscripcionId: number;
  puntaje?: number;
  posicion?: number;
  desempeno?: string;
  observacionPredeterminadaId?: number | null;
  tipoObservacion?: 'PREDETERMINADA' | 'PROPIA' | string;
  observacionPropia?: string | null;
  comentarios?: string;
  evaluadoEn: string;
  evaluadoPorId: number;
  usuarioNombre?: string;
  competenciaNombre?: string;
}

export interface GuardianDto {
  orden: number;
  nombres: string;
  apellidos: string;
  telefono: string;
  tipoDocumento: DocumentType | string;
  identificacion: string;
  tipoSangre: string;
}

export interface SaveMedicalRecordDto {
  apellidos: string;
  tipoDocumento: DocumentType | string;
  identificacion: string;
  tipoSangre: string;
  eps: string;
  polizaSeguro?: string | null;
  acudientes: GuardianDto[];
}

export interface MedicalRecordDto extends SaveMedicalRecordDto {
  id: number;
  usuarioId: number;
  nombresMiembro: string;
  actualizadoEn: string;
}

export interface VirtualCarnet {
  usuarioId: number;
  clubId?: number | null;
  clubNombre?: string | null;
  nombreCompleto: string;
  rol: string;
  modalidad: string;
  categoria?: string | null;
  estadoCarnet: 'ACTIVO' | 'INACTIVO' | 'CLUB_SUSPENDIDO' | string;
  motivoEstado: string;
  clubSuspendido?: boolean;
  autorizadoEntrenarEnMora: boolean;
  tieneFoto: boolean;
  fotoUrl?: string | null;
  qrToken: string;
  qrVerificationPath: string;
  emitidoEnColombia: string;
}

export interface PublicCarnetVerification {
  clubNombre?: string | null;
  nombreCompleto: string;
  rol: string;
  modalidad: string;
  categoria?: string | null;
  estadoCarnet: 'ACTIVO' | 'INACTIVO' | 'CLUB_SUSPENDIDO' | string;
  motivoEstado?: string;
  clubSuspendido?: boolean;
  aptoBeneficiosComerciales: boolean;
  tieneFoto: boolean;
  fotoUrl?: string | null;
  verificadoEnColombia: string;
}

export interface AuditLogItem {
  id: number;
  clubId?: number | null;
  usuarioId?: number | null;
  usuarioNombre: string;
  usuarioCorreo: string;
  rol: string;
  accion: string;
  entidad: string;
  entidadId?: string | null;
  metodoHttp: string;
  ruta: string;
  codigoEstado: number;
  detalle: string;
  ipAddress?: string | null;
  fechaHoraColombia: string;
}

export interface AuditLogFilter {
  clubId?: number;
  rol?: string;
  usuarioId?: number;
  accion?: string;
  entidad?: string;
  desde?: string;
  hasta?: string;
  page?: number;
  pageSize?: number;
}

export interface AlertNotificationItem {
  tipo: string;
  severidad: 'INFO' | 'WARNING' | 'CRITICAL' | 'CELEBRATION' | string;
  usuarioId?: number | null;
  nombreUsuario: string;
  titulo: string;
  mensaje: string;
  montoAsociadoCOP?: number | null;
  diasRestantes?: number | null;
  esToastDirecto: boolean;
}

export interface AlertsPanelResponse {
  rolSolicitante: string;
  fechaHoraColombia: string;
  enVentanaPagoPrimeros15Dias: boolean;
  enVentanaAlertaTemprana8Al15: boolean;
  requiereActualizarDocumentoPropio: boolean;
  toastsInmediatos: AlertNotificationItem[];
  alertasVencimiento1Semana: AlertNotificationItem[];
  alertasCarteraEnMora: AlertNotificationItem[];
  alertasCumpleanosCalendario7Dias: UpcomingBirthday[];
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface PaymentSummary {
  pendientes: number;
  totalAprobadoCOP: number;
  totalPendienteCOP: number;
}

export interface IngresoMensual {
  anio: number;
  mes: number; // 1-12
  totalCOP: number;
}

export interface UsuariosMensual {
  anio: number;
  mes: number; // 1-12
  cantidad: number;
}

export interface MembresiasPorEstado {
  estado: string;
  cantidad: number;
}

export interface DashboardAlerts {
  miembrosSinAsistencia21Dias: number;
  membresiasPorVencer7Dias: number;
  deportistasEnMora: number;
  pagosPendientesRevision: number;
  totalAlertas?: number;
}

export type DashboardAlertType =
  | 'sin-asistencia'
  | 'por-vencer'
  | 'en-mora'
  | 'pagos-pendientes';

export interface InactiveAttendanceAlertItem {
  usuarioId: number;
  nombreCompleto: string;
  numeroDocumento: string;
  modalidad: string;
  categoria?: string | null;
  ultimaAsistencia?: string | null;
  diasSinAsistir?: number | null;
}

export interface DueSoonAlertItem {
  usuarioId: number;
  nombreCompleto: string;
  membresiaId: number;
  plan: string;
  cuotasPorPagar: number;
  porPagarCOP: number;
  fechaLimitePago: string;
  diasRestantes: number;
}

export interface OverdueMemberAlertItem {
  usuarioId: number;
  nombreCompleto: string;
  cuotasVencidas: number;
  deudaAcumuladaCOP: number;
  autorizadoEntrenarEnMora: boolean;
}

export interface PendingPaymentAlertItem {
  pagoId: number;
  usuarioId: number;
  nombreUsuario: string;
  tipoPago: string;
  montoCOP: number;
  fechaPago: string;
  tieneComprobante: boolean;
}

export interface DashboardAlertsDetail {
  generadoEn: string;
  tipoFiltro?: string | null;
  resumen: DashboardAlerts;
  sinAsistencia21Dias: InactiveAttendanceAlertItem[];
  cuotasPorVencer7Dias: DueSoonAlertItem[];
  deportistasEnMora: OverdueMemberAlertItem[];
  pagosPendientesRevision: PendingPaymentAlertItem[];
}

export interface DashboardStats {
  usuariosActivos: number;
  membresiasActivas: number;
  miembrosAlDia?: number;
  totalMiembrosDeportivos?: number;
  tasaMembresiasAlDiaPct?: number;
  ingresosMesCOP: number;
  ingresosAnualesCOP?: number;
  pagosPendientes: number;
  ingresosPorMes: IngresoMensual[];
  ingresosUltimos12Meses?: IngresoMensual[];
  membresiasPorEstado: MembresiasPorEstado[];
  nuevosUsuariosPorMes: UsuariosMensual[];
  alertasAccionables?: DashboardAlerts;
  generadoEn: string;
}

export interface ClubAdminAccount {
  id: number;
  clubId: number;
  nombreCompleto: string;
  correo: string;
  activo: boolean;
  creadoEn: string;
}

export interface ClubLicenseSummary {
  id: number;
  nombre: string;
  codigo: string;
  nit?: string | null;
  correoContacto?: string | null;
  telefonoContacto?: string | null;
  ciudad: string;
  planLicencia: 'MENSUAL' | 'SEMESTRAL' | 'ANUAL' | string;
  valorLicenciaCOP: number;
  estadoLicencia: 'ACTIVO' | 'SUSPENDIDO_PAGO' | 'INACTIVO' | string;
  estadoComercial: 'ACTIVO' | 'POR_VENCER' | 'EN_PERIODO_GRACIA' | 'MORA_VENCIDA' | 'SUSPENDIDO_PAGO' | 'INACTIVO' | string;
  activo: boolean;
  estaOperativo: boolean;
  fechaInicioLicencia: string;
  fechaVencimientoLicencia: string;
  diasGracia: number;
  motivoSuspension?: string | null;
  creadoEn: string;
  adminsActivos: number;
  totalUsuarios: number;
  deportistasActivos: number;
  sedesCount: number;
  ingresosDeportivosAprobadosCOP: number;
  totalPagadoLicenciasCOP: number;
  admins: ClubAdminAccount[];
}

export interface SuperAdminPlatformOverview {
  totalClubes: number;
  clubesActivos: number;
  clubesPorVencer: number;
  clubesEnGracia: number;
  clubesSuspendidos: number;
  totalUsuariosPlataforma: number;
  totalDeportistasPlataforma: number;
  recaudoLicenciasMesActualCOP: number;
  recaudoLicenciasHistoricoCOP: number;
  generadoEnColombia: string;
  clubes: ClubLicenseSummary[];
}

export interface CreateClubInput {
  nombre: string;
  codigo?: string;
  nit?: string;
  correoContacto?: string;
  telefonoContacto?: string;
  ciudad: string;
  planLicencia: 'MENSUAL' | 'SEMESTRAL' | 'ANUAL';
  valorLicenciaCOP: number;
  fechaVencimientoLicencia?: string;
  diasGracia: number;
  adminNombre: string;
  adminApellido: string;
  adminCorreo: string;
  adminContrasena: string;
  adminTipoDocumento?: string;
  adminNumeroDocumento?: string;
  planEscuelaPrecioCOP: number;
  planClubPrecioCOP: number;
}

export interface UpdateClubLicenseInput {
  nombre: string;
  nit?: string;
  correoContacto?: string;
  telefonoContacto?: string;
  ciudad: string;
  planLicencia: 'MENSUAL' | 'SEMESTRAL' | 'ANUAL';
  valorLicenciaCOP: number;
  fechaVencimientoLicencia: string;
  diasGracia: number;
}

export interface SetClubCascadeStatusInput {
  activo: boolean;
  estadoLicencia?: 'ACTIVO' | 'SUSPENDIDO_PAGO' | 'INACTIVO';
  motivo?: string;
}

export interface ClubCascadeStatusResult {
  clubId: number;
  clubNombre: string;
  activo: boolean;
  estadoLicencia: string;
  motivoSuspension?: string | null;
  usuariosAfectadosEnCascada: number;
  adminsEnClub: number;
  mensaje: string;
}

export interface CreateClubAdminInput {
  nombre: string;
  apellido: string;
  correo: string;
  contrasena: string;
  tipoDocumento?: string;
  numeroDocumento?: string;
}

export interface SetClubAdminStatusInput {
  activo: boolean;
  suspenderTodoElClubEnCascada: boolean;
  motivo?: string;
}

export interface LicensePayment {
  id: number;
  clubId: number;
  clubNombre: string;
  montoCOP: number;
  planLicencia: string;
  periodoCubierto: string;
  metodoPago: string;
  referencia?: string | null;
  fechaPago: string;
  fechaVencimientoAnterior?: string | null;
  nuevaFechaVencimiento: string;
  observaciones?: string | null;
  registradoPorId?: number | null;
  registradoPorNombre: string;
}

export interface RegisterLicensePaymentInput {
  montoCOP: number;
  planLicencia: 'MENSUAL' | 'SEMESTRAL' | 'ANUAL';
  periodoCubierto: string;
  metodoPago: string;
  referencia?: string;
  nuevaFechaVencimiento?: string;
  reactivarClubAutomaticamente: boolean;
  observaciones?: string;
}

export interface SupportClubSession {
  id: number;
  nombre: string;
  codigo: string;
}
