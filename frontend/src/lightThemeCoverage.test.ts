import { describe, it, expect } from 'vitest';

// El tema claro reasigna en index.css las clases de la paleta oscura que usan las pantallas. Tailwind genera una
// clase distinta por opacidad y por estado (bg-slate-800/60, hover:text-blue-300...), así que una clase nueva sin
// su regla en claro deja texto oscuro sobre fondo oscuro (o claro sobre claro) sin que nada lo avise.
//
// Los archivos se leen con node:fs y no con import.meta.glob('?raw'): cargar el código como módulos ?raw hacía que
// el informe de cobertura dejara fuera los archivos sin pruebas (65 % en lugar de 45 %). El frontend no instala
// @types/node, así que se declara solo lo que esta prueba usa de Node.
interface NodeFs {
  readFileSync(path: URL, encoding: 'utf8'): string;
  readdirSync(path: URL, options: { encoding: 'utf8'; recursive: true }): string[];
}
declare const process: { getBuiltinModule(id: 'node:fs'): NodeFs };
const { readFileSync, readdirSync } = process.getBuiltinModule('node:fs');

// Vite reescribe el patrón literal new URL('./', import.meta.url) como dirección del servidor de desarrollo
// (http://localhost:3000/src); pasando la URL del archivo por una variable queda la ruta file: real.
const testFileUrl = import.meta.url;
const srcDir = new URL('./', testFileUrl);
const css = readFileSync(new URL('index.css', srcDir), 'utf8');
const sources = readdirSync(srcDir, { encoding: 'utf8', recursive: true })
  .map((file) => file.replace(/\\/g, '/'))
  .filter((file) => /\.tsx?$/.test(file) && !/\.test\.tsx?$/.test(file))
  .map((file) => readFileSync(new URL(file, srcDir), 'utf8'));

// Fondos slate oscuros, textos slate claros, acentos 200-400, bordes y divisores; con opacidad y :hover opcionales
const DARK_PALETTE_CLASS =
  /(?<![\w:/-])((?:hover:)?(?:bg-slate-(?:950|900|800|700)|text-slate-(?:100|200|300|400|500)|text-(?:red|orange|amber|yellow|lime|green|emerald|teal|cyan|sky|blue|indigo|violet|purple|fuchsia|pink|rose)-(?:200|300|400)|border-slate-(?:800|700)|divide-slate-(?:800|700))(?:\/\d+)?)(?![\w/-])/g;

const escapeRegExp = (text: string) => text.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');

const hasLightRule = (cls: string) => {
  const selector = `html[data-theme="light"] .${cls.replace(/[:/]/g, (c) => `\\${c}`)}${cls.startsWith('hover:') ? ':hover' : ''}`;
  return new RegExp(`${escapeRegExp(selector)}(?=\\s*[,{>])`).test(css);
};

describe('Tema claro (index.css)', () => {
  it('cada clase de la paleta oscura usada en las pantallas tiene su equivalente en claro', () => {
    const used = new Set<string>();
    for (const source of sources) {
      for (const match of source.matchAll(DARK_PALETTE_CLASS)) used.add(match[1]);
    }

    expect(used.size).toBeGreaterThan(40);
    expect([...used].filter((cls) => !hasLightRule(cls)).sort()).toEqual([]);
  });

  it('las normalizaciones oscuras del lienzo ERP solo se aplican fuera del tema claro', () => {
    const canvasSelectors = css.split(/\r?\n/).filter((line) => /^\S.*\.erp-main-canvas /.test(line));
    const unscoped = canvasSelectors.filter(
      (line) => !line.startsWith('html:not([data-theme="light"]) ') && !line.includes('hover\\:bg-red-700')
    );

    expect(canvasSelectors.length).toBeGreaterThan(50);
    expect(unscoped).toEqual([]);
  });
});
