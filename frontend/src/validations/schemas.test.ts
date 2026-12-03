import { describe, expect, it } from 'vitest';
import { competitionSchema, loginSchema, trainingSchema, userSchema } from './schemas';
import { containsXssPayload, escapeSafeText, sanitizeInputText } from '../utils/xssSanitizer';

describe('loginSchema', () => {
  it('acepta un correo válido y una contraseña de 6 o más caracteres', () => {
    const result = loginSchema.safeParse({ correo: 'admin@sportify.com', contrasena: 'Admin123!' });
    expect(result.success).toBe(true);
  });

  it('rechaza un correo con formato inválido', () => {
    const result = loginSchema.safeParse({ correo: 'admin', contrasena: 'Admin123!' });
    expect(result.success).toBe(false);
  });

  it('rechaza una contraseña de menos de 6 caracteres', () => {
    const result = loginSchema.safeParse({ correo: 'admin@sportify.com', contrasena: '123' });
    expect(result.success).toBe(false);
  });
});

describe('userSchema', () => {
  it('rechaza nombre y apellido de un solo carácter', () => {
    const result = userSchema.safeParse({ nombre: 'A', apellido: 'B', correo: 'a@b.com' });
    expect(result.success).toBe(false);
    if (!result.success) {
      expect(result.error.issues.map((i) => i.path[0])).toEqual(['nombre', 'apellido']);
    }
  });

  it('rechaza vectores XSS en nombre o apellido y sanitiza etiquetas residuales', () => {
    const xssAttempt = userSchema.safeParse({
      nombre: '<script>alert(1)</script>',
      apellido: 'Pérez',
      correo: 'perez@sportify.com',
    });
    expect(xssAttempt.success).toBe(false);

    const htmlCleaned = userSchema.safeParse({
      nombre: '  <b>Carlos</b>  ',
      apellido: 'Gómez',
      correo: 'carlos@sportify.com',
    });
    expect(htmlCleaned.success).toBe(true);
    if (htmlCleaned.success) {
      expect(htmlCleaned.data.nombre).toBe('Carlos');
    }
  });
});

