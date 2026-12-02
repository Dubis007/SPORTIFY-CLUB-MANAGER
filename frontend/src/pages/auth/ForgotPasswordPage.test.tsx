import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import ForgotPasswordPage from './ForgotPasswordPage';
import { authService } from '../../services/auth/authService';

vi.mock('../../services/auth/authService', () => ({ authService: { forgotPassword: vi.fn() } }));

const correo = () => screen.getByLabelText('Correo electrónico registrado');
const escribir = (value: string) => fireEvent.change(correo(), { target: { value } });
const enviar = () => fireEvent.click(screen.getByRole('button', { name: 'Solicitar restablecimiento' }));

describe('ForgotPasswordPage', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    render(<ForgotPasswordPage />, { wrapper: MemoryRouter });
  });

  it('el contenido está en la región principal de la página', () => {
    const principal = screen.getByRole('main');
    expect(principal).toContainElement(screen.getByRole('heading', { level: 1, name: 'Recuperación de Credenciales' }));
    expect(principal).toContainElement(correo());
  });

  it('el motivo queda enlazado al correo solo mientras es inválido', async () => {
    expect(correo()).not.toHaveAttribute('aria-describedby');

    escribir('correo-sin-arroba');
    enviar();
    expect(await screen.findByText('Ingresa un correo electrónico institucional válido')).toBeInTheDocument();
    expect(correo()).toHaveAttribute('aria-invalid', 'true');
    expect(correo()).toHaveAccessibleDescription('Ingresa un correo electrónico institucional válido');
    expect(authService.forgotPassword).not.toHaveBeenCalled();

    escribir('miembro@sportify.com');
    await waitFor(() => expect(correo()).not.toHaveAttribute('aria-describedby'));
    expect(correo()).toHaveAttribute('aria-invalid', 'false');
  });

  it('el resultado es un título que sigue al de la página', async () => {
    vi.mocked(authService.forgotPassword).mockResolvedValue(undefined);
    escribir('miembro@sportify.com');
    enviar();

    expect(
      await screen.findByRole('heading', { level: 2, name: 'Solicitud registrada en auditoría' })
    ).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Recuperación de Credenciales');
    expect(authService.forgotPassword).toHaveBeenCalledWith('miembro@sportify.com');
  });
});
