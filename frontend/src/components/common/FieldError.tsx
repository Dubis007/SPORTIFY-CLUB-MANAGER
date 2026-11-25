import { AlertTriangle } from 'lucide-react';

/** El mensaje lleva icono además de color y solo existe mientras el campo es inválido. */
export default function FieldError({ id, message }: { id: string; message?: string }) {
  if (!message) return null;
  return (
    <p id={id} className="text-rose-400 text-xs mt-1 flex items-center gap-1">
      <AlertTriangle size={12} aria-hidden="true" className="shrink-0" />
      {message}
    </p>
  );
}
