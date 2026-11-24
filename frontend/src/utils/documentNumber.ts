import type { InputHTMLAttributes } from 'react';

/**
 * Misma regla que SportifyCategoryRules.ValidateDocumentNumber en el backend: un CC o TI real tiene solo
 * dígitos, entre 5 y 11. La validación del navegador es para orientar al usuario; la que protege es la del API.
 */
export const DOCUMENT_NUMBER_MIN_DIGITS = 5;
export const DOCUMENT_NUMBER_MAX_DIGITS = 11;

const DIGITS_PATTERN = `[0-9]{${DOCUMENT_NUMBER_MIN_DIGITS},${DOCUMENT_NUMBER_MAX_DIGITS}}`;
/** El administrador también puede dejar el documento provisional que asigna el sistema (PROV-000123). */
const DIGITS_OR_PROVISIONAL_PATTERN = `PROV-[A-Za-z0-9]{1,12}|${DIGITS_PATTERN}`;

export const DOCUMENT_NUMBER_HINT = `Solo dígitos, entre ${DOCUMENT_NUMBER_MIN_DIGITS} y ${DOCUMENT_NUMBER_MAX_DIGITS}, sin puntos ni espacios.`;
export const DOCUMENT_NUMBER_ERROR = `Error: escriba el número solo con dígitos (entre ${DOCUMENT_NUMBER_MIN_DIGITS} y ${DOCUMENT_NUMBER_MAX_DIGITS}), sin puntos ni espacios.`;

export const isValidDocumentNumber = (value: string): boolean =>
  new RegExp(`^(?:${DIGITS_PATTERN})$`).test(value.trim());

/**
 * Atributos del campo de número de documento: teclado numérico, sin autocorrección y validación nativa con un
 * mensaje que dice cómo corregirlo. El mensaje propio se limpia al escribir para no dejar el campo bloqueado.
 */
export const documentNumberInputProps = (
  options: { allowProvisional?: boolean } = {}
): InputHTMLAttributes<HTMLInputElement> => ({
  inputMode: options.allowProvisional ? 'text' : 'numeric',
  pattern: options.allowProvisional ? DIGITS_OR_PROVISIONAL_PATTERN : DIGITS_PATTERN,
  maxLength: options.allowProvisional ? 17 : DOCUMENT_NUMBER_MAX_DIGITS,
  autoComplete: 'off',
  autoCorrect: 'off',
  autoCapitalize: options.allowProvisional ? 'characters' : 'none',
  spellCheck: false,
  onInvalid: (e) => e.currentTarget.setCustomValidity(DOCUMENT_NUMBER_ERROR),
  onInput: (e) => e.currentTarget.setCustomValidity(''),
});
