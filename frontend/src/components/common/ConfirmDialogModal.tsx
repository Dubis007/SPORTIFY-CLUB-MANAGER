import React, { useCallback, useEffect, useId, useRef, useState } from 'react';
import { AlertTriangle, ShieldAlert, CheckCircle2, X } from 'lucide-react';
import { markAutofocus } from '../../utils/dialogAutofocus';

export type ConfirmDialogVariant = 'danger' | 'warning' | 'primary';

export interface ConfirmDialogModalProps {
  isOpen: boolean;
  title: string;
  description: string;
  confirmLabel?: string;
  cancelLabel?: string;
  variant?: ConfirmDialogVariant;
  loading?: boolean;
  onConfirm: () => void | Promise<void>;
  onClose: () => void;
}

export interface ConfirmRequestOptions {
  title: string;
  description: string;
  confirmLabel?: string;
  cancelLabel?: string;
  variant?: ConfirmDialogVariant;
  onConfirm: () => void | Promise<void>;
}

const VARIANT_STYLES: Record<
  ConfirmDialogVariant,
  {
    iconBox: string;
    button: string;
    Icon: React.ComponentType<{ size?: number; className?: string }>;
  }
> = {
  danger: {
    iconBox: 'bg-rose-500/15 border-rose-500/30 text-rose-400',
    button: 'bg-rose-600 hover:bg-rose-500 text-white',
    Icon: ShieldAlert,
  },
  warning: {
    iconBox: 'bg-amber-500/15 border-amber-500/30 text-amber-400',
    button: 'bg-amber-600 hover:bg-amber-500 text-white',
    Icon: AlertTriangle,
  },
  primary: {
    iconBox: 'bg-blue-500/15 border-blue-500/30 text-blue-400',
    button: 'bg-blue-600 hover:bg-blue-500 text-white',
    Icon: CheckCircle2,
  },
};

export function useConfirmDialog() {
  const [state, setState] = useState<ConfirmRequestOptions | null>(null);
  const [loading, setLoading] = useState(false);

  const requestConfirm = useCallback((options: ConfirmRequestOptions) => {
    setState(options);
  }, []);

  const handleClose = useCallback(() => {
    if (loading) return;
    setState(null);
  }, [loading]);

  const handleConfirm = useCallback(async () => {
    if (!state) return;
    setLoading(true);
    try {
      await state.onConfirm();
      setState((current) => (current === state ? null : current));
    } finally {
      setLoading(false);
    }
  }, [state]);

  const confirmDialogProps: ConfirmDialogModalProps = {
    isOpen: state !== null,
    title: state?.title ?? '',
    description: state?.description ?? '',
    confirmLabel: state?.confirmLabel,
    cancelLabel: state?.cancelLabel,
    variant: state?.variant ?? 'danger',
    loading,
    onConfirm: handleConfirm,
    onClose: handleClose,
  };

  return { requestConfirm, confirmDialogProps };
}

export default function ConfirmDialogModal({
  isOpen,
  title,
  description,
  confirmLabel = 'Confirmar',
  cancelLabel = 'Cancelar',
  variant = 'danger',
  loading = false,
  onConfirm,
  onClose,
}: ConfirmDialogModalProps) {
  const titleId = useId();
  const descriptionId = useId();
  const cancelButtonRef = useRef<HTMLButtonElement>(null);
  const dialogRef = useRef<HTMLDialogElement>(null);

  // <dialog> nativo con showModal(): el navegador deja inerte la página, contiene el foco, cierra con Esc y
  // devuelve el foco al control que lo abrió.
  useEffect(() => {
    const dialog = dialogRef.current;
    if (!dialog) return;

    if (isOpen && !dialog.open) {
      dialog.showModal();
    } else if (!isOpen && dialog.open) {
      dialog.close();
    }
  }, [isOpen]);

  // Si cambia el paso dentro de una doble confirmación mientras el diálogo sigue abierto (o se perdió el foco al
  // deshabilitar botones durante `loading`), esperar a que termine la transición (`!loading`) y devolver el foco al
  // botón seguro ("Cancelar"), ya que un botón con `disabled` no acepta foco del navegador.
  const pendingStepFocusRef = useRef(false);
  const previousStepKeyRef = useRef(`${title}\0${description}`);

  useEffect(() => {
    const stepKey = `${title}\0${description}`;
    if (isOpen && stepKey !== previousStepKeyRef.current) {
      pendingStepFocusRef.current = true;
    } else if (!isOpen) {
      pendingStepFocusRef.current = false;
    }
    previousStepKeyRef.current = stepKey;
  }, [isOpen, title, description]);

  useEffect(() => {
    if (!isOpen || loading || !dialogRef.current?.open) return;
    if (pendingStepFocusRef.current || !dialogRef.current.contains(document.activeElement)) {
      pendingStepFocusRef.current = false;
      cancelButtonRef.current?.focus();
    }
  }, [isOpen, loading, title, description]);

  const handleCancel = (event: React.SyntheticEvent<HTMLDialogElement>) => {
    if (loading) {
      event.preventDefault();
    }
  };

  const handleRequestClose = () => {
    if (loading) return;
    dialogRef.current?.close();
  };

  const handleDialogClose = () => {
    if (isOpen && !dialogRef.current?.open) {
      onClose();
    }
  };

  const { iconBox, button, Icon } = VARIANT_STYLES[variant];

  return (
    <dialog
      ref={dialogRef}
      role="alertdialog"
      aria-labelledby={titleId}
      aria-describedby={descriptionId}
      onCancel={handleCancel}
      onClose={handleDialogClose}
      className="m-auto w-[calc(100%-2rem)] max-w-md rounded-2xl border border-slate-800 bg-slate-900 p-6 text-slate-100 shadow-2xl backdrop:bg-slate-950/80 backdrop:backdrop-blur-sm"
    >
      {isOpen && (
        <>
          <div className="flex items-start justify-between gap-3">
            <div className="flex items-start gap-3">
              <div
                className={`w-10 h-10 rounded-xl border flex items-center justify-center shrink-0 ${iconBox}`}
                aria-hidden="true"
              >
                <Icon size={20} />
              </div>
              <div>
                <h1 id={titleId} className="text-base font-bold text-slate-100">
                  {title}
                </h1>
                <p id={descriptionId} className="mt-1.5 text-xs text-slate-300 leading-relaxed">
                  {description}
                </p>
              </div>
            </div>

            <button
              type="button"
              disabled={loading}
              onClick={handleRequestClose}
              aria-label="Cerrar confirmación"
              className="rounded-lg p-1 text-slate-300 hover:bg-slate-800 hover:text-slate-100 disabled:opacity-40"
            >
              <X size={16} aria-hidden="true" />
            </button>
          </div>

          <div className="mt-6 flex justify-end gap-2.5 border-t border-slate-800 pt-4">
            <button
              ref={(node) => {
                cancelButtonRef.current = node;
                markAutofocus(node);
              }}
              type="button"
              disabled={loading}
              onClick={handleRequestClose}
              className="px-4 py-2 rounded-xl text-xs font-semibold bg-slate-800 hover:bg-slate-700 text-slate-200 border border-slate-700 disabled:opacity-40 transition-colors"
            >
              {cancelLabel}
            </button>
            <button
              type="button"
              disabled={loading}
              onClick={() => void onConfirm()}
              className={`px-4 py-2 rounded-xl text-xs font-semibold disabled:opacity-50 transition-colors ${button}`}
            >
              {loading ? 'Procesando...' : confirmLabel}
            </button>
          </div>
        </>
      )}
    </dialog>
  );
}
