import { describe, it, expect, vi, afterEach } from 'vitest';
import { render, screen } from '@testing-library/react';
import AppErrorBoundary from './AppErrorBoundary';

const Falla = (): never => {
  const error = new Error('No se pudo leer la propiedad nombre');
  error.stack = 'Error: No se pudo leer la propiedad nombre\n    at Falla (src/pages/Pantalla.tsx:12:3)';
  throw error;
};

describe('AppErrorBoundary', () => {
  afterEach(() => vi.restoreAllMocks());

  it('sin fallo muestra la pantalla normal', () => {
    render(<AppErrorBoundary><p>Panel</p></AppErrorBoundary>);
    expect(screen.getByText('Panel')).toBeInTheDocument();
  });

  it('al usuario le explica qué hacer y no le muestra la traza ni el mensaje técnico', () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    render(<AppErrorBoundary showDetails={false}><Falla /></AppErrorBoundary>);

    expect(screen.getByRole('alert')).toHaveTextContent('La pantalla no se pudo mostrar');
    expect(screen.getByRole('button', { name: 'Recargar la página' })).toBeInTheDocument();
    expect(document.body).not.toHaveTextContent('Pantalla.tsx');
    expect(document.body).not.toHaveTextContent('No se pudo leer la propiedad');
  });

  it('en desarrollo muestra el mensaje del error, pero nunca la traza', () => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    render(<AppErrorBoundary showDetails><Falla /></AppErrorBoundary>);

    expect(screen.getByRole('alert')).toHaveTextContent('No se pudo leer la propiedad nombre');
    expect(document.body).not.toHaveTextContent('Pantalla.tsx');
  });

  it('deja el error en la consola para quien lo revise', () => {
    const consola = vi.spyOn(console, 'error').mockImplementation(() => {});
    render(<AppErrorBoundary showDetails={false}><Falla /></AppErrorBoundary>);

    expect(consola).toHaveBeenCalledWith(
      'La aplicación falló al mostrar la pantalla.',
      expect.objectContaining({ message: 'No se pudo leer la propiedad nombre' }),
      expect.anything(),
    );
  });
});
