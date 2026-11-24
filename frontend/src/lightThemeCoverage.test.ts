import { describe, it, expect } from 'vitest';
import css from './index.css?raw';

// El tema claro reasigna en index.css las clases de la paleta oscura que usan las pantallas. Tailwind genera una
// clase distinta por opacidad y por estado (bg-slate-800/60, hover:text-blue-300...), así que una clase nueva sin
// su regla en claro deja texto oscuro sobre fondo oscuro (o claro sobre claro) sin que nada lo avise.
const sources = import.meta.glob<string>(['./**/*.{ts,tsx}', '!./**/*.test.{ts,tsx}'], {
  query: '?raw',
  import: 'default',
  eager: true,
});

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
    for (const source of Object.values(sources)) {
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
