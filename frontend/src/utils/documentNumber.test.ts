import { describe, expect, it } from 'vitest';
import {
  DOCUMENT_NUMBER_ERROR,
  documentNumberInputProps,
  isValidDocumentNumber,
} from './documentNumber';

const matchesPattern = (pattern: string | undefined, value: string) =>
  new RegExp(`^(?:${pattern})$`, 'v').test(value);

describe('documentNumber', () => {
  it('acepta CC y TI de 5 a 11 dígitos', () => {
    expect(isValidDocumentNumber('52000111')).toBe(true);
    expect(isValidDocumentNumber('1012345678')).toBe(true);
    expect(isValidDocumentNumber('97031512345')).toBe(true);
    expect(isValidDocumentNumber(' 12345 ')).toBe(true);
  });

  it('rechaza letras, puntos, números muy cortos o muy largos', () => {
    // Caso de la prueba: el API guardaba 80 caracteres con letras
    expect(isValidDocumentNumber('1234')).toBe(false);
    expect(isValidDocumentNumber('123456789012')).toBe(false);
    expect(isValidDocumentNumber('1.012.345.678')).toBe(false);
    expect(isValidDocumentNumber('ABC123456')).toBe(false);
    expect(isValidDocumentNumber(`${'9'.repeat(40)}${'A'.repeat(40)}`)).toBe(false);
  });

  it('el patrón del administrador admite además el documento provisional', () => {
    const member = documentNumberInputProps();
    const admin = documentNumberInputProps({ allowProvisional: true });

    expect(matchesPattern(member.pattern, 'PROV-000004')).toBe(false);
    expect(matchesPattern(admin.pattern, 'PROV-000004')).toBe(true);
    expect(matchesPattern(admin.pattern, '1012345678')).toBe(true);
    expect(matchesPattern(admin.pattern, 'PROV-<script>')).toBe(false);
    expect(member.inputMode).toBe('numeric');
  });

  it('pone el mensaje propio al fallar la validación y lo limpia al escribir', () => {
    const input = document.createElement('input');
    const props = documentNumberInputProps();

    props.onInvalid?.({ currentTarget: input } as never);
    expect(input.validationMessage).toBe(DOCUMENT_NUMBER_ERROR);

    props.onInput?.({ currentTarget: input } as never);
    expect(input.validationMessage).toBe('');
  });
});
