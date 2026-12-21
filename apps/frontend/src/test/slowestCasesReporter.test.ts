import { describe, expect, it } from 'vitest';
import { formatSlowest, selectSlowest, type CaseDuration } from './slowestCasesReporter';

const caso = (
  name: string,
  durationMs: number,
  file = 'src/a.test.tsx',
  failed = false,
): CaseDuration => ({
  file,
  name,
  durationMs,
  failed,
});

describe('slowestCasesReporter', () => {
  it('lista os mais lentos do maior para o menor, cortados no topo', () => {
    const cases = Array.from({ length: 12 }, (_, i) => caso(`c${i}`, i * 100));

    const { top } = selectSlowest(cases, 60_000);

    expect(top.map((c) => c.name)).toEqual([
      'c11',
      'c10',
      'c9',
      'c8',
      'c7',
      'c6',
      'c5',
      'c4',
      'c3',
      'c2',
    ]);
  });

  it('o empate sai na ordem do arquivo e do nome, igual entre rodadas', () => {
    const cases = [caso('b', 500, 'src/z.test.tsx'), caso('b', 500), caso('a', 500)];

    const { top } = selectSlowest(cases, 60_000);

    expect(top.map((c) => `${c.file} ${c.name}`)).toEqual([
      'src/a.test.tsx a',
      'src/a.test.tsx b',
      'src/z.test.tsx b',
    ]);
  });

  it('o limite do aviso é 1/5 do testTimeout, e só o que passa dele entra no aviso', () => {
    const cases = [caso('no limite', 2000), caso('acima', 2001), caso('abaixo', 100)];

    const result = selectSlowest(cases, 10_000);

    expect(result.limitMs).toBe(2000);
    expect(result.aboveLimit.map((c) => c.name)).toEqual(['acima']);
    expect(formatSlowest(result, 3)).toContain(
      '[lentos] AVISO: 1 caso(s) acima de 1/5 do testTimeout (2,00 s): a folga de 5× do prazo acabou para eles',
    );
  });

  it('sem caso acima do limite, não há linha de AVISO, e o resumo diz zero', () => {
    const result = selectSlowest([caso('rápido', 300)], 10_000);
    const lines = formatSlowest(result, 1);

    expect(lines.some((l) => l.includes('AVISO'))).toBe(false);
    expect(lines.at(-1)).toBe(
      '[lentos] resumo: maior 0,30 s (src/a.test.tsx › rápido); 0 acima de 1/5 do testTimeout (2,00 s)',
    );
  });

  it('o caso reprovado entra na lista, marcado', () => {
    const result = selectSlowest([caso('estourou', 15_000, 'src/a.test.tsx', true)], 15_000);

    expect(formatSlowest(result, 1)).toContain(
      '[lentos]    15,00 s  src/a.test.tsx › estourou  (reprovado)',
    );
  });

  it('toda linha leva o prefixo que o suite.sh recorta', () => {
    const result = selectSlowest([caso('a', 9000), caso('b', 10)], 10_000);

    expect(formatSlowest(result, 2).every((l) => l.startsWith('[lentos] '))).toBe(true);
  });
});
