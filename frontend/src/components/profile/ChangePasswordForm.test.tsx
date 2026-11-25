import { describe, it, expect, vi } from 'vitest';
import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import ChangePasswordForm from './ChangePasswordForm';

const abrir = (onSubmit = vi.fn(async (): Promise<string | null> => null)) => {
  render(<ChangePasswordForm idPrefix="member" correo="miembro@sportify.com" onSubmit={onSubmit} />);
  return onSubmit;
};
const campo = (nombre: string) => screen.getByLabelText<HTMLInputElement>(nombre);
const escribir = (actual: string, nueva: string, confirmacion: string) => {
  fireEvent.input(campo('Contraseña Actual'), { target: { value: actual } });
  fireEvent.input(campo('Nueva Contraseña'), { target: { value: nueva } });
  fireEvent.input(campo('Confirmar Nueva Contraseña'), { target: { value: confirmacion } });
};
const enviar = () => fireEvent.click(screen.getByRole('button', { name: 'Actualizar Contraseña' }));

describe('ChangePasswordForm', () => {
  it('pide el mismo largo que el servidor y explica cuál es', () => {
    abrir();

    const nueva = campo('Nueva Contraseña');
    expect(nueva).toHaveAttribute('minlength', '8');
    expect(nueva).toHaveAttribute('maxlength', '72');
    expect(nueva).toHaveAttribute('autocomplete', 'new-password');
    expect(nueva).toHaveAccessibleDescription('Entre 8 y 72 caracteres.');
    expect(campo('Contraseña Actual')).toHaveAttribute('autocomplete', 'current-password');
    expect(document.querySelector('input[autocomplete="username"]')).toHaveValue('miembro@sportify.com');
  });

  it('no envía dos contraseñas distintas y deja enviar al corregirlas', async () => {
    const onSubmit = abrir();

    escribir('Actual2026!', 'Nueva2026!', 'Otra2026!');
    enviar();
    expect(onSubmit).not.toHaveBeenCalled();
    expect(campo('Confirmar Nueva Contraseña').validationMessage).toContain('no coinciden');

    // Se corrige la nueva, no la confirmación
    fireEvent.input(campo('Nueva Contraseña'), { target: { value: 'Otra2026!' } });
    enviar();
    await waitFor(() =>
      expect(onSubmit).toHaveBeenCalledWith({ currentPassword: 'Actual2026!', newPassword: 'Otra2026!' })
    );
  });

  it('muestra en el formulario por qué la rechazó el servidor y conserva lo escrito', async () => {
    abrir(vi.fn(async () => 'La contraseña actual es incorrecta.'));

    escribir('Mala2026!', 'Nueva2026!', 'Nueva2026!');
    enviar();

    expect(await screen.findByRole('alert')).toHaveTextContent('La contraseña actual es incorrecta.');
    expect(campo('Nueva Contraseña')).toHaveValue('Nueva2026!');
    expect(screen.getByRole('status')).toBeEmptyDOMElement();
  });

  it('confirma el cambio en el formulario, lo vacía y oculta las contraseñas', async () => {
    abrir();

    escribir('Actual2026!', 'Nueva2026!', 'Nueva2026!');
    const mostrar = screen.getByRole('button', { name: 'Mostrar contraseñas' });
    fireEvent.click(mostrar);
    expect(mostrar).toHaveAttribute('aria-pressed', 'true');
    expect(campo('Nueva Contraseña')).toHaveAttribute('type', 'text');
    enviar();

    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent('Contraseña actualizada correctamente.'));
    expect(campo('Contraseña Actual')).toHaveValue('');
    expect(campo('Nueva Contraseña')).toHaveAttribute('type', 'password');
    expect(mostrar).toHaveAttribute('aria-pressed', 'false');
  });
});
