import React, { useRef } from 'react';
import { Monitor, Moon, Sun, X, type LucideIcon } from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import type { ColorScheme, ThemePreference } from '../../models';

export const THEME_PANEL_ID = 'theme-panel';
const THEME_TITLE_ID = 'theme-panel-title';

const SCHEME_NAME: Record<ColorScheme, string> = { light: 'claro', dark: 'oscuro' };

interface ThemeOption {
  value: ThemePreference;
  label: string;
  Icon: LucideIcon;
}

/**
 * Tema de la pantalla: botón de la barra superior que abre un panel con tres opciones, claro, oscuro o según el
 * sistema. "Según el sistema" siempre está disponible y dice qué usa el dispositivo en este momento.
 *
 * Es un popover nativo, como la campana de alertas. El navegador lo pone en la capa superior, lo cierra con Esc o
 * al hacer clic fuera, y al abrirlo enfoca la opción elegida (atributo autofocus). La elección se aplica en el
 * momento y se guarda en la cuenta.
 */
export default function ThemePopoverButton() {
  const { themePreference, systemTheme, setThemePreference } = useAuth();
  const triggerRef = useRef<HTMLButtonElement>(null);

  const sistemaAhora = `según el sistema (ahora ${SCHEME_NAME[systemTheme]})`;
  const options: ThemeOption[] = [
    { value: 'light', label: 'Claro', Icon: Sun },
    { value: 'dark', label: 'Oscuro', Icon: Moon },
    { value: 'system', label: `Según el sistema (ahora ${SCHEME_NAME[systemTheme]})`, Icon: Monitor },
  ];
  const CurrentIcon = options.find((o) => o.value === themePreference)?.Icon ?? Monitor;
  const temaActual = themePreference === 'system' ? sistemaAhora : SCHEME_NAME[themePreference];

  // Al cerrarse con la X de dentro, el foco quedaría en un botón ya oculto: se devuelve al botón del tema
  const handleToggle = (e: React.ToggleEvent<HTMLDialogElement>) => {
    if (e.newState !== 'closed') return;
    const focused = document.activeElement;
    if (!focused || focused === document.body || e.currentTarget.contains(focused)) {
      triggerRef.current?.focus();
    }
  };

  return (
    <div>
      <button
        ref={triggerRef}
        type="button"
        popoverTarget={THEME_PANEL_ID}
        aria-label={`Tema de la pantalla: ${temaActual}`}
        title={`Tema de la pantalla: ${temaActual}`}
        className="p-2 rounded-lg bg-slate-800/90 hover:bg-slate-700 text-slate-200 border border-slate-700/80 transition-colors"
      >
        <CurrentIcon size={15} aria-hidden="true" />
      </button>

      <dialog
        id={THEME_PANEL_ID}
        popover="auto"
        aria-labelledby={THEME_TITLE_ID}
        onToggle={handleToggle}
        className="theme-popover w-72 bg-slate-900 border border-slate-800 rounded-2xl shadow-2xl p-4 text-slate-100 space-y-3"
      >
        <div className="flex items-center justify-between border-b border-slate-800 pb-2.5">
          <h2 id={THEME_TITLE_ID} className="text-xs font-bold uppercase tracking-wider text-blue-400">
            Tema de la pantalla
          </h2>
          <button
            type="button"
            popoverTarget={THEME_PANEL_ID}
            popoverTargetAction="hide"
            aria-label="Cerrar el panel de tema"
            className="text-slate-400 hover:text-slate-200 p-1"
          >
            <X size={15} aria-hidden="true" />
          </button>
        </div>

        <fieldset className="space-y-2">
          <legend className="mb-2 text-xs text-slate-300">¿Cómo quieres ver Sportify?</legend>
          {options.map(({ value, label, Icon }) => {
            const checked = themePreference === value;
            return (
              <label
                key={value}
                className="flex cursor-pointer items-center gap-2.5 rounded-xl border border-slate-800 px-3 py-2.5 text-sm text-slate-200 has-[:checked]:border-blue-500"
              >
                <input
                  // Al abrir el panel el navegador enfoca la opción elegida
                  ref={(el) => {
                    el?.toggleAttribute('autofocus', checked);
                  }}
                  type="radio"
                  name="theme-preference"
                  value={value}
                  checked={checked}
                  onChange={() => void setThemePreference(value)}
                  className="h-4 w-4 shrink-0 accent-blue-600"
                />
                <Icon size={15} aria-hidden="true" className="shrink-0 text-slate-400" />
                {label}
              </label>
            );
          })}
        </fieldset>

        <p className="text-[11px] text-slate-400">
          Se guarda en tu cuenta. Con «Según el sistema» la pantalla cambia sola cuando tu dispositivo pasa de claro a
          oscuro.
        </p>
      </dialog>
    </div>
  );
}
