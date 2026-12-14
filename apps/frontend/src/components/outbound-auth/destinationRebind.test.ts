import { describe, expect, it } from 'vitest';
import { destinationRebind, type DestinationRebindInput } from './destinationRebind';

// Os rótulos vêm de quem chama (change telas-catalogo-de-ferramentas, D1): o MCP passa os dele pelo
// oauthRebind, cujo teste continua o de antes; aqui, os da Ferramenta.
const LABELS = { url: 'a URL base', tokenUrl: 'a URL de token', clientId: 'o client id' };

const SAVED: DestinationRebindInput = {
  savedUrl: 'https://api.exemplo.test/v1',
  url: 'https://api.exemplo.test/v1',
  savedTokenUrl: 'https://auth.exemplo.test/token',
  tokenUrl: 'https://auth.exemplo.test/token',
  savedClientId: 'cliente-1',
  clientId: 'cliente-1',
};

describe('destinationRebind', () => {
  it('sem mudança, nenhum item', () => {
    expect(destinationRebind(SAVED, LABELS)).toEqual({ items: [], text: null });
  });

  it('usa os rótulos de quem chama', () => {
    expect(destinationRebind({ ...SAVED, clientId: 'cliente-2' }, LABELS).text).toBe(
      'Mudou o client id.',
    );
    expect(
      destinationRebind({ ...SAVED, url: 'https://outra.exemplo.test/v1', clientId: 'x' }, LABELS)
        .text,
    ).toBe('Mudou a URL base e o client id.');
  });

  it('três itens com vírgula e "e"', () => {
    expect(
      destinationRebind(
        { ...SAVED, url: 'https://b.test', tokenUrl: 'https://c.test/t', clientId: 'x' },
        LABELS,
      ).text,
    ).toBe('Mudou a URL base, a URL de token e o client id.');
  });

  it('espaço nas pontas não conta, pela regra da API', () => {
    expect(destinationRebind({ ...SAVED, url: ` ${SAVED.url} ` }, LABELS).items).toEqual([]);
  });
});
