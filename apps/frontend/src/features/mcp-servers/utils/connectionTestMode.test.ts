import { describe, expect, it } from 'vitest';
import { connectionTestMode, type ConnectionTestModeInput } from './connectionTestMode';

function editing(overrides: Partial<ConnectionTestModeInput>): ConnectionTestModeInput {
  return {
    isEditing: true,
    hasServerId: true,
    savedAuthType: 'BearerToken',
    authType: 'BearerToken',
    credential: '',
    savedUrl: 'https://mcp.exemplo.com/mcp',
    url: 'https://mcp.exemplo.com/mcp',
    ...overrides,
  };
}

// Uma linha por linha da tabela da D4 do design.md
// (frontend-mcp-autenticacao-header-customizado), mais as negativas.
describe('connectionTestMode', () => {
  it('edição com o tipo mantido e credencial em branco testa a configuração salva', () => {
    expect(connectionTestMode(editing({}))).toBe('saved');
    expect(
      connectionTestMode(editing({ savedAuthType: 'CustomHeader', authType: 'CustomHeader' })),
    ).toBe('saved');
  });

  // Guarda G2, metade determinística: a regra anterior devolvia `saved` aqui e
  // testava o servidor com o tipo antigo.
  it('edição com o tipo trocado para um tipo com credencial e credencial em branco fica bloqueada', () => {
    expect(connectionTestMode(editing({ authType: 'CustomHeader' }))).toBe('blocked');
    expect(
      connectionTestMode(editing({ savedAuthType: 'CustomHeader', authType: 'BearerToken' })),
    ).toBe('blocked');
    expect(connectionTestMode(editing({ savedAuthType: 'None', authType: 'CustomHeader' }))).toBe(
      'blocked',
    );
  });

  it('credencial digitada testa a configuração digitada, com o tipo mantido ou trocado', () => {
    expect(connectionTestMode(editing({ credential: 'segredo' }))).toBe('unsaved');
    expect(connectionTestMode(editing({ authType: 'CustomHeader', credential: 'segredo' }))).toBe(
      'unsaved',
    );
  });

  it('None mantido em edição não testa a configuração salva', () => {
    expect(connectionTestMode(editing({ savedAuthType: 'None', authType: 'None' }))).toBe(
      'unsaved',
    );
  });

  it('troca para None em edição testa a configuração digitada', () => {
    expect(connectionTestMode(editing({ authType: 'None' }))).toBe('unsaved');
  });

  it('no cadastro testa sempre a configuração digitada, mesmo com credencial em branco', () => {
    expect(connectionTestMode(editing({ isEditing: false, hasServerId: false }))).toBe('unsaved');
    expect(
      connectionTestMode(
        editing({
          isEditing: false,
          hasServerId: false,
          savedAuthType: 'None',
          authType: 'CustomHeader',
        }),
      ),
    ).toBe('unsaved');
  });

  it('edição sem id do servidor não testa a configuração salva', () => {
    expect(connectionTestMode(editing({ hasServerId: false }))).toBe('unsaved');
  });

  it('credencial só com espaços conta como em branco', () => {
    expect(connectionTestMode(editing({ credential: '   ' }))).toBe('saved');
    expect(connectionTestMode(editing({ authType: 'CustomHeader', credential: '   ' }))).toBe(
      'blocked',
    );
  });

  // Change mcp-edicao-servidor-url, D5: com o tipo mantido, a URL mudada e a
  // credencial em branco bloqueiam, porque a API recusa salvar sem a credencial e
  // o teste salvo usaria a URL antiga. Guarda 6.8: sem a URL, voltaria a `saved`.
  it('edição com o tipo mantido, a URL mudada e a credencial em branco fica bloqueada', () => {
    expect(connectionTestMode(editing({ url: 'https://mcp.exemplo.com/v2/mcp' }))).toBe('blocked');
    expect(
      connectionTestMode(
        editing({
          savedAuthType: 'CustomHeader',
          authType: 'CustomHeader',
          url: 'https://outro.exemplo.com/mcp',
        }),
      ),
    ).toBe('blocked');
  });

  it('a URL mudada com a credencial digitada testa a configuração digitada', () => {
    expect(
      connectionTestMode(editing({ url: 'https://outro.exemplo.com/mcp', credential: 'segredo' })),
    ).toBe('unsaved');
  });

  it('a URL igual depois do trim continua testando a configuração salva', () => {
    expect(connectionTestMode(editing({ url: ' https://mcp.exemplo.com/mcp ' }))).toBe('saved');
  });

  it('None com a URL mudada testa a configuração digitada', () => {
    expect(
      connectionTestMode(
        editing({ savedAuthType: 'None', authType: 'None', url: 'https://outro.exemplo.com/mcp' }),
      ),
    ).toBe('unsaved');
  });

  it('tipo e URL mudando juntos continuam bloqueados pela troca de tipo', () => {
    expect(
      connectionTestMode(
        editing({ authType: 'CustomHeader', url: 'https://outro.exemplo.com/mcp' }),
      ),
    ).toBe('blocked');
  });
});

// Tipo OAuthClientCredentials (change telas-mcp-oauth-client-credentials, D8 e G10).
describe('connectionTestMode com OAuth client credentials', () => {
  const oauth = (overrides: Partial<ConnectionTestModeInput>) =>
    editing({
      savedAuthType: 'OAuthClientCredentials',
      authType: 'OAuthClientCredentials',
      savedTokenUrl: 'https://auth.exemplo.com/oauth/token',
      tokenUrl: 'https://auth.exemplo.com/oauth/token',
      savedClientId: 'buteco-agentes',
      clientId: 'buteco-agentes',
      ...overrides,
    });

  it('sem mudança e com o secret em branco, testa a configuração salva', () => {
    expect(connectionTestMode(oauth({}))).toBe('saved');
  });

  it('só a URL de token mudou e o secret em branco: bloqueado', () => {
    expect(connectionTestMode(oauth({ tokenUrl: 'https://auth2.exemplo.com/oauth/token' }))).toBe(
      'blocked',
    );
  });

  it('só o client id mudou e o secret em branco: bloqueado', () => {
    expect(connectionTestMode(oauth({ clientId: 'outro' }))).toBe('blocked');
  });

  it('só a Url do servidor mudou e o secret em branco: bloqueado', () => {
    expect(connectionTestMode(oauth({ url: 'https://mcp.exemplo.com/v2/mcp' }))).toBe('blocked');
  });

  it('com o secret digitado, testa o que está digitado', () => {
    expect(connectionTestMode(oauth({ clientId: 'outro', credential: 's3cr3t' }))).toBe('unsaved');
  });

  it('espaço nas pontas da URL de token não bloqueia', () => {
    expect(connectionTestMode(oauth({ tokenUrl: ' https://auth.exemplo.com/oauth/token ' }))).toBe(
      'saved',
    );
  });

  it('troca de Bearer para OAuth com o secret em branco: bloqueado', () => {
    expect(
      connectionTestMode(
        oauth({ savedAuthType: 'BearerToken', savedTokenUrl: '', savedClientId: '' }),
      ),
    ).toBe('blocked');
  });

  it('no cadastro, sempre o que está digitado', () => {
    expect(connectionTestMode(oauth({ isEditing: false }))).toBe('unsaved');
  });
});
