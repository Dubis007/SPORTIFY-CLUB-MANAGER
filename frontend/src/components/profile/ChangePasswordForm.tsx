import { useRef, useState, type FormEvent } from 'react';
import { AlertCircle, CheckCircle2, Eye, EyeOff } from 'lucide-react';
import { PASSWORD_HINT, newPasswordInputProps, type PasswordChange } from '../../utils/password';

interface ChangePasswordFormProps {
  /** Prefijo de los id: "member", "coach", "accountant". */
  idPrefix: string;
  /** Cuenta: con ella el gestor del navegador actualiza la contraseña guardada que corresponde. */
  correo?: string;
  /** Devuelve null si el servidor la cambió o el motivo del rechazo. */
  onSubmit: (data: PasswordChange) => Promise<string | null>;
}

const MISMATCH = 'Las contraseñas no coinciden. Escribe la misma en los dos campos.';
const inputClass =
  'w-full bg-slate-950 border border-slate-800 rounded-xl px-3.5 py-2 text-sm text-slate-100 outline-none focus:border-blue-500 [&:user-invalid]:border-red-500';

/** Cambio de contraseña de los tres perfiles. El resultado se muestra en el formulario, no en un aviso al inicio de la página. */
export default function ChangePasswordForm({ idPrefix, correo, onSubmit }: ChangePasswordFormProps) {
  const confirmRef = useRef<HTMLInputElement>(null);
  const [visible, setVisible] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [done, setDone] = useState(false);

  const ids = {
    current: `${idPrefix}-current-password`,
    next: `${idPrefix}-new-password`,
    hint: `${idPrefix}-new-password-hint`,
    confirm: `${idPrefix}-confirm-password`,
  };
  const type = visible ? 'text' : 'password';

  const handleSubmit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault();
    const form = e.currentTarget;
    const data = new FormData(form);
    const newPassword = String(data.get('newPassword'));
    setError('');
    setDone(false);

    if (newPassword !== data.get('confirmPassword')) {
      confirmRef.current?.setCustomValidity(MISMATCH);
      confirmRef.current?.reportValidity();
      return;
    }

    setSaving(true);
    const motivo = await onSubmit({ currentPassword: String(data.get('currentPassword')), newPassword });
    setSaving(false);
    if (motivo) {
      setError(motivo);
      return;
    }
    form.reset();
    setVisible(false);
    setDone(true);
  };

  return (
    <form
      onSubmit={handleSubmit}
      // Al corregir cualquiera de las dos, el aviso de que no coinciden deja de bloquear el envío
      onInput={() => confirmRef.current?.setCustomValidity('')}
      className="space-y-4"
    >
      <input type="text" name="username" autoComplete="username" value={correo ?? ''} readOnly hidden />
      <div>
        <label htmlFor={ids.current} className="block text-xs text-slate-300 mb-1">
          Contraseña Actual
        </label>
        <input
          id={ids.current}
          name="currentPassword"
          type={type}
          autoComplete="current-password"
          required
          className={inputClass}
        />
      </div>
      <div>
        <label htmlFor={ids.next} className="block text-xs text-slate-300 mb-1">
          Nueva Contraseña
        </label>
        <input
          id={ids.next}
          name="newPassword"
          type={type}
          {...newPasswordInputProps}
          required
          aria-describedby={ids.hint}
          className={inputClass}
        />
        <p id={ids.hint} className="mt-1 text-[11px] text-slate-400">
          {PASSWORD_HINT}
        </p>
      </div>
      <div>
        <label htmlFor={ids.confirm} className="block text-xs text-slate-300 mb-1">
          Confirmar Nueva Contraseña
        </label>
        <input
          ref={confirmRef}
          id={ids.confirm}
          name="confirmPassword"
          type={type}
          {...newPasswordInputProps}
          required
          className={inputClass}
        />
      </div>

      <button
        type="button"
        aria-pressed={visible}
        onClick={() => setVisible((v) => !v)}
        className="inline-flex items-center gap-1.5 text-xs font-semibold text-slate-300 hover:text-slate-100"
      >
        {visible ? <EyeOff size={14} aria-hidden="true" /> : <Eye size={14} aria-hidden="true" />}
        Mostrar contraseñas
      </button>

      {error && (
        <p
          role="alert"
          className="flex items-start gap-1.5 rounded-xl border border-rose-500/30 bg-rose-500/10 p-3 text-xs text-rose-300"
        >
          <AlertCircle size={14} className="mt-px shrink-0" aria-hidden="true" />
          <span>
            <span className="sr-only">Error:</span> {error}
          </span>
        </p>
      )}
      {/* Está desde el principio: una región que aparece ya con el texto puede no anunciarse */}
      <div role="status">
        {done && (
          <p className="flex items-start gap-1.5 rounded-xl border border-emerald-500/30 bg-emerald-500/15 p-3 text-xs font-semibold text-emerald-300">
            <CheckCircle2 size={14} className="mt-px shrink-0" aria-hidden="true" />
            Contraseña actualizada correctamente.
          </p>
        )}
      </div>

      <button
        type="submit"
        disabled={saving}
        className="bg-blue-600 hover:bg-blue-500 disabled:opacity-50 text-white px-4 py-2.5 rounded-xl font-semibold text-xs w-full transition-colors"
      >
        {saving ? 'Actualizando...' : 'Actualizar Contraseña'}
      </button>
    </form>
  );
}
