import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import {
  CheckCircle2,
  XCircle,
  AlertTriangle,
  ShieldCheck,
  User as UserIcon,
  Clock,
  ArrowLeft,
} from 'lucide-react';
import { PublicCarnetVerification } from '../../models';
import { carnetService } from '../../services/api/carnetService';
import { formatColombiaDateTime } from '../../utils/colombiaTime';
import sportifyLogo from '../../assets/sportify-logo.svg';

export default function PublicCarnetVerifyPage() {
  const { qrToken } = useParams<{ qrToken: string }>();
  const [verification, setVerification] = useState<PublicCarnetVerification | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!qrToken) return;
    let active = true;
    setLoading(true);
    setError(null);

    carnetService
      .verifyPublicQr(qrToken)
      .then((data) => {
        if (active) setVerification(data);
      })
      .catch((err: any) => {
        if (active) {
          setError(
            err?.response?.data?.message ||
              'El código QR escaneado no corresponde a un carnet válido de Sportify Club.'
          );
        }
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [qrToken]);

  const isClubSuspended =
    verification?.estadoCarnet === 'CLUB_SUSPENDIDO' || Boolean(verification?.clubSuspendido);
  const isActive = verification?.estadoCarnet === 'ACTIVO' && !isClubSuspended;
  const photoUrl =
    qrToken && verification?.tieneFoto
      ? carnetService.resolvePhotoUrl(qrToken, true)
      : null;

  return (
    <main className="min-h-screen bg-slate-950 text-slate-100 flex items-center justify-center p-4">
      <div className="max-w-md w-full bg-slate-900/90 backdrop-blur-xl border border-slate-800 rounded-3xl p-6 shadow-2xl space-y-5">
        <div className="flex items-center justify-between border-b border-slate-800 pb-4">
          <div className="flex items-center gap-3">
            <div className="w-10 h-10 rounded-xl bg-blue-600/20 border border-blue-500/30 flex items-center justify-center">
              <img src={sportifyLogo} alt="Logo Sportify Club" width={22} height={22} />
            </div>
            <div>
              <span className="text-[10px] font-bold uppercase tracking-widest text-blue-400 block">
                Verificación Pública QR
              </span>
              <h1 className="text-base font-bold text-slate-100">SPORTIFY CLUB MANAGER</h1>
            </div>
          </div>
          <ShieldCheck size={20} className="text-emerald-400" />
        </div>

        {loading ? (
          <div className="py-12 text-center space-y-3 animate-pulse">
            <div className="w-24 h-24 rounded-full bg-slate-800 mx-auto" />
            <div className="h-5 w-48 bg-slate-800 rounded mx-auto" />
            <div className="h-8 w-32 bg-slate-800 rounded-full mx-auto" />
          </div>
        ) : error || !verification ? (
          <div className="py-8 text-center space-y-3">
            <XCircle size={44} className="mx-auto text-rose-400" />
            <h2 className="text-lg font-bold text-rose-300">Carnet No Válido</h2>
            <p className="text-xs text-slate-400">{error}</p>
          </div>
        ) : (
          <div className="text-center space-y-4">
            <div className="w-28 h-28 mx-auto rounded-2xl bg-slate-950 border-2 border-blue-500/40 overflow-hidden flex items-center justify-center shadow-lg">
              {photoUrl ? (
                <img
                  src={photoUrl}
                  alt={`Foto de ${verification.nombreCompleto}`}
                  className="w-full h-full object-cover"
                />
              ) : (
                <UserIcon size={44} className="text-slate-500" />
              )}
            </div>

            <div>
              <h2 className="text-xl font-bold text-slate-100">{verification.nombreCompleto}</h2>
              {verification.clubNombre && (
                <p className="text-xs font-semibold text-slate-300 mt-0.5">
                  Organización: {verification.clubNombre}
                </p>
              )}
              <div className="flex items-center justify-center gap-2 mt-1.5 flex-wrap">
                <span className="px-2.5 py-0.5 rounded-lg bg-blue-500/15 text-blue-300 border border-blue-500/30 text-xs font-bold">
                  {verification.rol}
                </span>
                <span className="px-2.5 py-0.5 rounded-lg bg-indigo-500/15 text-indigo-300 border border-indigo-500/30 text-xs font-bold">
                  {verification.modalidad}
                </span>
                {verification.categoria && (
                  <span className="px-2.5 py-0.5 rounded-lg bg-emerald-500/15 text-emerald-300 border border-emerald-500/30 text-xs font-bold">
                    {verification.categoria}
                  </span>
                )}
              </div>
            </div>

            <div
              data-testid="public-carnet-status-card"
              className={`p-4 rounded-2xl border ${
                isClubSuspended
                  ? 'bg-amber-500/15 border-amber-500/40 text-amber-200'
                  : isActive
                    ? 'bg-emerald-500/15 border-emerald-500/40 text-emerald-200'
                    : 'bg-rose-500/15 border-rose-500/40 text-rose-200'
              }`}
            >
              <div className="flex items-center justify-center gap-2 text-lg font-extrabold">
                {isClubSuspended ? (
                  <AlertTriangle size={22} aria-hidden="true" />
                ) : isActive ? (
                  <CheckCircle2 size={22} aria-hidden="true" />
                ) : (
                  <XCircle size={22} aria-hidden="true" />
                )}
                <span>
                  {isClubSuspended
                    ? 'CLUB SUSPENDIDO TEMPORALMENTE'
                    : `ESTADO: ${verification.estadoCarnet}`}
                </span>
              </div>
              <p className="text-xs mt-1">
                {isClubSuspended
                  ? verification.motivoEstado ||
                    'El servicio de este club se encuentra suspendido temporalmente. Carnet sin vigencia operativa.'
                  : verification.aptoBeneficiosComerciales
                    ? 'Apto para convenios, descuentos comerciales e ingreso deportivo.'
                    : 'Inactivo para convenios comerciales en este momento.'}
              </p>
            </div>

            <div className="text-[11px] text-slate-400 flex items-center justify-center gap-1.5 pt-2">
              <Clock size={12} className="text-blue-400" />
              <span>Verificado (UTC-5): {formatColombiaDateTime(verification.verificadoEnColombia)}</span>
            </div>
          </div>
        )}

        <div className="pt-3 border-t border-slate-800 text-center">
          <Link
            to="/"
            className="inline-flex items-center gap-1.5 text-xs font-semibold text-blue-400 hover:text-blue-300"
          >
            <ArrowLeft size={13} /> Volver al portal Sportify Club
          </Link>
        </div>
      </div>
    </main>
  );
}
