import { describe, expect, it } from 'vitest';
import { tokenTestMode, type TokenTestModeInput } from './tokenTestMode';

const SAVED: TokenTestModeInput = {
  isEditing: true,
  canTestUnsaved: true,
  savedAuthType: 'OAuthClientCredentials',
  authType: 'OAuthClientCredentials',
  credential: '',
  savedUrl: 'https://api.exemplo.test/v1',
  url: 'https://api.exemplo.test/v1',
  savedTokenUrl: 'https://auth.exemplo.test/token',
  tokenUrl: 'https://auth.exemplo.test/token',
  savedClientId: 'cliente-1',
  clientId: 'cliente-1',
};

// A tabela de D5 do design.md da change telas-catalogo-de-ferramentas, linha por linha.
describe('tokenTestMode', () => {
  it('cadastro: o não salvo', () => {
    expect(tokenTestMode({ ...SAVED, isEditing: false, savedAuthType: 'None' })).toBe('unsaved');
  });

  it('Admin, sem mudança e sem secret: o salvo', () => {
    expect(tokenTestMode(SAVED)).toBe('saved');
  });

  it('Admin com o secret digitado: o não salvo', () => {
    expect(tokenTestMode({ ...SAVED, credential: 's' })).toBe('unsaved');
  });

  it('Admin com a URL de token mudada e sem secret: bloqueado', () => {
    expect(tokenTestMode({ ...SAVED, tokenUrl: 'https://outra.test/token' })).toBe('blocked');
  });

  it('Admin entrando no OAuth sem secret: bloqueado; com secret: o não salvo', () => {
    expect(tokenTestMode({ ...SAVED, savedAuthType: 'BearerToken' })).toBe('blocked');
    expect(tokenTestMode({ ...SAVED, savedAuthType: 'BearerToken', credential: 's' })).toBe(
      'unsaved',
    );
  });

  // GUARDA G102: reprova com o Operador usando o não salvo ao digitar o secret.
  it('Operador: sempre o salvo, mesmo com o secret digitado ou o client id mudado', () => {
    const operator = { ...SAVED, canTestUnsaved: false };
    expect(tokenTestMode(operator)).toBe('saved');
    expect(tokenTestMode({ ...operator, credential: 's' })).toBe('saved');
    expect(tokenTestMode({ ...operator, clientId: 'outro' })).toBe('saved');
  });
});
