import { type SyntheticEvent, useEffect, useId, useRef, useState } from 'react';
import { AlertCircle, Clock } from 'lucide-react';
import type { SessionWarning, SessionWarningReason } from '../../context/useSessionKeeper';
import { markAutofocus } from '../../utils/dialogAutofocus';
import { formatRemaining } from '../../utils/duration';

interface SessionExpiryDialogProps {
  /** Aviso por mostrar; con null el diálogo está cerrado. */
  warning: SessionWarning | null;
  /** Alarga la sesión. Rechaza si no se pudo. */
  onExtend: () => Promise<void>;
  /** El diálogo se cerró sin alargar la sesión. */
  onDismiss: () => void;
  onLogout: () => void;
}

const LAST_MINUTE = 60_000;

/** Cierra la oración en la hora. Si la hora ya acaba en «a. m.» o «p. m.», ese punto también la cierra: no va otro. */
const endSentence = (hora: string) => (hora.endsWith('.') ? hora : `${hora}.`);

const REASON_TEXT: Record<SessionWarningReason, (hora: string) => string> = {
  idle: (hora) =>
    `No has usado el sistema en los últimos minutos. Para proteger tu cuenta, la sesión se cerrará a las ${hora} y se perderá lo que no hayas guardado.`,
  limit: (hora) =>
    `Tu sesión llegó a su tiempo máximo y se cerrará a las ${endSentence(hora)} Guarda lo que estés haciendo y vuelve a iniciar sesión.`,
  error: (hora) =>
    `No fue posible renovar tu sesión y se cerrará a las ${endSentence(hora)} Revisa tu conexión y elige seguir conectado.`,
};

const hourFormat = new Intl.DateTimeFormat('es-CO', { hour: 'numeric', minute: '2-digit' });

/**
 * Aviso de que la sesión está por terminar. <dialog> nativo abierto con showModal(): cubre la página y cualquier otro
 * diálogo abierto. El resultado se muestra dentro, porque un aviso flotante quedaría detrás.
 */
export default function SessionExpiryDialog({ warning, onExtend, onDismiss, onLogout }: SessionExpiryDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  const descriptionId = useId();
  const [extending, setExtending] = useState(false);
  const [failed, setFailed] = useState(false);
  const isOpen = warning !== null;

  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;

    if (isOpen && !dialog.open) {
      setFailed(false);
      dialog.showModal();
    } else if (!isOpen && dialog.open) {
      dialog.close();
    }
  }, [isOpen]);

  const extend = async () => {
    if (extending) return;
    setExtending(true);
    setFailed(false);
    try {
      await onExtend();
    } catch {
      setFailed(true);
    } finally {
      setExtending(false);
    }
  };

  // Con Esc la persona está ahí: es lo mismo que seguir conectada
  const handleCancel = (event: SyntheticEvent<HTMLDialogElement>) => {
    if (warning?.reason === 'limit') return;
    event.preventDefault();
    void extend();
  };

  const handleClose = () => {
    if (!dialogRef.current?.open) onDismiss();
  };

  return (
    <dialog
      ref={dialogRef}
      aria-labelledby={titleId}
      aria-describedby={descriptionId}
      onCancel={handleCancel}
      onClose={handleClose}
      className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
    >
      {warning && (
        <div className="space-y-4">
          <h1 id={titleId} className="flex items-center gap-2 text-base font-bold text-slate-100">
            <Clock size={18} className="shrink-0 text-amber-400" aria-hidden="true" />
            Tu sesión está por terminar
          </h1>
          <p id={descriptionId} className="text-xs leading-relaxed text-slate-300">
            {REASON_TEXT[warning.reason](hourFormat.format(warning.expiresAt))}
          </p>
          <Countdown expiresAt={warning.expiresAt} />

          {failed && (
            <p
              role="alert"
              className="flex items-start gap-1.5 rounded-xl border border-rose-500/30 bg-rose-500/10 p-3 text-xs text-rose-300"
            >
              <AlertCircle size={14} className="mt-px shrink-0" aria-hidden="true" />
              <span>
                <span className="sr-only">Error:</span> No se pudo renovar la sesión. Revisa tu conexión e intenta de nuevo.
              </span>
            </p>
          )}

          <div className="flex flex-wrap justify-end gap-2.5 border-t border-slate-800 pt-4">
            <button
              type="button"
              onClick={onLogout}
              className="rounded-xl bg-slate-800 px-4 py-2 text-xs font-semibold text-slate-300 hover:bg-slate-700"
            >
              Cerrar sesión
            </button>
            {warning.reason === 'limit' ? (
              <button
                ref={markAutofocus}
                type="button"
                onClick={() => dialogRef.current?.close()}
                className="rounded-xl bg-blue-600 px-4 py-2 text-xs font-semibold text-white hover:bg-blue-500"
              >
                Entendido
              </button>
            ) : (
              <button
                ref={markAutofocus}
                type="button"
                onClick={() => void extend()}
                className="rounded-xl bg-blue-600 px-4 py-2 text-xs font-semibold text-white hover:bg-blue-500"
              >
                {extending ? 'Renovando…' : 'Seguir conectado'}
              </button>
            )}
          </div>
        </div>
      )}
    </dialog>
  );
}

/** Cuenta regresiva. Solo el último minuto se anuncia: leer cada segundo no deja usar el diálogo con lector de pantalla. */
function Countdown({ expiresAt }: { expiresAt: number }) {
  const [now, setNow] = useState(Date.now);

  useEffect(() => {
    const interval = window.setInterval(() => setNow(Date.now()), 1_000);
    return () => window.clearInterval(interval);
  }, []);

  const left = Math.max(0, expiresAt - now);
  return (
    <>
      <p role="timer" className="text-sm font-semibold text-slate-100">
        Tiempo restante: {formatRemaining(left)}
      </p>
      <p role="alert" className="sr-only">
        {left <= LAST_MINUTE ? 'Queda menos de un minuto de sesión.' : ''}
      </p>
    </>
  );
}
