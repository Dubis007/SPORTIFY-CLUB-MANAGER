import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  clearSession,
  readSessionNotice,
  readStoredSession,
  replaceSession,
  saveSession,
  saveSessionNotice,
  saveSessionUser,
  subscribeToSession,
} from './sessionStore';
import { getStoredCsrfToken } from './csrfTokenManager';
import { testToken } from '../test/sessionTokens';
import { UserRole, type User } from '../models';

const user: User = {
  id: 4,
  nombre: 'Mario',
  apellido: 'Miembro',
  correo: 'miembro@sportify.com',
  activo: true,
  rol: UserRole.MIEMBRO,
  preferenciaTema: 'dark',
};

describe('sessionStore — sesión guardada en el navegador', () => {
  let unsubscribe: () => void;
  const listener = vi.fn();

  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    listener.mockReset();
    unsubscribe = subscribeToSession(listener);
  });

  afterEach(() => unsubscribe());

  it('guarda la sesión y avisa en esta pestaña', () => {
    const token = testToken();
    saveSession(token, user, 'csrf-1');

    expect(readStoredSession()).toEqual({ token, user });
    expect(getStoredCsrfToken()).toBe('csrf-1');
    expect(listener).toHaveBeenCalledExactlyOnceWith('this-tab');
  });

  it('escribe el token de último: la pestaña que lo vea cambiar ya encuentra el usuario y el token anti-CSRF', () => {
    const setItem = vi.spyOn(Storage.prototype, 'setItem');
    try {
      saveSession(testToken(), user, 'csrf-1');
      expect(setItem.mock.calls.map(([key]) => key)).toEqual(['user', 'csrf_token', 'token']);
    } finally {
      setItem.mockRestore();
    }
  });

  it('al renovar pone al día los datos del usuario, pero no el tema que está viendo', () => {
    saveSession(testToken(), { ...user, tieneFotoCarnet: true }, 'csrf-1');
    const token = testToken({ id: 'b' });

    replaceSession({
      token,
      csrfToken: 'csrf-2',
      tokenExpira: '2026-11-25T06:00:00Z',
      usuario: { ...user, nombre: 'Mario Andrés', rol: UserRole.ENTRENADOR, preferenciaTema: 'system' },
    });

    expect(readStoredSession()).toEqual({
      token,
      user: { ...user, nombre: 'Mario Andrés', rol: UserRole.ENTRENADOR, tieneFotoCarnet: true, preferenciaTema: 'dark' },
    });
    expect(getStoredCsrfToken()).toBe('csrf-2');
  });

  it('no entrega una sesión vencida ni un usuario ilegible', () => {
    saveSession(testToken({ minutes: -1 }), user);
    expect(readStoredSession()).toEqual({ token: null, user: null });

    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    localStorage.setItem('token', testToken());
    localStorage.setItem('user', '{roto');
    expect(readStoredSession()).toEqual({ token: null, user: null });
    expect(localStorage.getItem('token')).toBeNull();
    error.mockRestore();
  });

  it('cerrarla borra todo lo que identifica a la persona', () => {
    saveSession(testToken(), user, 'csrf-1');
    clearSession();

    expect(localStorage).toHaveLength(0);
    expect(listener).toHaveBeenLastCalledWith('this-tab');
  });

  it('avisa de lo que pasa en otra pestaña, y solo de la sesión', () => {
    window.dispatchEvent(new StorageEvent('storage', { key: 'sportify_theme', newValue: 'light' }));
    window.dispatchEvent(new StorageEvent('storage', { key: 'user', newValue: '{}' }));
    expect(listener).not.toHaveBeenCalled();

    window.dispatchEvent(new StorageEvent('storage', { key: 'token', newValue: null }));
    expect(listener).toHaveBeenLastCalledWith('other-tab');
    window.dispatchEvent(new StorageEvent('storage', { key: null }));
    expect(listener).toHaveBeenCalledTimes(2);
  });

  it('avisa al recuperar la página con «atrás», que no recibió los cambios', () => {
    window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: false }));
    expect(listener).not.toHaveBeenCalled();

    window.dispatchEvent(new PageTransitionEvent('pageshow', { persisted: true }));
    expect(listener).toHaveBeenCalledExactlyOnceWith('other-tab');
  });

  it('deja de avisar al soltarla', () => {
    unsubscribe();
    saveSessionUser({ ...user, nombre: 'Otro' });
    window.dispatchEvent(new StorageEvent('storage', { key: 'token' }));

    expect(listener).not.toHaveBeenCalled();
  });

  it('el motivo del cierre dura hasta volver a entrar', () => {
    saveSessionNotice('Tu sesión expiró.');
    clearSession();
    expect(readSessionNotice()).toBe('Tu sesión expiró.');

    saveSession(testToken(), user);
    expect(readSessionNotice()).toBeNull();
  });

  it('sin acceso al almacenamiento de la pestaña solo se pierde el motivo', () => {
    const blocked = () => {
      throw new DOMException('Datos del sitio bloqueados', 'SecurityError');
    };
    const spies = (['setItem', 'getItem', 'removeItem'] as const).map((method) =>
      vi.spyOn(Storage.prototype, method).mockImplementation(blocked)
    );
    try {
      expect(() => saveSessionNotice('x')).not.toThrow();
      expect(() => saveSessionNotice(null)).not.toThrow();
      expect(readSessionNotice()).toBeNull();
    } finally {
      spies.forEach((spy) => spy.mockRestore());
    }
  });
});
