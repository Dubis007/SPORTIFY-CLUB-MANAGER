import { describe, expect, it } from 'vitest';

// Cada tabla va dentro de <TableRegion>: un contenedor con desplazamiento al que se llega con Tab y que se llama como
// el caption de su tabla. Una tabla nueva puesta directamente en un div con overflow-x-auto no se podría desplazar
// con el teclado (axe: scrollable-region-focusable), y esta prueba lo avisa.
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
  .map((file) => ({ file, code: readFileSync(new URL(file, srcDir), 'utf8') }))
  .filter(({ code }) => code.includes('<table'));

const count = (code: string, pattern: RegExp) => (code.match(pattern) ?? []).length;

describe('Tablas con desplazamiento (TableRegion)', () => {
  it('cada tabla está en una región enfocable nombrada por su caption', () => {
    expect(sources.length).toBeGreaterThanOrEqual(11);

    const problems = sources.flatMap(({ file, code }) => {
      const tables = count(code, /<table\b/g);
      const found: string[] = [];
      if (count(code, /<TableRegion captionId=\{/g) !== tables) found.push(`${file}: tabla fuera de <TableRegion>`);
      if (count(code, /<caption id=\{/g) < tables) found.push(`${file}: <caption> sin id para nombrar la región`);
      return found;
    });

    expect(problems).toEqual([]);
  });
});
