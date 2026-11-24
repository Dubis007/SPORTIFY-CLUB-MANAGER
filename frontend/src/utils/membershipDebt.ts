/** "1 cuota vencida" o "3 cuotas vencidas": la mora se cuenta en periodos del plan, no en meses calendario. */
export const cuotasVencidasTexto = (cuotas: number): string =>
  cuotas === 1 ? '1 cuota vencida' : `${cuotas} cuotas vencidas`;
