import { describe, it, expect, vi } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import ConfirmDialogModal from './ConfirmDialogModal';

describe('ConfirmDialogModal', () => {
  it('renderiza diálogo accesible, ejecuta confirmación y soporta cierre con Escape', async () => {
    const onConfirm = vi.fn();
    const onClose = vi.fn();

    render(
      <ConfirmDialogModal
        isOpen={true}
        title="Eliminar registro"
        description="Esta operación no se puede revertir."
        confirmLabel="Sí, eliminar"
        variant="danger"
        onConfirm={onConfirm}
        onClose={onClose}
      />
    );

    const dialog = screen.getByRole('alertdialog');
    expect(dialog.tagName).toBe('DIALOG');
    expect(dialog).toHaveAttribute('open');
    expect(dialog).not.toHaveAttribute('aria-modal');
    expect(screen.getByText('Eliminar registro')).toBeInTheDocument();

    // Verifica que el foco inicial recae en el botón seguro ("Cancelar") con autofocus para evitar patrones oscuros
    const cancelBtn = screen.getByRole('button', { name: 'Cancelar' });
    expect(cancelBtn).toHaveAttribute('autofocus');
    expect(cancelBtn).toHaveFocus();

    fireEvent.click(screen.getByRole('button', { name: 'Sí, eliminar' }));
    expect(onConfirm).toHaveBeenCalledTimes(1);

    // En <dialog> nativo Esc dispara `cancel` y, si no se previene, cierra el diálogo y dispara `close`
    const cancelEvent = new Event('cancel', { cancelable: true });
    fireEvent(dialog, cancelEvent);
    expect(cancelEvent.defaultPrevented).toBe(false);
    (dialog as HTMLDialogElement).close();
    await vi.waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
  });

  it('muestra estado de espera cómodo (Procesando...) y bloquea cierre accidental mientras procesa', () => {
    const onClose = vi.fn();

    render(
      <ConfirmDialogModal
        isOpen={true}
        title="Cerrar sesión deportiva"
        description="Guardando cambios en servidor..."
        loading={true}
        onConfirm={vi.fn()}
        onClose={onClose}
      />
    );

    const dialog = screen.getByRole('alertdialog');
    expect(screen.getByRole('button', { name: 'Procesando...' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Cancelar' })).toBeDisabled();

    const cancelEvent = new Event('cancel', { cancelable: true });
    fireEvent(dialog, cancelEvent);
    expect(cancelEvent.defaultPrevented).toBe(true);
    expect(onClose).not.toHaveBeenCalled();
  });
});
