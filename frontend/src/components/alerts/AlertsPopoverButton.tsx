import React, { useEffect, useRef, useState } from 'react';
import toast from 'react-hot-toast';
import {
  Bell,
  Cake,
  CalendarClock,
  ShieldAlert,
  FileWarning,
  X,
  Clock,
} from 'lucide-react';
import { AlertsPanelResponse } from '../../models';
import { alertsService } from '../../services/api/alertsService';
import { formatColombiaDateTime } from '../../utils/colombiaTime';
import { readStoredSession } from '../../utils/sessionStore';
import { readSupportClub } from '../../utils/supportClubStore';

const ALERTS_PANEL_ID = 'inapp-alerts-panel';
const ALERTS_TITLE_ID = 'inapp-alerts-title';
const PROVISIONAL_DOCUMENT_ROLES = new Set(['MIEMBRO', 'ENTRENADOR']);

const isProvisionalDocumentRole = (role?: string | null): boolean =>
  typeof role === 'string' && PROVISIONAL_DOCUMENT_ROLES.has(role.trim().toUpperCase());

// Los avisos inmediatos (cumpleaños de hoy, documento provisional) salen una vez por sesión del navegador: lo ya
// mostrado se guarda en sessionStorage para que recargar o abrir otra pestaña de la misma sesión no lo repita
const SHOWN_TOASTS_KEY = 'sportify_avisos_mostrados';

const readShownToasts = (): Set<string> => {
  try {
    const stored: unknown = JSON.parse(sessionStorage.getItem(SHOWN_TOASTS_KEY) ?? '[]');
    return new Set(Array.isArray(stored) ? stored.filter((key): key is string => typeof key === 'string') : []);
  } catch {
    return new Set();
  }
};

const rememberShownToasts = (keys: Set<string>) => {
  try {
    sessionStorage.setItem(SHOWN_TOASTS_KEY, JSON.stringify([...keys]));
  } catch {
    // Sin almacenamiento de sesión el aviso puede volver a salir en la próxima carga completa
  }
};

/**
 * Campana con el panel de alertas como popover nativo (Modern Web Guidance: dialog regla 2 y
 * viewport-aware-dropdowns). El navegador lo pone en la capa superior, lo cierra con Esc o al hacer clic
 * fuera, y expone en la campana si está abierto (aria-expanded) sin estado ni manejadores propios. La
 * posición junto a la campana la da el anclaje CSS de `.alerts-popover` en index.css.
 */
