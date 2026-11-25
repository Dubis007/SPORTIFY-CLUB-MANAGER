import { getColombiaTodayIsoDate } from './colombiaTime';

/** Límites de las fechas de sesiones, competencias y membresías (`ClubDateRules`): fuera de ellos es un año mal escrito. */
export function clubDateLimits() {
  const today = getColombiaTodayIsoDate();
  return { min: '2020-01-01', max: `${Number(today.slice(0, 4)) + 2}${today.slice(4)}` };
}

export function isInClubDateLimits(isoDate: string) {
  const { min, max } = clubDateLimits();
  const day = isoDate.slice(0, 10);
  return day >= min && day <= max;
}
