import { useCallback, useEffect, useRef, useState } from 'react';
import { readSessionTimes } from '../utils/sessionToken';

/**
 * Por qué se avisa: no hay actividad, la sesión llegó a su tiempo máximo (ya no se puede alargar) o no se pudo renovar.
 */
export type SessionWarningReason = 'idle' | 'limit' | 'error';

export interface SessionWarning {
  /** Momento en que se cierra la sesión (ms). */
  expiresAt: number;
  reason: SessionWarningReason;
}

interface SessionKeeperOptions {
  token: string | null;
  /** Pide y guarda el token nuevo. */
  renew: () => Promise<void>;
  onExpired: () => void;
}

const SECOND = 1_000;
const MINUTE = 60 * SECOND;
const CHECK_EVERY = 10 * SECOND;
const RETRY_AFTER = 30 * SECOND;
// Con lector de pantalla se recorre la página moviendo el foco, sin teclas que lleguen al navegador
const ACTIVITY_EVENTS = ['pointerdown', 'pointermove', 'keydown', 'scroll', 'focusin'] as const;

/**
 * Mantiene abierta la sesión de quien está usando el sistema: la renueva en silencio cuando le quedan 10 minutos. A quien
 * no lo usa le avisa 5 minutos antes de cerrarla, y otra vez en el último si cerró el aviso.
 */
export function useSessionKeeper({ token, renew, onExpired }: SessionKeeperOptions) {
  const [warning, setWarning] = useState<SessionWarning | null>(null);
  const warningRef = useRef<SessionWarning | null>(null);
  const renewing = useRef(false);
  const dismissedStage = useRef(0);
  const lastCallRef = useRef(MINUTE);

  const show = useCallback((next: SessionWarning | null) => {
    warningRef.current = next;
    setWarning(next);
  }, []);

  useEffect(() => {
    show(null);
    dismissedStage.current = 0;

    const times = readSessionTimes(token);
    if (!times) return;

    const { expiresAt, limitAt, lifetime } = times;
    const renewable = limitAt !== null && limitAt - expiresAt >= MINUTE;
    // En proporción, por si la API se configura con tokens más cortos. El último de la sesión también puede ser corto,
    // pero avisa con el mismo tiempo: ya no se puede alargar
    const scale = renewable ? Math.min(1, lifetime / (40 * MINUTE)) : 1;
    const renewWindow = 10 * MINUTE * scale;
    const warningWindow = 5 * MINUTE * scale;
    lastCallRef.current = MINUTE * scale;

    let lastActivity = Date.now(); // Abrir la página es usarla
    let retryAt = 0;
    let stopped = false;

    const evaluate = () => {
      const now = Date.now();
      const left = expiresAt - now;
      if (stopped || renewing.current || left > renewWindow) return;

      if (left <= 0) {
        stopped = true;
        show(null);
        onExpired();
        return;
      }

      const active = now - lastActivity < warningWindow;
      if (renewable && active && warningRef.current === null && now >= retryAt) {
        renewing.current = true;
        renew()
          .catch(() => undefined) // Se reintenta, y si no alcanza se avisa
          .finally(() => {
            renewing.current = false;
            retryAt = Date.now() + RETRY_AFTER;
            evaluate();
          });
        return;
      }

      const stage = left <= lastCallRef.current ? 2 : 1;
      if (left <= warningWindow && stage > dismissedStage.current && warningRef.current === null) {
        show({ expiresAt, reason: !renewable ? 'limit' : active ? 'error' : 'idle' });
      }
    };

    const onActivity = () => {
      const now = Date.now();
      if (now - lastActivity < SECOND) return;
      lastActivity = now;
      evaluate();
    };
    // Los temporizadores se detienen mientras el equipo duerme
    const onVisibilityChange = () => {
      if (document.visibilityState === 'visible') evaluate();
    };

    const interval = window.setInterval(evaluate, CHECK_EVERY);
    const options = { passive: true, capture: true };
    ACTIVITY_EVENTS.forEach((name) => window.addEventListener(name, onActivity, options));
    document.addEventListener('visibilitychange', onVisibilityChange);
    evaluate();

    return () => {
      stopped = true;
      window.clearInterval(interval);
      ACTIVITY_EVENTS.forEach((name) => window.removeEventListener(name, onActivity, options));
      document.removeEventListener('visibilitychange', onVisibilityChange);
    };
  }, [token, renew, onExpired, show]);

  /** Alargar la sesión desde el aviso. Si falla, quien llama lo informa. */
  const extend = useCallback(async () => {
    renewing.current = true;
    try {
      await renew();
      show(null);
    } finally {
      renewing.current = false;
    }
  }, [renew, show]);

  /** Cerrar el aviso sin alargar la sesión. */
  const dismiss = useCallback(() => {
    if (warningRef.current === null) return;
    dismissedStage.current = warningRef.current.expiresAt - Date.now() <= lastCallRef.current ? 2 : 1;
    show(null);
  }, [show]);

  return { warning, extend, dismiss };
}
