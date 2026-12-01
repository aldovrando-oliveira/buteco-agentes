import { urlChanged } from './urlChanged';

// O que mudou entre a configuração OAuth salva e a digitada, nos três campos que tiram o client
// secret salvo de uso: a Url do servidor MCP, a URL de token e o client id (change
// telas-mcp-oauth-client-credentials, D6). A tela usa isto só para AVISAR; quem decide é a API.
//
// A comparação é a da API para os três (apps/api, McpServer.UpdateDetails e McpServer.Differs:
// ordinal, depois de tirar das pontas a lista de McpUrlRules.TrimEdges), e por isso usa
// `urlChanged` para os três: a lista de espaços das pontas continua uma só, em urlChanged.ts, que
// o EdgeSpaceListAgreementTests da lib lê e compara com a da API. Nenhuma lista nova aqui, e
// nunca o trim() nativo, que discorda do .NET no U+0085 e no U+FEFF.
//
// Escopo, audiência, forma de autenticação e envio do resource não entram: mudá-los mantém o
// secret na API (McpServer.cs:104).
export interface OAuthRebindInput {
  savedUrl: string;
  url: string;
  savedTokenUrl: string;
  tokenUrl: string;
  savedClientId: string;
  clientId: string;
}

export interface OAuthRebind {
  // Na ordem do protótipo: "a Url do servidor MCP", "a URL de token", "o client id".
  items: string[];
  // "Mudou <lista>.", com dois itens unidos por "e" e três por vírgula e "e"; nulo sem mudança.
  text: string | null;
}

export function oauthRebind(input: OAuthRebindInput): OAuthRebind {
  const items: string[] = [];
  if (urlChanged(input.savedUrl, input.url)) items.push('a Url do servidor MCP');
  if (urlChanged(input.savedTokenUrl, input.tokenUrl)) items.push('a URL de token');
  if (urlChanged(input.savedClientId, input.clientId)) items.push('o client id');

  if (items.length === 0) return { items, text: null };
  const list =
    items.length === 1 ? items[0] : `${items.slice(0, -1).join(', ')} e ${items[items.length - 1]}`;
  return { items, text: `Mudou ${list}.` };
}
