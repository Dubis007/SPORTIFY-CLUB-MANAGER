import React, { useEffect, useId, useState } from 'react';
import TableRegion from '../../components/common/TableRegion';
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
  Search,
  Calculator,
  ShieldAlert,
} from 'lucide-react';
import {
  useAdminPaymentsViewModel,
  PaymentStatusFilter,
} from '../../viewmodels/useAdminPaymentsViewModel';
import { Competition, Payment, TipoPago } from '../../models';
import { describePayment } from '../../utils/paymentLabels';
import { competitionService } from '../../services/competitions/competitionService';
import Pagination from '../../components/Pagination';
import DocumentViewerModal from '../../components/common/DocumentViewerModal';
import { useDocumentViewer } from '../../components/common/useDocumentViewer';
import AttendanceBillingPanel from '../../components/payments/AttendanceBillingPanel';
import OverduePortfolioPanel from '../../components/payments/OverduePortfolioPanel';
import { saldoFavorGeneradoTexto } from '../../utils/membershipDebt';

export default function AdminPaymentsPage() {
  const captionId = useId();
  const {
    payments,
    filteredPayments,
    summary,
    options,
    statusFilter,
    setStatusFilter,
    searchTerm,
    setSearchTerm,
    loading,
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
  } = useAdminPaymentsViewModel();

  const [activeTab, setActiveTab] = useState<'pagos' | 'manual' | 'liquidacion' | 'mora'>('pagos');
  const [rejectingPayment, setRejectingPayment] = useState<Payment | null>(null);
  const [comentario, setComentario] = useState('');
  const { openDocument, viewerProps } = useDocumentViewer();
  const [competitions, setCompetitions] = useState<Competition[]>([]);

  const [manualPayment, setManualPayment] = useState({
    usuarioId: '',
    membresiaId: '',
    tipoPago: 'MENSUALIDAD_TOTAL' as TipoPago,
    competenciaId: '',
    descripcionConcepto: '',
    montoCOP: '',
  });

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
      setComentario('');
    }
  };

  const handleManualPaymentSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (manualPayment.tipoPago === 'COMPETENCIA' && !manualPayment.competenciaId) {
      toast.error('Debes seleccionar la competencia asociada al pago.');
      return;
    }
    if (manualPayment.tipoPago === 'OTRO' && !manualPayment.descripcionConcepto.trim()) {
      toast.error('La descripción del concepto es obligatoria cuando el tipo de pago es OTRO.');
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
      montoCOP: parseFloat(manualPayment.montoCOP),
    };

    const created = await registerManualPayment(payload);
    if (created) {
      toast.success(
        `Pago registrado y aprobado exitosamente.${saldoFavorGeneradoTexto(created.saldoFavorGeneradoCOP)}`
      );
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

  if (loading && payments.length === 0) {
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
        <div className="p-4 bg-rose-500/10 border border-rose-500/30 text-rose-300 rounded-xl flex items-center text-xs">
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
                <h3 className="text-2xl font-bold text-slate-100">{summary.pendientes}</h3>
              </div>
            </div>
            <div className="bg-slate-900/90 rounded-xl p-5 border border-slate-800 flex items-center gap-4">
              <div className="w-12 h-12 bg-emerald-500/15 border border-emerald-500/30 text-emerald-400 rounded-xl flex items-center justify-center">
                <DollarSign size={22} />
              </div>
              <div>
                <p className="text-xs text-slate-400 font-semibold uppercase">Recaudo Aprobado</p>
                <h3 className="text-2xl font-bold text-slate-100">
                  {formatCurrency(summary.totalAprobadoCOP)}
                </h3>
              </div>
            </div>
          </div>

          <div className="flex flex-col sm:flex-row gap-3 items-stretch sm:items-center justify-between bg-slate-900/70 p-3.5 rounded-xl border border-slate-800">
            <div className="relative flex-1">
              <Search size={15} className="absolute left-3 top-1/2 -translate-y-1/2 text-slate-400" aria-hidden="true" />
              <input
                type="text"
                aria-label="Buscar por usuario o ID de pago"
                value={searchTerm}
                onChange={(e) => setSearchTerm(e.target.value)}
                placeholder="Buscar por usuario o ID de pago..."
                className="w-full pl-9 pr-3 py-2 bg-slate-950 border border-slate-800 rounded-lg text-xs text-slate-100 placeholder-slate-400 outline-none focus:border-blue-500"
              />
            </div>
            <div className="flex items-center gap-1.5 flex-wrap">
              {(['TODOS', 'PENDIENTE', 'APROBADO', 'RECHAZADO'] as PaymentStatusFilter[]).map(
                (st) => (
                  <button
                    key={st}
                    type="button"
                    onClick={() => setStatusFilter(st)}
                    className={`px-3 py-1.5 rounded-lg text-xs font-semibold transition-colors ${
                      statusFilter === st
                        ? 'bg-blue-600 text-white'
                        : 'bg-slate-950 text-slate-300 border border-slate-800 hover:bg-slate-800'
                    }`}
                  >
                    {st}
                  </button>
                )
              )}
            </div>
          </div>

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
                  {filteredPayments.length === 0 ? (
                    <tr>
                      <td colSpan={6} className="p-8 text-center text-slate-400">
                        No hay pagos registrados para los filtros seleccionados.
                      </td>
                    </tr>
                  ) : (
                    filteredPayments.map((payment) => (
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
                            <>
                              <button
                                type="button"
                                aria-label={`Aprobar pago #${payment.id} de ${payment.nombreUsuario}`}
                                onClick={() => handleApprove(payment.id)}
                                className="px-3 py-1 bg-emerald-600 hover:bg-emerald-500 text-white rounded-lg text-xs font-semibold"
                              >
                                Aprobar
                              </button>
                              <button
                                type="button"
                                aria-label={`Rechazar pago #${payment.id} de ${payment.nombreUsuario}`}
                                onClick={() => setRejectingPayment(payment)}
                                className="px-3 py-1 bg-rose-600 text-white hover:bg-rose-500 rounded-lg text-xs font-semibold"
                              >
                                Rechazar
                              </button>
                            </>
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
              onPageChange={setPage}
              onPageSizeChange={changePageSize}
            />
          </div>
        </>
      )}

      {activeTab === 'manual' && (
        <div className="bg-slate-900/90 rounded-2xl border border-slate-800 p-6 max-w-2xl">
          <h3 className="font-bold text-lg text-slate-100 mb-4 flex items-center gap-2">
            <PlusCircle size={20} className="text-blue-400" /> Registrar Ingreso (Aprobado Inmediato)
          </h3>
          <form onSubmit={handleManualPaymentSubmit} className="space-y-4">
            <div>
              <label htmlFor="manual-payment-member" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                Miembro
              </label>
              <select
                id="manual-payment-member"
                required
                className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500"
                value={manualPayment.usuarioId}
                onChange={(e) =>
                  setManualPayment({ ...manualPayment, usuarioId: e.target.value })
                }
              >
                <option value="">Seleccione el miembro...</option>
                {options.members.map((m) => (
                  <option key={m.id} value={m.id}>
                    {m.nombre} {m.apellido}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label htmlFor="manual-payment-type" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                Tipo de Pago
              </label>
              <select
                id="manual-payment-type"
                className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500"
                value={manualPayment.tipoPago}
                onChange={(e) =>
                  setManualPayment({
                    ...manualPayment,
                    tipoPago: e.target.value as TipoPago,
                  })
                }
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
                  id="manual-payment-competition"
                  required
                  className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500"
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
                  }}
                >
                  <option value="">Seleccione la competencia...</option>
                  {competitions.map((comp) => (
                    <option key={comp.id} value={comp.id}>
                      {comp.nombre} — ${(comp.costoInscripcionCOP ?? 50000).toLocaleString('es-CO')} COP
                    </option>
                  ))}
                </select>
              </div>
            )}
            {manualPayment.tipoPago === 'OTRO' && (
              <div>
                <label htmlFor="manual-payment-concept" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                  Descripción del Concepto (Obligatoria *)
                </label>
                <input
                  id="manual-payment-concept"
                  type="text"
                  maxLength={300}
                  required
                  placeholder="Ej. Uniforme oficial de competencia, patines..."
                  value={manualPayment.descripcionConcepto}
                  onChange={(e) =>
                    setManualPayment({ ...manualPayment, descripcionConcepto: e.target.value })
                  }
                  className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 outline-none focus:border-blue-500"
                />
              </div>
            )}
            <div>
              <label htmlFor="manual-payment-amount" className="block text-xs font-semibold uppercase text-slate-300 mb-1">
                Monto (COP)
              </label>
              <input
                id="manual-payment-amount"
                type="number"
                required
                min="1000"
                value={manualPayment.montoCOP}
                onChange={(e) =>
                  setManualPayment({ ...manualPayment, montoCOP: e.target.value })
                }
                className="w-full border border-slate-800 bg-slate-950 rounded-xl px-3.5 py-2.5 text-sm text-slate-100 placeholder-slate-400 outline-none focus:border-blue-500"
                placeholder="120000"
              />
            </div>
            <button
              type="submit"
              className="bg-blue-600 text-white px-4 py-2.5 rounded-xl font-semibold text-sm w-full hover:bg-blue-500"
            >
              Registrar Pago en Sistema
            </button>
          </form>
        </div>
      )}

      {activeTab === 'liquidacion' && <AttendanceBillingPanel />}

      {activeTab === 'mora' && <OverduePortfolioPanel />}

      {rejectingPayment && (
        <div
          role="dialog"
          aria-modal="true"
          aria-labelledby="reject-payment-title"
          className="fixed inset-0 bg-slate-950/80 backdrop-blur-sm flex items-center justify-center p-4 z-50"
        >
          <div className="bg-slate-900 border border-slate-800 rounded-2xl shadow-2xl max-w-md w-full p-6">
            <h2 id="reject-payment-title" className="text-lg font-bold text-rose-400 flex items-center gap-2 mb-3">
              <AlertTriangle size={22} aria-hidden="true" /> Rechazar Pago #{rejectingPayment.id}
            </h2>
            <form onSubmit={handleReject} className="space-y-4">
              <textarea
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
                  onClick={() => setRejectingPayment(null)}
                  className="px-4 py-2 text-xs font-semibold bg-slate-800 text-slate-200 rounded-xl"
                >
                  Cancelar
                </button>
                <button
                  type="submit"
                  className="px-4 py-2 text-xs font-semibold bg-rose-600 text-white rounded-xl hover:bg-rose-500"
                >
                  Confirmar Rechazo
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      <DocumentViewerModal {...viewerProps} />
    </div>
  );
}
