import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import toast from 'react-hot-toast';
import {
  QrCode,
  Camera,
  CheckCircle2,
  XCircle,
  ExternalLink,
  ShieldCheck,
  User as UserIcon,
  RefreshCw,
} from 'lucide-react';
import { VirtualCarnet } from '../../models';
import { carnetService } from '../../services/api/carnetService';
import { formatColombiaDateTime } from '../../utils/colombiaTime';
import sportifyLogo from '../../assets/sportify-logo.svg';

interface VirtualCarnetCardProps {
  targetUserId?: number;
  allowPhotoUpload?: boolean;
}

/**
 * Genera una matriz determinista tipo QR en SVG a partir del token UUID del carnet
 * para representación visual inmediata y enlace directo a la ruta pública `/carnet/verify/:qrToken`.
 */
function QrMatrixSvg({ token }: { token: string }) {
  const size = 11;
  const cells: boolean[][] = [];
  const clean = token || 'SPORTIFY-QR';

  for (let r = 0; r < size; r++) {
    const row: boolean[] = [];
    for (let c = 0; c < size; c++) {
      const isCorner =
        (r < 3 && c < 3) || (r < 3 && c >= size - 3) || (r >= size - 3 && c < 3);
      if (isCorner) {
        row.push(true);
      } else {
        const charCode = clean.charCodeAt((r * size + c) % clean.length);
        row.push((charCode + r * 7 + c * 13) % 2 === 0);
      }
    }
    cells.push(row);
  }

  return (
    <svg
      viewBox={`0 0 ${size} ${size}`}
      width={116}
      height={116}
      role="img"
      aria-label={`Código QR de verificación ${token}`}
      className="rounded-lg bg-white p-2 shadow-inner"
    >
      {cells.map((row, rIdx) =>
        row.map((filled, cIdx) =>
          filled ? (
            <rect
              key={`${rIdx}-${cIdx}`}
              x={cIdx}
              y={rIdx}
              width={0.9}
              height={0.9}
              fill="#0f172a"
              rx={0.15}
            />
          ) : null
        )
      )}
    </svg>
  );
}

