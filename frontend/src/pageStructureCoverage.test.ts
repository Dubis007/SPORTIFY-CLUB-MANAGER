import { describe, expect, it } from 'vitest';

// Con un lector de pantalla los títulos son el índice de la página: se baja de nivel de a uno (h1, h2, h3) y una cifra
// no es un título. Un componente sin h1 cuelga del título de la página, así que empieza en h2. Y el motivo por el que
// una pantalla no cargó se anuncia con role="alert": sin él solo se entera quien lo ve.
//
// Como en lightThemeCoverage.test.ts, el código se lee con node:fs para no alterar el informe de cobertura.
interface NodeFs {
  readFileSync(path: URL, encoding: 'utf8'): string;
  readdirSync(path: URL, options: { encoding: 'utf8'; recursive: true }): string[];
}
declare const process: { getBuiltinModule(id: 'node:fs'): NodeFs };
const { readFileSync, readdirSync } = process.getBuiltinModule('node:fs');

const testFileUrl = import.meta.url;
const srcDir = new URL('./', testFileUrl);
const sources = readdirSync(srcDir, { encoding: 'utf8', recursive: true })
  .map((file) => file.replace(/\\/g, '/'))
  .filter((file) => file.endsWith('.tsx') && !file.endsWith('.test.tsx'))
  .map((file) => ({ file, code: readFileSync(new URL(file, srcDir), 'utf8') }));

describe('Estructura de las pantallas', () => {
  it('los títulos bajan de nivel de a uno', () => {
    const headings = sources
      .map(({ file, code }) => ({ file, levels: [...code.matchAll(/<h([1-6])\b/g)].map((match) => Number(match[1])) }))
      .filter(({ levels }) => levels.length > 0);
    expect(headings.length).toBeGreaterThan(25);

    const jumps = headings.flatMap(({ file, levels }) =>
      levels.flatMap((level, i) => {
        const previous = levels[i - 1] ?? 1;
        return level > previous + 1 ? [`${file}: h${level} después de h${previous}`] : [];
      })
    );
    expect(jumps).toEqual([]);
  });

  it('el error de una pantalla se anuncia', () => {
    const errors = sources.flatMap(({ file, code }) =>
      [...code.matchAll(/\{error(?: && \w+)? && \(\s*<\w+([^>]*)>/g)].map((match) => ({ file, attributes: match[1] }))
    );
    expect(errors.length).toBeGreaterThan(18);
    expect(errors.filter(({ attributes }) => !attributes.includes('role="alert"')).map(({ file }) => file)).toEqual([]);
  });

  it('las listas sin viñetas conservan role="list" para Safari y VoiceOver', () => {
    const lists = sources.flatMap(({ file, code }) =>
      [...code.matchAll(/<([uo]l)\b([^>]*)>/g)].map((match) => ({ file, attrs: match[2] }))
    );
    expect(lists.length).toBeGreaterThanOrEqual(11);
    expect(lists.filter(({ attrs }) => !attrs.includes('role="list"')).map(({ file }) => file)).toEqual([]);
  });
});
