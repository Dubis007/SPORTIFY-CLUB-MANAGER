import { AlertCircle } from 'lucide-react';

interface FormErrorProps {
  message: string | null;
}

/** Motivo por el que no se guardó un formulario, junto a sus botones: al inicio de la página quedaría detrás del diálogo. */
export default function FormError({ message }: FormErrorProps) {
  if (!message) return null;

  return (
    <p
      role="alert"
      className="flex items-start gap-1.5 rounded-xl border border-rose-500/30 bg-rose-500/10 p-3 text-xs text-rose-300"
    >
      <AlertCircle size={14} className="mt-px shrink-0" aria-hidden="true" />
      <span>
        <span className="sr-only">Error:</span> {message}
      </span>
    </p>
  );
}
