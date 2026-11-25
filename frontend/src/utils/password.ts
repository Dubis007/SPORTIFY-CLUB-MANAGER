/** Largo de una contraseña nueva (`PasswordLimits` en el backend): el navegador avisa antes de enviarla. */
export const PASSWORD_HINT = 'Entre 8 y 72 caracteres.';

export const newPasswordInputProps = { minLength: 8, maxLength: 72, autoComplete: 'new-password' } as const;

export interface PasswordChange {
  currentPassword: string;
  newPassword: string;
}

export const CHANGE_PASSWORD_FAILED = 'No se pudo cambiar la contraseña. Revisa tu conexión e intenta de nuevo.';