describe('Validación de entradas y prevención XSS (competitionSchema, trainingSchema y utilidades)', () => {
  it('bloquea payloads maliciosos <script>, onerror= y javascript: en competencias y entrenamientos', () => {
    expect(containsXssPayload('<img src=x onerror=alert(1)>')).toBe(true);
    expect(containsXssPayload('javascript:evil()')).toBe(true);

    const compResult = competitionSchema.safeParse({
      nombre: 'Copa <script>steal()</script>',
      fechaInicio: '2026-11-15',
      fechaFin: '2026-11-16',
      ubicacion: 'Sede Norte',
    });
    expect(compResult.success).toBe(false);

    const trainResult = trainingSchema.safeParse({
      titulo: 'Funcional',
      descripcion: '<svg onload=alert(1)>',
      sedeId: '1',
      entrenadorId: '3',
      fechaHora: '2026-11-15T10:00:00Z',
      fechaFin: '2026-11-15T12:00:00Z',
      capacidadMaxima: 20,
    });
    expect(trainResult.success).toBe(false);
    expect(trainResult.error?.issues.map((i) => i.path[0])).toEqual(['descripcion']);
  });

  it('exige elegir sede y entrenador en un entrenamiento y entrega sus identificadores como números', () => {
    const base = {
      titulo: 'Funcional',
      fechaHora: '2026-11-15T10:00:00Z',
      fechaFin: '2026-11-15T12:00:00Z',
    };

    // Un selector sin elegir envía texto vacío
    const sinElegir = trainingSchema.safeParse({ ...base, sedeId: '', entrenadorId: '' });
    expect(sinElegir.success).toBe(false);
    const mensajes = Object.fromEntries(
      (sinElegir.error?.issues ?? []).map((i) => [String(i.path[0]), i.message])
    );
    expect(mensajes).toEqual({
      sedeId: 'Selecciona una sede',
      entrenadorId: 'Selecciona un entrenador',
    });

    const elegido = trainingSchema.safeParse({ ...base, sedeId: '2', entrenadorId: '7' });
    expect(elegido.success).toBe(true);
    expect(elegido.data).toMatchObject({ sedeId: 2, entrenadorId: 7, capacidadMaxima: 20 });
  });

  it('el fin de una sesión va después del inicio, y el aviso sale junto a los de los demás campos', () => {
    const base = { titulo: 'Funcional', sedeId: '1', entrenadorId: '3', fechaHora: '2026-11-15T10:00' };
    const avisos = (datos: object) =>
      (trainingSchema.safeParse({ ...base, ...datos }).error?.issues ?? []).map((i) => [i.path[0], i.message]);

    expect(avisos({ fechaFin: '2026-11-15T12:00' })).toEqual([]);
    expect(avisos({ fechaFin: '2026-11-15T10:00' })).toEqual([['fechaFin', 'Debe ser posterior al inicio']]);
    expect(avisos({ fechaFin: '2026-11-15T09:00', sedeId: '' })).toEqual([
      ['sedeId', 'Selecciona una sede'],
      ['fechaFin', 'Debe ser posterior al inicio'],
    ]);
    // Con una fecha vacía solo se pide esa fecha
    expect(avisos({ fechaFin: '' })).toEqual([['fechaFin', 'Fecha inválida']]);
    // «26» en la casilla del año queda como el año 26
    expect(avisos({ fechaHora: '0026-11-15T10:00', fechaFin: '2026-11-15T12:00' })).toEqual([
      ['fechaHora', 'Revisa el año de la fecha'],
    ]);
    expect(avisos({ fechaFin: '2926-11-15T12:00' })).toEqual([['fechaFin', 'Revisa el año de la fecha']]);
  });

  it('el cierre de una competencia va después del inicio', () => {
    const avisos = (fechaInicio: string, fechaFin: string) =>
      (
        competitionSchema.safeParse({ nombre: 'Copa Norte', ubicacion: 'Pista', fechaInicio, fechaFin }).error
          ?.issues ?? []
      ).map((i) => [i.path[0], i.message]);

    expect(avisos('2026-11-15T08:00', '2026-11-16T17:00')).toEqual([]);
    expect(avisos('2026-11-16T08:00', '2026-11-15T17:00')).toEqual([
      ['fechaFin', 'Debe ser posterior al inicio'],
    ]);
  });

  it('limita el título y el cupo igual que el servidor', () => {
    const base = {
      sedeId: '1',
      entrenadorId: '3',
      fechaHora: '2026-11-15T10:00',
      fechaFin: '2026-11-15T12:00',
    };
    const valida = (datos: object) => trainingSchema.safeParse({ ...base, titulo: 'Funcional', ...datos }).success;

    expect(valida({ titulo: 't'.repeat(150), capacidadMaxima: 500 })).toBe(true);
    expect(valida({ titulo: 't'.repeat(151) })).toBe(false);
    expect(valida({ capacidadMaxima: 501 })).toBe(false);
    expect(valida({ capacidadMaxima: 10.5 })).toBe(false);
  });

  it('exige un costo de inscripción mínimo de $1.000 COP en competencias', () => {
    const base = {
      nombre: 'Copa Norte',
      ubicacion: 'Patinódromo',
      fechaInicio: '2026-11-15T08:00',
      fechaFin: '2026-11-16T17:00',
    };
    const bajo = competitionSchema.safeParse({ ...base, costoInscripcionCOP: 999 });
    expect(bajo.success).toBe(false);
    expect(bajo.error?.issues[0]?.message).toContain('$1.000 COP');

    const minimo = competitionSchema.safeParse({ ...base, costoInscripcionCOP: 1000 });
    expect(minimo.success).toBe(true);
  });

  it('escapa y limpia texto dinámico para renderizado seguro en React', () => {
    expect(sanitizeInputText('Torneo <b>Sub-17</b> <script>alert(1)</script>')).toBe(
      'Torneo Sub-17'
    );
    expect(escapeSafeText('Excelente técnica <iframe src="evil"></iframe>')).toBe(
      'Excelente técnica'
    );
  });
});
