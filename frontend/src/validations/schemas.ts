import { z } from 'zod';
import { isInClubDateLimits } from '../utils/clubDates';
import { containsXssPayload, sanitizeInputText } from '../utils/xssSanitizer';

const XSS_MESSAGE = 'No se permiten etiquetas HTML ni vectores de script (XSS)';
const isValidDate = (val: string) => !isNaN(Date.parse(val));

const clubDate = () =>
  z
    .string()
    .refine(isValidDate, 'Fecha inválida')
    .refine((val) => !isValidDate(val) || isInClubDateLimits(val), 'Revisa el año de la fecha');

/** El fin va después del inicio: el aviso se muestra en el campo del fin. */
const END_AFTER_START = {
  message: 'Debe ser posterior al inicio',
  path: ['fechaFin'],
  // Se comprueba aunque falte otro campo: si no, el aviso aparecería después de corregir los demás
  when: () => true,
};
const endsAfterStart = (inicio?: string, fin?: string) =>
  !inicio || !fin || !isValidDate(inicio) || !isValidDate(fin) || Date.parse(fin) > Date.parse(inicio);

const safeString = (minLen: number, minMessage: string, maxLen = 200) =>
  z
    .string()
    .min(minLen, minMessage)
    .max(maxLen, `No puede superar los ${maxLen} caracteres`)
    .refine((val) => !containsXssPayload(val), XSS_MESSAGE)
    .transform((val) => sanitizeInputText(val));

const optionalSafeString = (maxLen = 1000) =>
  z
    .string()
    .max(maxLen, `No puede superar los ${maxLen} caracteres`)
    .refine((val) => !containsXssPayload(val), XSS_MESSAGE)
    .transform((val) => sanitizeInputText(val))
    .optional();

export const loginSchema = z.object({
  correo: z
    .email('Debe ser un correo electrónico válido')
    .refine((val) => !containsXssPayload(val), 'Correo contiene caracteres no permitidos'),
  contrasena: z.string().min(6, 'La contraseña debe tener al menos 6 caracteres'),
});

export const userSchema = z.object({
  nombre: safeString(2, 'El nombre debe tener al menos 2 caracteres'),
  apellido: safeString(2, 'El apellido debe tener al menos 2 caracteres'),
  correo: z
    .email('Debe ser un correo válido')
    .refine((val) => !containsXssPayload(val), 'Correo contiene caracteres no permitidos'),
});

export const competitionSchema = z
  .object({
    nombre: safeString(3, 'El nombre es obligatorio'),
    fechaInicio: clubDate(),
    fechaFin: clubDate(),
    ubicacion: safeString(3, 'El lugar es obligatorio'),
    costoInscripcionCOP: z.coerce
      .number({ error: 'Ingresa un valor válido para la inscripción' })
      .min(1000, 'El costo mínimo de inscripción es $1.000 COP')
      .max(999_999_999, 'El costo máximo de inscripción es $999.999.999 COP')
      .default(50000),
    descripcion: optionalSafeString(),
  })
  .refine((c) => endsAfterStart(c?.fechaInicio, c?.fechaFin), END_AFTER_START);

export const trainingSchema = z
  .object({
    titulo: safeString(3, 'El título es obligatorio', 150),
    descripcion: optionalSafeString(),
    categoria: optionalSafeString(),
    // Los selectores entregan el identificador como texto; vacío significa que no se eligió nada
    sedeId: z.coerce
      .number({ error: 'Selecciona una sede' })
      .int('Selecciona una sede')
      .positive('Selecciona una sede'),
    entrenadorId: z.coerce
      .number({ error: 'Selecciona un entrenador' })
      .int('Selecciona un entrenador')
      .positive('Selecciona un entrenador'),
    fechaHora: clubDate(),
    fechaFin: clubDate(),
    capacidadMaxima: z
      .number({ error: 'Indica el cupo con un número' })
      .int('Indica el cupo con un número entero')
      .min(1, 'La capacidad mínima es 1')
      .max(500, 'La capacidad máxima es 500')
      .default(20),
  })
  .refine((t) => endsAfterStart(t?.fechaHora, t?.fechaFin), END_AFTER_START);
