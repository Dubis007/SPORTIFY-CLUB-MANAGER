import { getColombiaTodayIsoDate } from './colombiaTime';

/** Límites de una fecha de nacimiento (`SportifyCategoryRules.ValidateBirthDate`): el navegador avisa antes de enviarla. */
export function birthDateInputProps() {
  return { min: '1900-01-01', max: getColombiaTodayIsoDate(), autoComplete: 'bday' };
}
