import { useRef, useState } from 'react';

/** Un doble clic envía dos veces antes de que el botón se desactive: mientras una acción está en camino, la otra no sale. */
export const useRunOnce = () => {
  const [saving, setSaving] = useState<boolean>(false);
  const busy = useRef(false);

  const runOnce = async <T,>(action: () => Promise<T>): Promise<T | null> => {
    if (busy.current) return null;
    busy.current = true;
    setSaving(true);
    try {
      return await action();
    } finally {
      busy.current = false;
      setSaving(false);
    }
  };

  return { saving, runOnce };
};
