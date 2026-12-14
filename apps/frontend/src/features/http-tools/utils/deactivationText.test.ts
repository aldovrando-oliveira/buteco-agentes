import { describe, expect, it } from 'vitest';
import { deactivationText } from './deactivationText';

describe('deactivationText', () => {
  it('o texto do dono, com N funções', () => {
    expect(deactivationText(4)).toBe(
      'As 4 funções desta ferramenta saem de todos os agentes na próxima execução. O cadastro e os vínculos continuam, e dá para ativar de novo.',
    );
  });

  it('uma e nenhuma', () => {
    expect(deactivationText(1)).toBe(
      'A função desta ferramenta sai de todos os agentes na próxima execução. O cadastro e os vínculos continuam, e dá para ativar de novo.',
    );
    expect(deactivationText(0)).toBe(
      'Esta ferramenta não tem funções. O cadastro e os vínculos continuam, e dá para ativar de novo.',
    );
  });

  // Convenção 13 (D4 da #340): nada relaciona a falta de exclusão a segurança.
  it('não fala de exclusão', () => {
    for (const n of [0, 1, 4]) expect(deactivationText(n).toLowerCase()).not.toContain('exclu');
  });
});
