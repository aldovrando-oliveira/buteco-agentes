import { describe, expect, it } from 'vitest';
import { resourceLikeApi } from './oauthResource';

// Acordo entre a caixa da tela e a API sobre o `resource` (change
// telas-mcp-oauth-client-credentials, DP1 (b) e G16).
//
// As quatro primeiras linhas são a tabela de entrada e saída de
// apps/api/tests/Buteco.Api.Tests/McpOAuthResourceAndRedactionTests.cs:11-17
// (Resource_IsSchemeHostPortAndPath_WithoutQueryAndFragment), copiada sem mudança. As outras são
// os casos de borda, com a saída da API medida em 30/11/2026 com `dotnet fsi` chamando
// `Uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped)`,
// que é o que McpOAuthResource.From faz.
const agrees: [string, string][] = [
  // McpOAuthResourceAndRedactionTests.cs:12-15
  ['HTTPS://MCP.Example.com:8443/mcp?api_key=x', 'https://mcp.example.com:8443/mcp'],
  ['https://mcp.example.com:443/mcp', 'https://mcp.example.com/mcp'],
  ['https://mcp.example.com/Caminho/MCP#fragmento', 'https://mcp.example.com/Caminho/MCP'],
  ['http://127.0.0.1:8080/mcp', 'http://127.0.0.1:8080/mcp'],
  // Bordas medidas na API
  ['https://MCP.EXAMPLE.COM/mcp', 'https://mcp.example.com/mcp'],
  ['https://mcp.example.com', 'https://mcp.example.com/'],
  ['https://mcp.example.com?x=1', 'https://mcp.example.com/'],
  ['http://mcp.example.com:80/mcp', 'http://mcp.example.com/mcp'],
  ['https://mcp.example.com:0443/mcp', 'https://mcp.example.com/mcp'],
  ['https://mcp.example.com/a/../mcp', 'https://mcp.example.com/mcp'],
  ['https://[::1]:8443/mcp', 'https://[::1]:8443/mcp'],
  ['https://mcp.example.com/mcp/', 'https://mcp.example.com/mcp/'],
  ['  https://mcp.example.com/mcp ', 'https://mcp.example.com/mcp'],
];

// Casos em que o `URL` do navegador e a API discordam (design.md, DP1-a): a caixa mostra o
// marcador em vez de afirmar um valor que não é o enviado.
const disagrees: [string, string][] = [
  [
    'host fora do ASCII (API: o host como digitado; URL: punycode)',
    'https://mcpção.example.com/mcp',
  ],
  ['%7E no caminho (API: ~; URL: %7E)', 'https://mcp.example.com/%7Emcp'],
  ['| no caminho (API: %7C; URL: |)', 'https://mcp.example.com/a|b'],
  ['barra invertida (API: exceção; URL: /)', 'https://mcp.example.com\\mcp'],
];

describe('resourceLikeApi', () => {
  it.each(agrees)('%s → %s', (url, expected) => {
    expect(resourceLikeApi(url)).toBe(expected);
  });

  it.each(disagrees)('%s: sem valor calculado', (_, url) => {
    expect(resourceLikeApi(url)).toBeNull();
  });

  it.each([[''], ['   '], ['não é url'], ['ftp://mcp.example.com/mcp']])(
    'Url vazia ou inválida (%j): sem valor calculado',
    (url) => {
      expect(resourceLikeApi(url)).toBeNull();
    },
  );
});
