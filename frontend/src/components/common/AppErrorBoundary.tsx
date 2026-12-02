import React from 'react';

interface AppErrorBoundaryProps {
  children: React.ReactNode;
  /** Muestra el mensaje del error en pantalla. Por defecto solo en desarrollo. */
  showDetails?: boolean;
}

interface AppErrorBoundaryState {
  error: Error | null;
}

/**
 * Último recurso si una pantalla falla al dibujarse. Al usuario solo le dice qué pasó y cómo seguir;
 * la traza queda en la consola del navegador, y el mensaje del error solo se muestra en desarrollo.
 */
export default class AppErrorBoundary extends React.Component<AppErrorBoundaryProps, AppErrorBoundaryState> {
  state: AppErrorBoundaryState = { error: null };

  static getDerivedStateFromError(error: Error): AppErrorBoundaryState {
    return { error };
  }

  componentDidCatch(error: Error, info: React.ErrorInfo) {
    console.error('La aplicación falló al mostrar la pantalla.', error, info.componentStack);
  }

  render() {
    const { error } = this.state;
    if (!error) return this.props.children;

    const showDetails = this.props.showDetails ?? import.meta.env.DEV;

    return (
      <main className="min-h-screen flex items-center justify-center bg-slate-950 p-4 text-slate-100">
        <div role="alert" className="max-w-md w-full rounded-xl border border-slate-800 bg-slate-900 p-6 space-y-4">
          <h1 className="text-lg font-bold">Algo salió mal</h1>
          <p className="text-sm text-slate-300">
            La pantalla no se pudo mostrar. Recargue la página; si vuelve a pasar, avise al administrador del club.
          </p>
          {showDetails && (
            <p className="text-xs font-mono text-rose-300 break-words">{error.message}</p>
          )}
          <button
            type="button"
            onClick={() => window.location.reload()}
            className="px-4 py-2 rounded-xl bg-blue-700 hover:bg-blue-800 text-white text-sm font-semibold"
          >
            Recargar la página
          </button>
        </div>
      </main>
    );
  }
}
