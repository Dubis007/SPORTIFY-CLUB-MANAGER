import { describe, expect, it } from 'vitest';
import { formatRemaining } from './duration';

describe('formatRemaining', () => {
  it.each([
    [272_000, /^4 min.*32 s/],
    [300_000, /^5 min/],
    [45_000, /^45 s/],
    [59_001, /^1 min/],
    [1, /^1 s/],
    [0, /^0 segundos$/],
    [-5_000, /^0 segundos$/],
  ])('%i ms', (milliseconds, expected) => {
    expect(formatRemaining(milliseconds)).toMatch(expected);
  });

  it('en español y sin las unidades en cero', () => {
    expect(formatRemaining(300_000)).not.toMatch(/0 s/);
    expect(formatRemaining(45_000)).not.toMatch(/0 min/);
  });
});
