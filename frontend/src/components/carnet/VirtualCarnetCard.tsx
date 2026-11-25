import React, { useCallback, useEffect, useRef, useState } from 'react';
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
import CarnetQrCode from './CarnetQrCode';

interface VirtualCarnetCardProps {
  targetUserId?: number;
  allowPhotoUpload?: boolean;
}

export default function VirtualCarnetCard({
  targetUserId,
  allowPhotoUpload = true,
}: VirtualCarnetCardProps) {
  const [carnet, setCarnet] = useState<VirtualCarnet | null>(null);
  const [failed, setFailed] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [photoTimestamp, setPhotoTimestamp] = useState<number>(() => Date.now());
  // Una respuesta que llega tarde no reemplaza a otra más reciente: traería un código QR que ya no sirve
  const lastRequest = useRef(0);

  const loadCarnet = useCallback(async () => {
    const request = ++lastRequest.current;
    try {
      const data = targetUserId
        ? await carnetService.getUserCarnet(targetUserId)
        : await carnetService.getMyCarnet();
      if (request !== lastRequest.current) return;
      setCarnet(data);
      setFailed(false);
    } catch {
      if (request === lastRequest.current) setFailed(true);
    }
  }, [targetUserId]);

  useEffect(() => {
    setCarnet(null);
    void loadCarnet();

    // El carnet se deja abierto en el celular: al volver pudieron cambiar los datos y, con ellos, el código QR
    const onVisibilityChange = () => {
      if (document.visibilityState === 'visible') void loadCarnet();
    };
    document.addEventListener('visibilitychange', onVisibilityChange);
    return () => document.removeEventListener('visibilitychange', onVisibilityChange);
  }, [loadCarnet]);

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
      lastRequest.current += 1; // Lo que se haya pedido antes de subir la foto ya no vale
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

  if (!carnet) {
    return failed ? (
      <div
        role="alert"
        className="flex flex-wrap items-center justify-between gap-3 bg-slate-900/90 border border-slate-800 rounded-2xl p-5 text-xs text-slate-300"
      >
        <span>No fue posible cargar el carnet.</span>
        <button
          type="button"
          onClick={() => void loadCarnet()}
          className="px-3 py-1.5 rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 text-xs font-semibold"
        >
          Intentar de nuevo
        </button>
      </div>
    ) : (
      <div className="h-64 bg-slate-900/90 border border-slate-800 rounded-2xl animate-pulse p-6" />
    );
  }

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
            <h2 className="text-base font-bold text-slate-100">SPORTIFY CLUB MANAGER</h2>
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
            // El input real está oculto (sr-only): la etiqueta muestra el anillo cuando el input tiene el foco del teclado
            <label className="cursor-pointer inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 text-xs font-semibold transition-colors has-[:focus-visible]:outline has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-blue-400">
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
          <CarnetQrCode qrToken={carnet.qrToken} holderName={carnet.nombreCompleto} />
          <div className="text-center">
            <p className="text-[11px] font-semibold text-slate-200 flex items-center justify-center gap-1">
              <QrCode size={12} className="text-blue-400" /> Verificación Comercial QR
            </p>
            <p className="text-[10px] font-mono text-slate-400 truncate max-w-[160px]">
              Token: {carnet.qrToken.slice(0, 12)}...
            </p>
            <p className="text-[11px] text-slate-400 max-w-[200px] mt-1">
              Si cambian tus datos o tu foto se genera otro código y este deja de servir.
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
              onClick={() => void loadCarnet()}
              aria-label="Refrescar estado del carnet"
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
