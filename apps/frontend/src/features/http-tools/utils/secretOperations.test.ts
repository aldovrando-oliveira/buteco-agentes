import { describe, expect, it } from 'vitest';
import { SECRETS_UNKNOWN_WARNING, operationsWithSecrets, secretsWarningText } from './secretOperations';

const op = (id: string, secrets: boolean[]) => ({
  id,
  parameters: secrets.map((secret, index) => ({ name: `p${index}`, secret })),
});

describe('operationsWithSecrets', () => {
  // GUARDA G100: reprova contando parâmetros em vez de operações.
  it('conta operações com pelo menos um segredo, não parâmetros', () => {
    expect(operationsWithSecrets([op('a', [true, true]), op('b', [false]), op('c', [true])])).toBe(2);
  });

  it('sem segredo, zero', () => {
    expect(operationsWithSecrets([op('a', [false]), op('b', [])])).toBe(0);
  });
});

describe('secretsWarningText', () => {
  it('plural, singular e nenhum, pelo texto do dono', () => {
    expect(secretsWarningText(2)).toBe(
      '2 operações têm valor fixo secreto e continuarão enviando o segredo ao novo destino, junto com a credencial. Se o novo destino é outro serviço, edite essas operações antes de salvar.',
    );
    expect(secretsWarningText(1)).toBe(
      '1 operação tem valor fixo secreto e continuará enviando o segredo ao novo destino, junto com a credencial. Se o novo destino é outro serviço, edite essa operação antes de salvar.',
    );
    expect(secretsWarningText(0)).toBeNull();
  });

  it('o aviso neutro não afirma zero', () => {
    expect(SECRETS_UNKNOWN_WARNING).toContain('Não foi possível conferir');
  });
});
