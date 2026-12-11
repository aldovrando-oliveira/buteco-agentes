import { describe, expect, it } from 'vitest';
import {
  authPayload,
  credentialError,
  destinationMovedOf,
  keepsSavedCredentialOf,
  type OutboundAuthContext,
} from './outboundAuthRules';
import type { OutboundAuthTexts, OutboundAuthValues } from './types';

const TEXTS: OutboundAuthTexts = {
  rebindLabels: { url: 'a URL base', tokenUrl: 'a URL de token', clientId: 'o client id' },
  oauthRebindRequiredTail: 'cauda',
  urlChangedKept: { credential: 'mantida', token: 'mantido' },
  resourceDefault: false,
  resourceDescription: 'descrição',
  tokenFlow: { sendStep: 'passo', resourceNote: 'nota', renewalNote: 'renova', resourceMarker: '<m>' },
};

const values = (overrides: Partial<OutboundAuthValues> = {}): OutboundAuthValues => ({
  url: 'https://api.exemplo.test/v1',
  authType: 'BearerToken',
  authHeaderName: '',
  credential: '',
  oauthTokenUrl: '',
  oauthClientId: '',
  oauthScope: '',
  oauthAudience: '',
  oauthClientAuthMethod: 'ClientSecretBasic',
  oauthSendResource: false,
  ...overrides,
});

const editing = (keeps: boolean): OutboundAuthContext => ({
  isEditing: true,
  saved: { authType: 'BearerToken', url: 'https://api.exemplo.test/v1', tokenUrl: '', clientId: '' },
  keepsCredentialOnDestinationChange: keeps,
  texts: TEXTS,
});

describe('outboundAuthRules', () => {
  it('cadastro exige a credencial dos tipos que a pedem', () => {
    const create: OutboundAuthContext = {
      isEditing: false,
      keepsCredentialOnDestinationChange: true,
      texts: TEXTS,
    };
    expect(credentialError(create, values())).toBe(
      'A credencial é obrigatória para o tipo de autenticação informado.',
    );
    expect(credentialError(create, values({ authType: 'OAuthClientCredentials' }))).toBe(
      'O client secret é obrigatório para o tipo de autenticação informado.',
    );
    expect(credentialError(create, values({ authType: 'None' }))).toBeNull();
  });

  it('troca de tipo exige a credencial nova', () => {
    expect(credentialError(editing(true), values({ authType: 'CustomHeader' }))).toBe(
      'Informe a credencial nova para o tipo Token em header customizado.',
    );
  });

  it('destino mudado: quem mantém, mantém; quem não mantém, precisa informar', () => {
    const moved = values({ url: 'https://outra.exemplo.test/v1' });
    expect(destinationMovedOf(editing(true), moved)).toBe(true);
    expect(credentialError(editing(true), moved)).toBeNull();
    expect(keepsSavedCredentialOf(editing(true), moved)).toBe(true);
    expect(credentialError(editing(false), moved)).toBe(
      'Informe a credencial de novo para salvar esta alteração.',
    );
    expect(keepsSavedCredentialOf(editing(false), moved)).toBe(false);
  });

  it('o corpo leva só os campos do tipo', () => {
    expect(authPayload(values({ credential: 'x', oauthTokenUrl: 'https://t' }))).toEqual({
      authType: 'BearerToken',
      credential: 'x',
    });
    expect(
      authPayload(
        values({
          authType: 'OAuthClientCredentials',
          oauthTokenUrl: 'https://t',
          oauthClientId: 'c',
          oauthScope: '  ',
          credential: 's',
        }),
      ),
    ).toEqual({
      authType: 'OAuthClientCredentials',
      credential: 's',
      oauthTokenUrl: 'https://t',
      oauthClientId: 'c',
      oauthClientAuthMethod: 'ClientSecretBasic',
      oauthSendResource: false,
    });
  });
});