export default function AlertsPopoverButton() {
  const [panel, setPanel] = useState<AlertsPanelResponse | null>(null);
  const triggerRef = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    let active = true;
    if (typeof alertsService.getMyAlertsPanel !== 'function') return;
    try {
      const currentUser = readStoredSession().user;
      if (currentUser && String(currentUser.rol).toUpperCase() === 'SUPERADMIN' && !readSupportClub()) {
        return;
      }
    } catch {
      // Si el navegador bloquea el acceso a Web Storage, se continúa con la consulta normal
    }

    alertsService
      .getMyAlertsPanel()
      .then((data) => {
        if (!active || !data) return;
        setPanel(data);

        // Disparar toasts inmediatos una sola vez por sesión (Cumpleaños de hoy / Documento provisional)
        // El aviso de documento provisional solo aplica a MIEMBRO y ENTRENADOR (nunca ADMIN ni CONTADOR).
        const allowProvisionalToast = isProvisionalDocumentRole(data.rolSolicitante);
        const shown = readShownToasts();
        for (const item of data.toastsInmediatos ?? []) {
          if (item.tipo === 'ACTUALIZAR_DOCUMENTO_PROVISIONAL' && !allowProvisionalToast) {
            continue;
          }
          const key = `${item.tipo}-${item.usuarioId ?? 0}-${item.titulo}`;
          if (!shown.has(key)) {
            shown.add(key);
            toast(item.mensaje, {
              id: key,
              icon: item.severidad === 'CELEBRATION' ? '🎂' : '⚠️',
            });
          }
        }
        rememberShownToasts(shown);
      })
      .catch(() => {
        // Silencioso si el endpoint no está mockeado en tests unitarios de layout
      });

    return () => {
      active = false;
    };
  }, []);

  // Al cerrarse con la X de dentro, el foco quedaría en un botón ya oculto: se devuelve a la campana
  const handleToggle = (e: React.ToggleEvent<HTMLDialogElement>) => {
    if (e.newState !== 'closed') return;
    const focused = document.activeElement;
    if (!focused || focused === document.body || e.currentTarget.contains(focused)) {
      triggerRef.current?.focus();
    }
  };

  const showProvisionalDocumentAlert =
    Boolean(panel?.requiereActualizarDocumentoPropio) &&
    isProvisionalDocumentRole(panel?.rolSolicitante);

  const totalAlerts =
    (panel?.alertasVencimiento1Semana?.length ?? 0) +
    (panel?.alertasCarteraEnMora?.length ?? 0) +
    (panel?.alertasCumpleanosCalendario7Dias?.length ?? 0) +
    (showProvisionalDocumentAlert ? 1 : 0);

  return (
    <div>
      <button
        ref={triggerRef}
        type="button"
        popoverTarget={ALERTS_PANEL_ID}
        aria-label={totalAlerts > 0 ? `Alertas in-app: ${totalAlerts} pendientes` : 'Alertas in-app'}
        title="Alertas In-App (Cuotas por pagar, Mora, Cumpleaños y Documento)"
        className="relative p-2 rounded-lg bg-slate-800/90 hover:bg-slate-700 text-slate-200 border border-slate-700/80 transition-colors"
      >
        <Bell size={15} aria-hidden="true" />
        {totalAlerts > 0 && (
          <span
            data-testid="inapp-alerts-badge"
            aria-hidden="true"
            className="absolute -top-1.5 -right-1.5 min-w-[18px] h-[18px] px-1 rounded-full bg-amber-500 text-slate-950 text-[10px] font-extrabold flex items-center justify-center"
          >
            {totalAlerts}
          </span>
        )}
      </button>

      <dialog
        id={ALERTS_PANEL_ID}
        popover="auto"
        aria-labelledby={ALERTS_TITLE_ID}
        onToggle={handleToggle}
        className="alerts-popover w-80 sm:w-96 bg-slate-900 border border-slate-800 rounded-2xl shadow-2xl p-4 text-slate-100 space-y-3"
      >
        <div className="flex items-center justify-between border-b border-slate-800 pb-2.5">
          <div>
            <h2 id={ALERTS_TITLE_ID} className="text-xs font-bold uppercase tracking-wider text-blue-400">
              Alertas In-App · Colombia UTC-5
            </h2>
            {panel?.fechaHoraColombia && (
              <p className="text-[11px] text-slate-400 flex items-center gap-1 mt-0.5">
                <Clock size={11} aria-hidden="true" /> {formatColombiaDateTime(panel.fechaHoraColombia)}
              </p>
            )}
          </div>
          <button
            type="button"
            popoverTarget={ALERTS_PANEL_ID}
            popoverTargetAction="hide"
            aria-label="Cerrar panel de alertas"
            className="text-slate-400 hover:text-slate-200 p-1"
          >
            <X size={15} aria-hidden="true" />
          </button>
        </div>

        {/* Estado de ventana mensual de pago (Días 1-15 / Alerta temprana 8-15) */}
        {panel && (
          <div className="p-2.5 rounded-xl bg-slate-950 border border-slate-800 text-[11px] text-slate-300 flex items-center justify-between">
            <span>Calendario de pago mensual:</span>
            <span
              className={`px-2 py-0.5 rounded font-bold ${
                panel.enVentanaAlertaTemprana8Al15
                  ? 'bg-amber-500/15 text-amber-300 border border-amber-500/30'
                  : panel.enVentanaPagoPrimeros15Dias
                    ? 'bg-emerald-500/15 text-emerald-300 border border-emerald-500/30'
                    : 'bg-rose-500/15 text-rose-300 border border-rose-500/30'
              }`}
            >
              {panel.enVentanaAlertaTemprana8Al15
                ? 'Alerta Temprana (Días 8-15)'
                : panel.enVentanaPagoPrimeros15Dias
                  ? 'Ventana Oportuna (Días 1-15)'
                  : 'Corte de Mora (Día 16+)'}
            </span>
          </div>
        )}

        <div className="max-h-72 overflow-y-auto space-y-2 pr-1">
          {showProvisionalDocumentAlert && (
            <div className="p-2.5 rounded-xl bg-amber-500/10 border border-amber-500/30 text-xs text-amber-200 flex items-start gap-2">
              <FileWarning size={15} className="shrink-0 mt-0.5 text-amber-400" aria-hidden="true" />
              <div>
                <p className="font-bold">Documento Provisional Detectado</p>
                <p className="text-[11px] text-slate-300">
                  Actualiza tu tipo (CC o TI) y número de documento definitivo en Mi Perfil o en tu Ficha Médica.
                </p>
              </div>
            </div>
          )}

          {(panel?.alertasVencimiento1Semana ?? []).map((al, i) => (
            <div
              key={`venc-${i}`}
              className="p-2.5 rounded-xl bg-amber-500/10 border border-amber-500/25 text-xs space-y-0.5"
            >
              <p className="font-bold text-amber-300 flex items-center gap-1.5">
                <CalendarClock size={13} aria-hidden="true" /> {al.titulo}
              </p>
              <p className="text-[11px] text-slate-300">{al.mensaje}</p>
            </div>
          ))}

          {(panel?.alertasCarteraEnMora ?? []).map((al, i) => (
            <div
              key={`mora-${i}`}
              className="p-2.5 rounded-xl bg-rose-500/10 border border-rose-500/25 text-xs space-y-0.5"
            >
              <p className="font-bold text-rose-300 flex items-center gap-1.5">
                <ShieldAlert size={13} aria-hidden="true" /> {al.titulo}
              </p>
              <p className="text-[11px] text-slate-300">{al.mensaje}</p>
            </div>
          ))}

          {(panel?.alertasCumpleanosCalendario7Dias ?? []).map((b) => (
            <div
              key={`bday-${b.usuarioId}`}
              className="p-2.5 rounded-xl bg-emerald-500/10 border border-emerald-500/25 text-xs flex items-center justify-between"
            >
              <div className="flex items-center gap-2">
                <Cake size={14} className="text-amber-300" aria-hidden="true" />
                <div>
                  <p className="font-bold text-slate-100">{b.nombreCompleto}</p>
                  <p className="text-[10px] text-slate-400">{b.rol}</p>
                </div>
              </div>
              <span className="px-2 py-0.5 rounded-full bg-amber-500/20 text-amber-300 text-[10px] font-bold">
                {b.diasFaltantes === 0 ? '¡HOY!' : `En ${b.diasFaltantes}d`}
              </span>
            </div>
          ))}

          {totalAlerts === 0 && (
            <p className="text-xs text-slate-400 text-center py-6">
              No tienes alertas pendientes de cuotas por pagar, mora ni cumpleaños en los próximos 7 días.
            </p>
          )}
        </div>
      </dialog>
    </div>
  );
}
