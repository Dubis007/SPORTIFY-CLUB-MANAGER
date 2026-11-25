import { describe, expect, it } from 'vitest';
import { decodeJwtPayload, readSessionTimes } from './sessionToken';
import { testToken } from '../test/sessionTokens';

const token = (payload: string) => `x.${btoa(payload).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_')}.x`;

describe('sessionToken — tiempos de la sesión', () => {
  it('lee el vencimiento, el tiempo máximo y la duración', () => {
    const times = readSessionTimes(token('{"exp":1000000,"iat":996400,"session_limit":1039600}'));

    expect(times).toEqual({ expiresAt: 1_000_000_000, limitAt: 1_039_600_000, lifetime: 3_600_000 });
  });

  it('a un token anterior, sin esos datos, no le inventa un tiempo máximo', () => {
    expect(readSessionTimes(token('{"exp":1000000}'))).toEqual({
      expiresAt: 1_000_000_000,
      limitAt: null,
      lifetime: 3_600_000,
    });
  });

  it.each([[null], [''], ['token-de-prueba'], ['x.no-es-base64!.x'], [token('"texto"')], [token('null')], [token('{"exp":"mañana"}')]])(
    'sin un vencimiento legible no hay tiempos: %s',
    (value) => {
      expect(readSessionTimes(value)).toBeNull();
    }
  );

  it('decodifica base64url con los caracteres que cambian y sin relleno', () => {
    // El contenido de prueba produce «-» y «_» en lugar de «+» y «/»
    const value = token('{"a":"???>>>~~~"}');

    expect(value).toMatch(/[-_]/);
    expect(decodeJwtPayload(value)).toEqual({ a: '???>>>~~~' });
    expect(decodeJwtPayload(testToken())).toHaveProperty('session_limit');
  });
});