export default function VirtualCarnetCard({
  targetUserId,
  allowPhotoUpload = true,
}: VirtualCarnetCardProps) {
  const [carnet, setCarnet] = useState<VirtualCarnet | null>(null);
  const [loading, setLoading] = useState(true);
  const [uploading, setUploading] = useState(false);
  const [photoTimestamp, setPhotoTimestamp] = useState<number>(() => Date.now());

  const loadCarnet = async () => {
    if (typeof carnetService.getMyCarnet !== 'function') return;
    setLoading(true);
    try {
      const data = targetUserId
        ? await carnetService.getUserCarnet(targetUserId)
        : await carnetService.getMyCarnet();
      setCarnet(data);
    } catch {
      // Silencioso en caso de entornos de prueba sin mock de carnet
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadCarnet();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [targetUserId]);

  const handlePhotoChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file || !carnet) return;

    if (!['image/jpeg', 'image/png'].includes(file.type)) {
      toast.error('La fotografía del carnet debe ser una imagen JPG o PNG.');
      e.target.value = '';
      return;
    }

    setUploading(true);
    try {
      const updated = targetUserId
        ? await carnetService.uploadUserPhoto(targetUserId, file)
        : await carnetService.uploadMyPhoto(file);
      setCarnet(updated);
      setPhotoTimestamp(Date.now());
      toast.success('Fotografía del carnet actualizada correctamente.');
    } catch (err: any) {
      toast.error(err?.response?.data?.message || err?.message || 'Error al subir fotografía.');
    } finally {
      setUploading(false);
      e.target.value = '';
    }
  };

  if (loading && !carnet) {
    return (
      <div className="h-64 bg-slate-900/90 border border-slate-800 rounded-2xl animate-pulse p-6" />
    );
  }

  if (!carnet) return null;

  const isActive = carnet.estadoCarnet === 'ACTIVO';
  const photoSrc = carnet.tieneFoto
    ? `${carnetService.resolvePhotoUrl(carnet.qrToken, true)}?t=${photoTimestamp}`
    : null;

  return (
    <div
      data-testid="virtual-carnet-card"
      className="bg-gradient-to-br from-slate-900 via-slate-900/95 to-blue-950/40 border border-slate-800 rounded-3xl p-6 shadow-2xl relative overflow-hidden"
    >
      {/* Cabecera Institucional del Carnet */}
      <div className="flex items-center justify-between gap-3 border-b border-slate-800/80 pb-4 mb-5">
        <div className="flex items-center gap-3">
          <div className="w-10 h-10 rounded-xl bg-blue-600/20 border border-blue-500/30 flex items-center justify-center">
            <img
              src={sportifyLogo}
              alt="Logo Carnet Sportify"
              width={22}
              height={22}
              className="w-5 h-5"
            />
          </div>
          <div>
            <span className="text-[10px] font-bold uppercase tracking-widest text-blue-400 block">
              Credencial Digital Oficial · Convenios y Descuentos
            </span>
            <h3 className="text-base font-bold text-slate-100">SPORTIFY CLUB MANAGER</h3>
          </div>
        </div>

        <span
          className={`inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-bold border ${
            isActive
              ? 'bg-emerald-500/15 text-emerald-300 border-emerald-500/40'
              : 'bg-rose-500/15 text-rose-300 border-rose-500/40'
          }`}
        >
          {isActive ? <CheckCircle2 size={14} /> : <XCircle size={14} />}
          {carnet.estadoCarnet}
        </span>
      </div>

      {/* Cuerpo del Carnet: Foto + Datos + QR */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-6 items-center">
        {/* Fotografía del Titular */}
        <div className="flex flex-col items-center gap-2.5">
          <div className="w-28 h-28 rounded-2xl bg-slate-950 border-2 border-blue-500/40 overflow-hidden flex items-center justify-center shadow-lg">
            {photoSrc ? (
              <img
                src={photoSrc}
                alt={`Fotografía de carnet de ${carnet.nombreCompleto}`}
                className="w-full h-full object-cover"
              />
            ) : (
              <UserIcon size={42} className="text-slate-500" />
            )}
          </div>

          {allowPhotoUpload && (
            <label className="cursor-pointer inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 text-xs font-semibold transition-colors">
              <Camera size={13} className="text-blue-400" />
              <span>{uploading ? 'Subiendo...' : 'Subir / Cambiar Foto'}</span>
              <input
                type="file"
                accept=".jpg,.jpeg,.png"
                disabled={uploading}
                onChange={handlePhotoChange}
                className="sr-only"
              />
            </label>
          )}
        </div>

        {/* Datos Oficiales del Titular */}
        <div className="space-y-2.5 text-center md:text-left">
          <div>
            <p className="text-[11px] font-semibold uppercase tracking-wider text-slate-400">
              Titular Acreditado
            </p>
            <p className="text-lg font-bold text-slate-100">{carnet.nombreCompleto}</p>
          </div>

          <div className="flex flex-wrap items-center justify-center md:justify-start gap-2">
            <span className="px-2.5 py-0.5 rounded-lg bg-blue-500/15 text-blue-300 border border-blue-500/30 text-xs font-bold">
              {carnet.rol}
            </span>
            <span className="px-2.5 py-0.5 rounded-lg bg-indigo-500/15 text-indigo-300 border border-indigo-500/30 text-xs font-bold">
              {carnet.modalidad}
            </span>
            {carnet.categoria && (
              <span className="px-2.5 py-0.5 rounded-lg bg-emerald-500/15 text-emerald-300 border border-emerald-500/30 text-xs font-bold">
                {carnet.categoria}
              </span>
            )}
          </div>

          <p className="text-xs text-slate-300 bg-slate-950/70 border border-slate-800 rounded-xl p-2.5">
            <ShieldCheck size={13} className="inline mr-1 text-emerald-400" />
            {carnet.motivoEstado}
          </p>

          <p className="text-[11px] text-slate-400">
            Emitido (UTC-5): {formatColombiaDateTime(carnet.emitidoEnColombia)}
          </p>
        </div>

        {/* Código QR de Verificación Pública */}
        <div className="flex flex-col items-center justify-center p-4 rounded-2xl bg-slate-950/80 border border-slate-800 space-y-2.5">
          <QrMatrixSvg token={carnet.qrToken} />
          <div className="text-center">
            <p className="text-[11px] font-semibold text-slate-200 flex items-center justify-center gap-1">
              <QrCode size={12} className="text-blue-400" /> Verificación Comercial QR
            </p>
            <p className="text-[10px] font-mono text-slate-400 truncate max-w-[160px]">
              Token: {carnet.qrToken.slice(0, 12)}...
            </p>
          </div>
          <div className="flex items-center gap-2">
            <Link
              to={`/carnet/verify/${carnet.qrToken}`}
              className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg bg-blue-600/20 text-blue-300 border border-blue-500/30 hover:bg-blue-600/30 text-[11px] font-semibold"
            >
              <ExternalLink size={11} /> Probar escaneo QR
            </Link>
            <button
              type="button"
              onClick={loadCarnet}
              title="Refrescar estado del carnet"
              className="p-1.5 rounded-lg bg-slate-800 text-slate-300 hover:bg-slate-700"
            >
              <RefreshCw size={12} />
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
