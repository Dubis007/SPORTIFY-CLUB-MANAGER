import React, { useEffect, useId, useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import TableRegion from '../../components/common/TableRegion';
import FieldError from '../../components/common/FieldError';
import toast from 'react-hot-toast';
import {
  DollarSign,
  Download,
  Check,
  X,
  Clock,
  AlertTriangle,
  PlusCircle,
  CreditCard,
  Eye,
  FileText,
  Calculator,
  ShieldAlert,
} from 'lucide-react';
import { useAdminPaymentsViewModel } from '../../viewmodels/useAdminPaymentsViewModel';
import { PAYMENT_PAGE_SIZES } from '../../viewmodels/usePaymentList';
import { Competition, Payment, TipoPago } from '../../models';
import { describePayment } from '../../utils/paymentLabels';
import { competitionService } from '../../services/competitions/competitionService';
import Pagination from '../../components/Pagination';
import DocumentViewerModal from '../../components/common/DocumentViewerModal';
import { useDocumentViewer } from '../../components/common/useDocumentViewer';
import AttendanceBillingPanel from '../../components/payments/AttendanceBillingPanel';
import OverduePortfolioPanel, {
  type OverduePortfolioViewFilter,
} from '../../components/payments/OverduePortfolioPanel';
import PaymentFiltersBar from '../../components/payments/PaymentFiltersBar';
import PaymentReviewButtons from '../../components/payments/PaymentReviewButtons';
import { saldoFavorGeneradoTexto } from '../../utils/membershipDebt';
import { MIN_PAYMENT_COP } from '../../services/api/paymentService';
import { markAutofocus } from '../../utils/dialogAutofocus';

type AdminPaymentsTab = 'pagos' | 'manual' | 'liquidacion' | 'mora';

const parseTabParam = (value: string | null): AdminPaymentsTab =>
  value === 'manual' || value === 'liquidacion' || value === 'mora' ? value : 'pagos';

const parseEstadoParam = (value: string | null): Payment['estado'] | undefined =>
  value === 'PENDIENTE' || value === 'APROBADO' || value === 'RECHAZADO' ? value : undefined;

const parseMoraViewParam = (value: string | null): OverduePortfolioViewFilter =>
  value === 'por-vencer' || value === 'en-mora' ? value : 'todos';

const MAX_PAYMENT_COP = 999_999_999;

interface ManualPaymentErrors {
  usuarioId?: string;
  competenciaId?: string;
  descripcionConcepto?: string;
  montoCOP?: string;
}

const validateManualAmount = (raw: string): string | undefined => {
  const trimmed = raw.trim();
  if (!trimmed) return 'Ingresa el monto del pago en COP.';
  const amount = Number(trimmed);
  if (!Number.isFinite(amount)) return 'Ingresa un monto numérico válido.';
  if (!Number.isInteger(amount)) return 'El monto debe ser un valor en pesos, sin centavos.';
  if (amount < MIN_PAYMENT_COP) return 'El monto mínimo permitido es $1.000 COP.';
  if (amount > MAX_PAYMENT_COP) return 'El monto máximo permitido es $999.999.999 COP.';
  return undefined;
};

export default function AdminPaymentsPage() {
  const captionId = useId();
  const [searchParams] = useSearchParams();
  const urlTab = parseTabParam(searchParams.get('tab'));
  const urlEstado = parseEstadoParam(searchParams.get('estado'));
  const urlMoraView = parseMoraViewParam(searchParams.get('vista'));

  const {
    payments,
    summary,
    options,
    filters,
    applyFilters,
    loading,
    loaded,
    saving,
    error,
    page,
    pageSize,
    totalCount,
    totalPages,
    setPage,
    changePageSize,
    approvePayment,
    rejectPayment,
    registerManualPayment,
    downloadAttachment,
    getReceiptPreview,
    getVoucherPreviewUrl,
    downloadReport,
  } = useAdminPaymentsViewModel(urlEstado ? { estado: urlEstado } : undefined);

  const [activeTab, setActiveTab] = useState<AdminPaymentsTab>(urlTab);
  const prevSearchRef = useRef(searchParams.toString());

  useEffect(() => {
    const serialized = searchParams.toString();
    if (serialized === prevSearchRef.current) return;
    prevSearchRef.current = serialized;
    setActiveTab(urlTab);
    if (urlEstado !== undefined) {
      applyFilters({ estado: urlEstado });
    }
  }, [searchParams, urlTab, urlEstado, applyFilters]);
  const [rejectingPayment, setRejectingPayment] = useState<Payment | null>(null);
  const [comentario, setComentario] = useState('');
  const rejectDialogRef = useRef<HTMLDialogElement>(null);
  const { openDocument, viewerProps } = useDocumentViewer();

  useEffect(() => {
    const dialog = rejectDialogRef.current;
    if (!dialog) return;
    if (rejectingPayment && !dialog.open) dialog.showModal();
    else if (!rejectingPayment && dialog.open) dialog.close();
  }, [rejectingPayment]);

  const closeRejectDialog = () => rejectDialogRef.current?.close();
  const [competitions, setCompetitions] = useState<Competition[]>([]);

  const [manualPayment, setManualPayment] = useState({
    usuarioId: '',
    membresiaId: '',
    tipoPago: 'MENSUALIDAD_TOTAL' as TipoPago,
    competenciaId: '',
    descripcionConcepto: '',
    montoCOP: '',
  });
  const [manualErrors, setManualErrors] = useState<ManualPaymentErrors>({});
  const [amountEdited, setAmountEdited] = useState(false);
  const manualMemberRef = useRef<HTMLSelectElement>(null);
  const manualCompetitionRef = useRef<HTMLSelectElement>(null);
  const manualConceptRef = useRef<HTMLInputElement>(null);
  const manualAmountRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (typeof competitionService.getAll === 'function') {
      competitionService
        .getAll()
        .then((list) => setCompetitions(list ?? []))
        .catch(() => {});
    }
  }, []);

  const handleApprove = async (id: number) => {
    const approved = await approvePayment(id);
    if (approved) {
      toast.success(`Pago #${id} aprobado exitosamente.${saldoFavorGeneradoTexto(approved.saldoFavorGeneradoCOP)}`);
    }
  };

  // Cada rechazo empieza sin motivo: el de uno cancelado no debe quedar escrito para otro deportista
  const openReject = (payment: Payment) => {
    setComentario('');
    setRejectingPayment(payment);
  };

  const handleReject = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!rejectingPayment || comentario.trim().length < 10) {
      toast.error('El comentario de rechazo requiere mínimo 10 caracteres.');
      return;
    }

    const success = await rejectPayment(rejectingPayment.id, comentario);
    if (success) {
      toast.success(`Pago #${rejectingPayment.id} rechazado.`);
      setRejectingPayment(null);
    }
  };

  const handleManualPaymentSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const nextErrors: ManualPaymentErrors = {};
    if (!manualPayment.usuarioId) {
      nextErrors.usuarioId = 'Debes seleccionar un miembro.';
    }
    if (manualPayment.tipoPago === 'COMPETENCIA' && !manualPayment.competenciaId) {
      nextErrors.competenciaId = 'Debes seleccionar la competencia asociada al pago.';
    }
    if (manualPayment.tipoPago === 'OTRO' && !manualPayment.descripcionConcepto.trim()) {
      nextErrors.descripcionConcepto = 'La descripción del concepto es obligatoria cuando el tipo de pago es OTRO.';
    }
    const amountError = validateManualAmount(manualPayment.montoCOP);
    if (amountError) {
      nextErrors.montoCOP = amountError;
    }

    setManualErrors(nextErrors);
    if (Object.keys(nextErrors).length > 0) {
      if (nextErrors.usuarioId) manualMemberRef.current?.focus();
      else if (nextErrors.competenciaId) manualCompetitionRef.current?.focus();
      else if (nextErrors.descripcionConcepto) manualConceptRef.current?.focus();
      else if (nextErrors.montoCOP) manualAmountRef.current?.focus();
      return;
    }

    const payload = {
      usuarioId: parseInt(manualPayment.usuarioId, 10),
      membresiaId: manualPayment.membresiaId
        ? parseInt(manualPayment.membresiaId, 10)
        : undefined,
      tipoPago: manualPayment.tipoPago,
      competenciaId:
        manualPayment.tipoPago === 'COMPETENCIA' && manualPayment.competenciaId
          ? parseInt(manualPayment.competenciaId, 10)
          : undefined,
      descripcionConcepto:
        manualPayment.tipoPago === 'OTRO'
          ? manualPayment.descripcionConcepto.trim()
          : undefined,
      montoCOP: Number(manualPayment.montoCOP),
    };

    const created = await registerManualPayment(payload);
    if (created) {
      toast.success(
        `Pago registrado y aprobado exitosamente.${saldoFavorGeneradoTexto(created.saldoFavorGeneradoCOP)}`
      );
      setManualErrors({});
      setAmountEdited(false);
      setManualPayment({
        usuarioId: '',
        membresiaId: '',
        tipoPago: 'MENSUALIDAD_TOTAL',
        competenciaId: '',
        descripcionConcepto: '',
        montoCOP: '',
      });
      setActiveTab('pagos');
    }
  };

  const handleDownloadReceipt = async (pagoId: number) => {
    const ok = await downloadAttachment(pagoId);
    if (ok) {
      toast.success(`Comprobante #${pagoId} descargado.`);
    } else {
      toast.error('Este pago no cuenta con soporte adjunto.');
    }
  };

  const handleOpenVoucherPdf = async (pagoId: number) => {
    const blobUrl = await getVoucherPreviewUrl(pagoId);
    if (blobUrl) {
      openDocument({
        url: blobUrl,
        mimeType: 'application/pdf',
        title: `Colilla del pago #${pagoId}`,
      });
    } else {
      toast.error('No fue posible generar la colilla PDF oficial.');
    }
  };

  const handleViewReceipt = async (pagoId: number) => {
    const file = await getReceiptPreview(pagoId);
    if (file) {
      openDocument({
        url: file.url,
        mimeType: file.mimeType,
        title: `Comprobante del pago #${pagoId}`,
        downloadName: file.fileName,
      });
    } else {
      toast.error('No fue posible abrir el comprobante de este pago.');
    }
  };

  const getStatusBadge = (estado: string) => {
    switch (estado) {
      case 'APROBADO':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-emerald-500/15 text-emerald-400 border border-emerald-500/30">
            <Check size={12} /> Aprobado
          </span>
        );
      case 'RECHAZADO':
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-rose-500/15 text-rose-400 border border-rose-500/30">
            <X size={12} /> Rechazado
          </span>
        );
      default:
        return (
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full text-xs font-semibold bg-amber-500/15 text-amber-400 border border-amber-500/30">
            <Clock size={12} /> Pendiente
          </span>
        );
    }
  };

  const formatCurrency = (amount: number) =>
    new Intl.NumberFormat('es-CO', {
      style: 'currency',
      currency: 'COP',
      minimumFractionDigits: 0,
    }).format(amount);

  if (loading && !loaded) {
    return (
      <div className="space-y-6 animate-pulse" data-testid="admin-payments-skeleton">
        <div className="h-12 bg-slate-800/80 rounded-xl w-1/3" />
        <div className="grid grid-cols-1 md:grid-cols-2 gap-5">
          <div className="h-24 bg-slate-900 rounded-xl border border-slate-800" />
          <div className="h-24 bg-slate-900 rounded-xl border border-slate-800" />
        </div>
        <div className="h-64 bg-slate-900 rounded-xl border border-slate-800" />
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row justify-between sm:items-end border-b border-slate-800 pb-4 gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-100 flex items-center gap-2">
            <DollarSign size={24} className="text-blue-400" /> Gestión Financiera de Pagos
          </h1>
          <p className="text-slate-400 text-xs mt-1">
            Auditoría de comprobantes, aprobación de membresías y exportación de reportes
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => setActiveTab('pagos')}
            className={`px-3.5 py-2 rounded-xl text-xs font-semibold flex items-center gap-1.5 transition-colors ${
              activeTab === 'pagos'
                ? 'bg-blue-600 text-white'
                : 'bg-slate-900 text-slate-300 border border-slate-800 hover:bg-slate-800'
            }`}
          >
            <CreditCard size={14} /> Historial y Auditoría
          </button>
          <button
            type="button"
            onClick={() => setActiveTab('manual')}
            className={`px-3.5 py-2 rounded-xl text-xs font-semibold flex items-center gap-1.5 transition-colors ${
              activeTab === 'manual'
                ? 'bg-blue-600 text-white'
                : 'bg-slate-900 text-slate-300 border border-slate-800 hover:bg-slate-800'
            }`}
          >
            <PlusCircle size={14} /> Registrar Ingreso Manual
          </button>
          <button
            type="button"
            onClick={() => setActiveTab('liquidacion')}
            className={`px-3.5 py-2 rounded-xl text-xs font-semibold flex items-center gap-1.5 transition-colors ${
              activeTab === 'liquidacion'
                ? 'bg-blue-600 text-white'
                : 'bg-slate-900 text-slate-300 border border-slate-800 hover:bg-slate-800'
            }`}
          >
            <Calculator size={14} /> Liquidación por Asistencias
          </button>
          <button
            type="button"
            onClick={() => setActiveTab('mora')}
            className={`px-3.5 py-2 rounded-xl text-xs font-semibold flex items-center gap-1.5 transition-colors ${
              activeTab === 'mora'
                ? 'bg-blue-600 text-white'
                : 'bg-slate-900 text-slate-300 border border-slate-800 hover:bg-slate-800'
            }`}
          >
            <ShieldAlert size={14} /> Cartera en Mora
          </button>
          <button
            type="button"
            onClick={downloadReport}
            className="px-3.5 py-2 bg-slate-800 hover:bg-slate-700 text-slate-100 border border-slate-700 rounded-xl text-xs font-semibold flex items-center gap-1.5"
          >
            <Download size={14} className="text-blue-400" /> Exportar PDF
          </button>
        </div>
      </div>

      {error && (
        <div role="alert" className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl flex items-center text-xs">
          <AlertTriangle size={18} className="mr-2" /> {error}
        </div>
      )}

      {activeTab === 'pagos' && (
        <>
          <div className="grid grid-cols-1 md:grid-cols-2 gap-5">
            <div className="bg-slate-900/90 rounded-xl p-5 border border-slate-800 flex items-center gap-4">
              <div className="w-12 h-12 bg-amber-500/15 border border-amber-500/30 text-amber-400 rounded-xl flex items-center justify-center">
                <Clock size={22} />
              </div>
              <div>
                <p className="text-xs text-slate-400 font-semibold uppercase">Pagos Pendientes</p>
                <p className="text-2xl font-bold text-slate-100">{summary.pendientes}</p>
              </div>
            </div>
            <div className="bg-slate-900/90 rounded-xl p-5 border border-slate-800 flex items-center gap-4">
              <div className="w-12 h-12 bg-emerald-500/15 border border-emerald-500/30 text-emerald-400 rounded-xl flex items-center justify-center">
                <DollarSign size={22} />
              </div>
              <div>
                <p className="text-xs text-slate-400 font-semibold uppercase">Recaudo Aprobado</p>
                <p className="text-2xl font-bold text-slate-100">
                  {formatCurrency(summary.totalAprobadoCOP)}
                </p>
              </div>
            </div>
          </div>

          <PaymentFiltersBar filters={filters} totalCount={totalCount} loading={loading} onApply={applyFilters} />

          <div className="bg-slate-900/90 rounded-xl overflow-hidden border border-slate-800">
            <TableRegion captionId={captionId}>
              <table className="w-full text-left border-collapse">
                <caption id={captionId} className="sr-only">Pagos registrados</caption>
                <thead>
                  <tr className="bg-slate-950/70 border-b border-slate-800 text-xs uppercase tracking-wider text-slate-400">
                    <th scope="col" className="p-4 font-semibold">ID</th>
                    <th scope="col" className="p-4 font-semibold">Usuario</th>
                    <th scope="col" className="p-4 font-semibold">Monto</th>
                    <th scope="col" className="p-4 font-semibold">Fecha</th>
                    <th scope="col" className="p-4 font-semibold text-center">Estado</th>
                    <th scope="col" className="p-4 font-semibold text-right">Acciones</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-800/80 text-sm">
                  {payments.length === 0 ? (
                    <tr>
                      <td colSpan={6} className="p-8 text-center text-slate-400">
                        No hay pagos con estos filtros.
                      </td>
                    </tr>
                  ) : (
                    payments.map((payment) => (
                      <tr key={payment.id} className="hover:bg-slate-800/40">
                        <td className="p-4 font-mono text-xs text-slate-400">#{payment.id}</td>
                        <td className="p-4 font-medium text-slate-100">
                          <div>{payment.nombreUsuario}</div>
                          <div className="text-[11px] text-slate-400 mt-0.5">
                            {describePayment(payment.tipoPago, payment.competenciaNombre ?? payment.descripcionConcepto)}
                          </div>
                        </td>
                        <td className="p-4 font-bold text-slate-100">
                          {formatCurrency(payment.montoCOP)}
                        </td>
                        <td className="p-4 text-slate-400 text-xs">
                          {new Date(payment.fechaPago).toLocaleDateString('es-CO')}
                        </td>
                        <td className="p-4 text-center">
                          {getStatusBadge(payment.estado)}
                          {payment.comentarioRechazo && (
                            <p className="mx-auto mt-1.5 max-w-52 break-words text-left text-[11px] text-slate-400">
                              <span className="font-semibold text-slate-300">Motivo:</span> {payment.comentarioRechazo}
                            </p>
                          )}
                        </td>
                        <td className="p-4 text-right space-x-2 whitespace-nowrap">
                          <button
                            type="button"
                            aria-label={`Ver colilla PDF del pago #${payment.id}`}
                            onClick={() => handleOpenVoucherPdf(payment.id)}
                            className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-medium bg-indigo-600/20 text-indigo-300 hover:bg-indigo-600/30 border border-indigo-500/30"
                          >
                            <FileText size={12} aria-hidden="true" /> Colilla PDF
                          </button>
                          {payment.tieneComprobante && (
                            <button
                              type="button"
                              aria-label={`Descargar soporte del pago #${payment.id}`}
                              onClick={() => handleDownloadReceipt(payment.id)}
                              className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-medium bg-slate-800 text-slate-200 hover:bg-slate-700 border border-slate-700"
                            >
                              <Download size={12} aria-hidden="true" /> Soporte
                            </button>
                          )}
                          {payment.tieneComprobante && (
                            <button
                              type="button"
                              aria-label={`Ver comprobante del pago #${payment.id}`}
                              onClick={() => handleViewReceipt(payment.id)}
                              className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-xs font-medium bg-blue-600/20 text-blue-300 hover:bg-blue-600/30 border border-blue-500/30"
                            >
                              <Eye size={12} aria-hidden="true" /> Ver Comprobante
                            </button>
                          )}
                          {payment.estado === 'PENDIENTE' && (
                            <PaymentReviewButtons
                              payment={payment}
                              saving={saving}
                              onApprove={handleApprove}
                              onReject={openReject}
                            />
                          )}
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </TableRegion>
            <Pagination
              page={page}
              pageSize={pageSize}
              totalCount={totalCount}
              totalPages={totalPages}
              loading={loading}
              pageSizeOptions={PAYMENT_PAGE_SIZES}
              onPageChange={setPage}
              onPageSizeChange={changePageSize}
            />
          </div>
        </>
      )}

      {activeTab === 'manual' && (
        <div className="bg-slate-900/90 rounded-2xl border border-slate-800 p-6 max-w-2xl">
          <h2 className="font-bold text-lg text-slate-100 mb-4 flex items-center gap-2">
            <PlusCircle size={20} className="text-blue-400" /> Registrar Ingreso (Aprobado Inmediato)
          </h2>
          <form onSubmit={handleManualPaymentSubmit} noValidate className="space-y-4">
            <div>
              <label htmlFor="manual-payment-member" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                Miembro
              </label>
              <select
                ref={manualMemberRef}
                id="manual-payment-member"
                required
                aria-invalid={manualErrors.usuarioId ? 'true' : 'false'}
                aria-describedby={manualErrors.usuarioId ? 'manual-payment-member-error' : undefined}
                className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500 aria-[invalid=true]:border-rose-500"
                value={manualPayment.usuarioId}
                onChange={(e) => {
                  setManualPayment({ ...manualPayment, usuarioId: e.target.value });
                  if (manualErrors.usuarioId && e.target.value) {
                    setManualErrors((prev) => ({ ...prev, usuarioId: undefined }));
                  }
                }}
              >
                <option value="">Seleccione el miembro...</option>
                {options.members.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.nombre} {m.apellido}
                  </option>
                ))}
              </select>
              <FieldError id="manual-payment-member-error" message={manualErrors.usuarioId} />
            </div>
            <div>
              <label htmlFor="manual-payment-type" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                Tipo de Pago
              </label>
              <select
                id="manual-payment-type"
                className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500"
                value={manualPayment.tipoPago}
                onChange={(e) => {
                  setManualPayment({
                    ...manualPayment,
                    tipoPago: e.target.value as TipoPago,
                  });
                  setManualErrors((prev) => ({
                    ...prev,
                    competenciaId: undefined,
                    descripcionConcepto: undefined,
                  }));
                }}
              >
                <option value="MENSUALIDAD_TOTAL">MENSUALIDAD TOTAL (Liquidación / Plan)</option>
                <option value="ABONO_PARCIAL">ABONO PARCIAL (Sin recargos)</option>
                <option value="COMPETENCIA">COMPETENCIA (Inscripción a Torneo)</option>
                <option value="OTRO">OTRO (Concepto Adicional)</option>
              </select>
            </div>
            <div>
              <label htmlFor="manual-payment-membership" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                Membresía a Pagar (Opcional)
              </label>
              <select
                id="manual-payment-membership"
                className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500"
                value={manualPayment.membresiaId}
                onChange={(e) =>
                  setManualPayment({ ...manualPayment, membresiaId: e.target.value })
                }
              >
                <option value="">Ninguna - Cobro adicional</option>
                {manualPayment.usuarioId &&
                  options.memberships.filter(
                    (mem) => mem.usuarioId.toString() === manualPayment.usuarioId
                  ).map((mem) => (
                    <option key={mem.id} value={mem.id}>
                      Plan {mem.plan} - {mem.estado}
                    </option>
                  ))}
              </select>
            </div>
            {manualPayment.tipoPago === 'COMPETENCIA' && (
              <div>
                <label htmlFor="manual-payment-competition" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                  Competencia Asociada (Obligatoria *)
                </label>
                <select
                  ref={manualCompetitionRef}
                  id="manual-payment-competition"
                  required
                  aria-invalid={manualErrors.competenciaId ? 'true' : 'false'}
                  aria-describedby={manualErrors.competenciaId ? 'manual-payment-competition-error' : undefined}
                  className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500 aria-[invalid=true]:border-rose-500"
                  value={manualPayment.competenciaId}
                  onChange={(e) => {
                    const compId = e.target.value;
                    const found = competitions.find((c) => String(c.id) === compId);
                    setManualPayment({
                      ...manualPayment,
                      competenciaId: compId,
                      montoCOP: found?.costoInscripcionCOP
                        ? String(found.costoInscripcionCOP)
                        : manualPayment.montoCOP,
                    });
                    if (manualErrors.competenciaId && compId) {
                      setManualErrors((prev) => ({ ...prev, competenciaId: undefined }));
                    }
                  }}
                >
                  <option value="">Seleccione la competencia...</option>
                  {competitions.map((comp) => (
                    <option key={comp.id} value={comp.id}>
                      {comp.nombre} — ${(comp.costoInscripcionCOP ?? 50000).toLocaleString('es-CO')} COP
                    </option>
                  ))}
                </select>
                <FieldError id="manual-payment-competition-error" message={manualErrors.competenciaId} />
              </div>
            )}
            {manualPayment.tipoPago === 'OTRO' && (
              <div>
                <label htmlFor="manual-payment-concept" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                  Descripción del Concepto (Obligatoria *)
                </label>
                <input
                  ref={manualConceptRef}
                  id="manual-payment-concept"
                  type="text"
                  maxLength={300}
                  required
                  aria-invalid={manualErrors.descripcionConcepto ? 'true' : 'false'}
                  aria-describedby={manualErrors.descripcionConcepto ? 'manual-payment-concept-error' : undefined}
                  placeholder="Ej. Uniforme oficial de competencia, patines..."
                  value={manualPayment.descripcionConcepto}
                  onChange={(e) => {
                    setManualPayment({ ...manualPayment, descripcionConcepto: e.target.value });
                    if (manualErrors.descripcionConcepto && e.target.value.trim()) {
                      setManualErrors((prev) => ({ ...prev, descripcionConcepto: undefined }));
                    }
                  }}
                  className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500 aria-[invalid=true]:border-rose-500"
                />
                <FieldError id="manual-payment-concept-error" message={manualErrors.descripcionConcepto} />
              </div>
            )}
            <div>
              <label htmlFor="manual-payment-amount" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                Monto (COP)
              </label>
              <input
                ref={manualAmountRef}
                id="manual-payment-amount"
                type="number"
                required
                min={MIN_PAYMENT_COP}
                max={MAX_PAYMENT_COP}
                step={1}
                aria-invalid={manualErrors.montoCOP ? 'true' : 'false'}
                aria-describedby={manualErrors.montoCOP ? 'manual-payment-amount-error' : undefined}
                value={manualPayment.montoCOP}
                onChange={(e) => {
                  const val = e.target.value;
                  setManualPayment({ ...manualPayment, montoCOP: val });
                  setAmountEdited(true);
                  if (manualErrors.montoCOP && !validateManualAmount(val)) {
                    setManualErrors((prev) => ({ ...prev, montoCOP: undefined }));
                  }
                }}
                onBlur={() => {
                  if (!amountEdited) return;
                  const err = validateManualAmount(manualPayment.montoCOP);
                  if (err) setManualErrors((prev) => ({ ...prev, montoCOP: err }));
                }}
                className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 placeholder-slate-400 outline-none focus:border-blue-500 aria-[invalid=true]:border-rose-500"
                placeholder="120000"
              />
              <FieldError id="manual-payment-amount-error" message={manualErrors.montoCOP} />
            </div>
            <button
              type="submit"
              disabled={saving}
              className="bg-blue-600 text-white px-4 py-2.5 rounded-xl font-semibold text-sm w-full hover:bg-blue-500 disabled:opacity-50"
            >
              {saving ? 'Registrando...' : 'Registrar Pago en Sistema'}
            </button>
          </form>
        </div>
      )}

      {activeTab === 'liquidacion' && <AttendanceBillingPanel />}

      {activeTab === 'mora' && <OverduePortfolioPanel initialView={urlMoraView} />}

      <dialog
        ref={rejectDialogRef}
        aria-labelledby="reject-payment-title"
        onClose={() => {
          if (rejectingPayment && !rejectDialogRef.current?.open) setRejectingPayment(null);
        }}
        className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
      >
        {rejectingPayment && (
          <>
            <div className="flex items-center justify-between mb-3">
              <h1 id="reject-payment-title" className="text-lg font-bold text-rose-400 flex items-center gap-2">
                <AlertTriangle size={22} aria-hidden="true" /> Rechazar Pago #{rejectingPayment.id}
              </h1>
              <button
                type="button"
                onClick={closeRejectDialog}
                aria-label="Cerrar rechazo de pago"
                className="text-slate-400 hover:text-slate-200 p-1"
              >
                <X size={18} aria-hidden="true" />
              </button>
            </div>
            <form onSubmit={handleReject} className="space-y-4">
              <textarea
                ref={markAutofocus}
                required
                aria-label="Motivo del rechazo del pago"
                maxLength={300}
                minLength={10}
                rows={3}
                value={comentario}
                onChange={(e) => setComentario(e.target.value)}
                className="w-full px-3.5 py-2.5 bg-slate-950 border border-slate-800 rounded-xl text-sm text-slate-100 placeholder-slate-400 outline-none focus:border-blue-500"
                placeholder="Motivo del rechazo (mínimo 10 caracteres)..."
              />
              <div className="flex justify-end gap-2.5">
                <button
                  type="button"
                  onClick={closeRejectDialog}
                  className="px-4 py-2 text-xs font-semibold bg-slate-800 text-slate-200 rounded-xl"
                >
                  Cancelar
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="px-4 py-2 text-xs font-semibold bg-rose-600 text-white rounded-xl hover:bg-rose-500 disabled:opacity-50"
                >
                  {saving ? 'Rechazando...' : 'Confirmar Rechazo'}
                </button>
              </div>
            </form>
          </>
        )}
      </dialog>

      <DocumentViewerModal {...viewerProps} />
    </div>
  );
}
