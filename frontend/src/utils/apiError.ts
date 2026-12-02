/**
 * Normaliza el cuerpo de error de la API para que las pantallas siempre encuentren el texto en `message`.
 *
 * El backend responde los errores como ProblemDetails (RFC 9457): `{ title, status, detail, instance }`,
 * y los de validación de modelo como ValidationProblemDetails: `{ title, status, errors: { Campo: ['mensaje'] } }`.
 * Se acepta también `{ message }` por si algún servicio externo lo sigue enviando así.
 *
 * Los ViewModels leen `err.response.data.message`; sin esta normalización el motivo real
 * (cuenta bloqueada, regla de negocio incumplida, campo inválido) nunca llegaba al usuario.
 */
export function normalizeApiErrorData(data: unknown): unknown {
  if (!data || typeof data !== 'object' || Array.isArray(data)) return data;
  if (typeof Blob !== 'undefined' && data instanceof Blob) return data;

  const body = data as Record<string, unknown>;
  if (isNonEmptyText(body.message)) return data;

  const message = firstValidationError(body.errors) ?? pickText(body.detail) ?? pickText(body.title);
  return message ? { ...body, message } : data;
}

/** Motivo con que el servidor rechazó la petición, o null si no respondió o no dio ninguno. */
export function serverReason(err: unknown): string | null {
  const message = (err as { response?: { data?: { message?: unknown } } } | null | undefined)?.response?.data?.message;
  return isNonEmptyText(message) ? message : null;
}

function isNonEmptyText(value: unknown): value is string {
  return typeof value === 'string' && value.trim().length > 0;
}

function pickText(value: unknown): string | undefined {
  return isNonEmptyText(value) ? value.trim() : undefined;
}

function firstValidationError(errors: unknown): string | undefined {
  if (!errors || typeof errors !== 'object') return undefined;
  for (const messages of Object.values(errors as Record<string, unknown>)) {
    if (Array.isArray(messages)) {
      const first = messages.find(isNonEmptyText);
      if (first) return first.trim();
    } else if (isNonEmptyText(messages)) {
      return messages.trim();
    }
  }
  return undefined;
}
