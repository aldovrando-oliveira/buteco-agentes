import { urlChanged } from './urlChanged';

// O que mudou entre a configuração OAuth salva e a digitada, nos três campos que tiram o client secret
// salvo de uso: o destino (a Url do servidor MCP, a URL base da Ferramenta), a URL de token e o client
// id. Saiu de features/mcp-servers/utils/oauthRebind.ts (change telas-catalogo-de-ferramentas, D1), com
// os rótulos dos itens vindos de quem chama; o oauthRebind do MCP passa os dele. A tela usa isto só para
// AVISAR; quem decide é a API.
//
// A comparação é a da API para os três (ordinal, depois de tirar das pontas a lista de
// McpUrlRules.TrimEdges; a mesma regra em OutboundCredentialBinding.Differs para a Ferramenta), e por
// isso usa `urlChanged` para os três: a lista de espaços das pontas continua uma só, em urlChanged.ts,
// que o EdgeSpaceListAgreementTests da lib lê e compara com a da API.
//
// Escopo, audiência, forma de autenticação e envio do resource não entram: mudá-los mantém o secret.
export interface DestinationRebindInput {
  savedUrl: string;
  url: string;
  savedTokenUrl: string;
  tokenUrl: string;
  savedClientId: string;
  clientId: string;
}

export interface DestinationRebindLabels {
  url: string;
  tokenUrl: string;
  clientId: string;
}

export interface DestinationRebind {
  items: string[];
  // "Mudou <lista>.", com dois itens unidos por "e" e três por vírgula e "e"; nulo sem mudança.
  text: string | null;
}

export function destinationRebind(
  input: DestinationRebindInput,
  labels: DestinationRebindLabels,
): DestinationRebind {
  const items: string[] = [];
  if (urlChanged(input.savedUrl, input.url)) items.push(labels.url);
  if (urlChanged(input.savedTokenUrl, input.tokenUrl)) items.push(labels.tokenUrl);
  if (urlChanged(input.savedClientId, input.clientId)) items.push(labels.clientId);

  if (items.length === 0) return { items, text: null };
  const list =
    items.length === 1 ? items[0] : `${items.slice(0, -1).join(', ')} e ${items[items.length - 1]}`;
  return { items, text: `Mudou ${list}.` };
}
