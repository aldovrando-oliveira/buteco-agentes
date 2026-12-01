import { describe, expect, it } from 'vitest';
import { oauthRebind, type OAuthRebindInput } from './oauthRebind';

// Frases do protótipo aprovado (Main.dc.html, `secretRebindText`) e casos de borda da regra da
// API (McpServer.Differs), escritos aqui à parte da implementação (change
// telas-mcp-oauth-client-credentials, G8 e G9).
const SAVED: OAuthRebindInput = {
  savedUrl: 'https://mcp.exemplo.com/mcp',
  url: 'https://mcp.exemplo.com/mcp',
  savedTokenUrl: 'https://auth.exemplo.com/oauth/token',
  tokenUrl: 'https://auth.exemplo.com/oauth/token',
  savedClientId: 'buteco-agentes',
  clientId: 'buteco-agentes',
};

const OTHER_URL = 'https://mcp.exemplo.com/v2/mcp';
const OTHER_TOKEN_URL = 'https://auth2.exemplo.com/oauth/token';
const OTHER_CLIENT = 'outro-cliente';

describe('oauthRebind', () => {
  it('sem mudança, nenhum item e nenhuma frase', () => {
    expect(oauthRebind(SAVED)).toEqual({ items: [], text: null });
  });

  it.each([
    [{ url: OTHER_URL }, 'Mudou a Url do servidor MCP.'],
    [{ tokenUrl: OTHER_TOKEN_URL }, 'Mudou a URL de token.'],
    [{ clientId: OTHER_CLIENT }, 'Mudou o client id.'],
    [
      { url: OTHER_URL, tokenUrl: OTHER_TOKEN_URL },
      'Mudou a Url do servidor MCP e a URL de token.',
    ],
    [{ url: OTHER_URL, clientId: OTHER_CLIENT }, 'Mudou a Url do servidor MCP e o client id.'],
    [{ tokenUrl: OTHER_TOKEN_URL, clientId: OTHER_CLIENT }, 'Mudou a URL de token e o client id.'],
    [
      { url: OTHER_URL, tokenUrl: OTHER_TOKEN_URL, clientId: OTHER_CLIENT },
      'Mudou a Url do servidor MCP, a URL de token e o client id.',
    ],
  ])('%o → %s', (changes, text) => {
    expect(oauthRebind({ ...SAVED, ...changes }).text).toBe(text);
  });

  it('espaço e U+00A0 nas pontas do client id e da URL de token não contam', () => {
    expect(
      oauthRebind({
        ...SAVED,
        clientId: ' buteco-agentes ',
        tokenUrl: ' https://auth.exemplo.com/oauth/token ',
      }).text,
    ).toBeNull();
  });

  // O trim() nativo do navegador remove o U+FEFF, e o Trim() do .NET o mantém: a API conta
  // como mudança. Trocar `urlChanged` por trim() reprova este caso (G9).
  it('U+FEFF no fim do client id conta como mudança, como na API', () => {
    expect(oauthRebind({ ...SAVED, clientId: 'buteco-agentes﻿' }).text).toBe('Mudou o client id.');
  });

  it('caixa diferente no client id conta como mudança', () => {
    expect(oauthRebind({ ...SAVED, clientId: 'Buteco-Agentes' }).items).toEqual(['o client id']);
  });
});
