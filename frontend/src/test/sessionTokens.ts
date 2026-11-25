interface TestTokenOptions {
  /** Minutos que le quedan. */
  minutes?: number;
  /** Minutos que faltan para el tiempo máximo de la sesión, o null para un token que no lo trae. */
  limitMinutes?: number | null;
  /** Minutos que dura desde que se emitió. */
  lifetimeMinutes?: number;
  /** Para que dos tokens con los mismos tiempos sean distintos. */
  id?: string;
}

const base64Url = (value: object) =>
  btoa(JSON.stringify(value)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_');

/** Token con la forma de un JWT de la API. La firma no se comprueba en el navegador. */
export const testToken = ({
  minutes = 60,
  limitMinutes = 12 * 60,
  lifetimeMinutes = 60,
  id = 'a',
}: TestTokenOptions = {}) => {
  const now = Math.floor(Date.now() / 1000);
  const exp = now + minutes * 60;
  return [
    base64Url({ alg: 'HS256', typ: 'JWT' }),
    base64Url({
      jti: id,
      exp,
      iat: exp - lifetimeMinutes * 60,
      ...(limitMinutes === null ? {} : { session_limit: now + limitMinutes * 60 }),
    }),
    'firma',
  ].join('.');
};
