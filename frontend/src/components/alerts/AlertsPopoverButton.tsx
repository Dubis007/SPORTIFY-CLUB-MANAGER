import { useEffect, useRef, useState } from 'react';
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

export default function AlertsPopoverButton() {
  const [panel, setPanel] = useState<AlertsPanelResponse | null>(null);
  const [open, setOpen] = useState(false);
  const toastedKeysRef = useRef<Set<string>>(new Set());

  useEffect(() => {
    let active = true;
    if (typeof alertsService.getMyAlertsPanel !== 'function') return;

    alertsService
      .getMyAlertsPanel()
      .then((data) => {
        if (!active || !data) return;
        setPanel(data);

        // Disparar toasts inmediatos una sola vez por sesión (Cumpleaños de hoy / Documento provisional)
        for (const item of data.toastsInmediatos ?? []) {
          const key = `${item.tipo}-${item.usuarioId ?? 0}-${item.titulo}`;
          if (!toastedKeysRef.current.has(key)) {
            toastedKeysRef.current.add(key);
            toast(item.mensaje, {
              id: key,
              icon: item.severidad === 'CELEBRATION' ? '🎂' : '⚠️',
            });
          }
        }
      })
      .catch(() => {
        // Silencioso si el endpoint no está mockeado en tests unitarios de layout
      });

    return () => {
      active = false;
    };
  }, []);

  const totalAlerts =
    (panel?.alertasVencimiento1Semana?.length ?? 0) +
    (panel?.alertasCarteraEnMora?.length ?? 0) +
    (panel?.alertasCumpleanosCalendario7Dias?.length ?? 0) +
    (panel?.requiereActualizarDocumentoPropio ? 1 : 0);

  return (
    <div className="relative">
      <button
        type="button"
        onClick={() => setOpen((prev) => !prev)}
        aria-label="Abrir panel de alertas in-app"
        title="Alertas In-App (Vencimientos 7 días, Mora, Cumpleaños y Documento)"
        className="relative p-2 rounded-lg bg-slate-800/90 hover:bg-slate-700 text-slate-200 border border-slate-700/80 transition-colors"
      >
        <Bell size={15} aria-hidden="true" />
        {totalAlerts > 0 && (
          <span
            data-testid="inapp-alerts-badge"
            className="absolute -top-1.5 -right-1.5 min-w-[18px] h-[18px] px-1 rounded-full bg-amber-500 text-slate-950 text-[10px] font-extrabold flex items-center justify-center"
          >
            {totalAlerts}
          </span>
        )}
      </button>

      {open && (
        <div
          role="dialog"
          aria-label="Panel Unificado de Alertas In-App"
          className="absolute right-0 mt-2 w-80 sm:w-96 bg-slate-900 border border-slate-800 rounded-2xl shadow-2xl p-4 z-50 space-y-3"
        >
          <div className="flex items-center justify-between border-b border-slate-800 pb-2.5">
            <div>
              <h3 className="text-xs font-bold uppercase tracking-wider text-blue-400">
                Alertas In-App · Colombia UTC-5
              </h3>
              {panel?.fechaHoraColombia && (
                <p className="text-[11px] text-slate-400 flex items-center gap-1 mt-0.5">
                  <Clock size={11} /> {formatColombiaDateTime(panel.fechaHoraColombia)}
                </p>
              )}
            </div>
            <button
              type="button"
              onClick={() => setOpen(false)}
              aria-label="Cerrar panel de alertas"
              className="text-slate-400 hover:text-slate-200 p-1"
            >
              <X size={15} />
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
            {panel?.requiereActualizarDocumentoPropio && (
              <div className="p-2.5 rounded-xl bg-amber-500/10 border border-amber-500/30 text-xs text-amber-200 flex items-start gap-2">
                <FileWarning size={15} className="shrink-0 mt-0.5 text-amber-400" />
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
                  <CalendarClock size={13} /> {al.titulo}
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
                  <ShieldAlert size={13} /> {al.titulo}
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
                  <Cake size={14} className="text-amber-300" />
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
                No tienes alertas pendientes de vencimiento, mora ni cumpleaños en los próximos 7 días.
              </p>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
