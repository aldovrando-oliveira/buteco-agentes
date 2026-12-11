import type { OutboundAuthTexts } from '../../../components/outbound-auth/types';

// As frases do servidor MCP no bloco de autenticação compartilhado (change telas-catalogo-de-ferramentas,
// D1), copiadas letra por letra do McpServerForm e do OAuthTokenFlowPreview de antes da extração. Os
// testes do formulário do MCP as afirmam; mudar uma aqui reprova algum deles (G95).
//
// A nota da prévia do token é afirmação estrutural sobre outros apps (convenção 13), lida em apps/api e
// apps/workers: specs `mcp-oauth-client-credentials`, "Token em cache por servidor em apps/workers",
// "401 e 403 do servidor MCP com token obtido em apps/workers" e "apps/api pede token novo a cada
// conexão". GATILHO: a política de cache e renovação do token em apps/workers mudar torna a nota falsa.
export const mcpAuthTexts: OutboundAuthTexts = {
  rebindLabels: {
    url: 'a Url do servidor MCP',
    tokenUrl: 'a URL de token',
    clientId: 'o client id',
  },
  oauthRebindRequiredTail:
    'Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca mantendo o salvo.',
  urlChangedKept: {
    credential:
      'Mudou a Url do servidor MCP. Ao salvar, a credencial salva passa a ser usada na Url nova. Para usar outra credencial, informe-a abaixo.',
    token:
      'Mudou a Url do servidor MCP. Ao salvar, o token salvo passa a ser usado na Url nova. Para usar outro token, informe-o abaixo.',
  },
  urlChangedRequired: {
    credential:
      'Mudou a Url do servidor MCP. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url. Sem a credencial, um Admin pode fazer esta troca mantendo a salva.',
    token:
      'Mudou a Url do servidor MCP. Informe o token de novo: o token salvo não é reaproveitado com outra Url. Sem o token, um Admin pode fazer esta troca mantendo o salvo.',
  },
  resourceDefault: true,
  resourceDescription:
    'Ligado por padrão, como pede a especificação MCP. Desligue se o servidor de autorização recusar o parâmetro.',
  tokenFlow: {
    sendStep: '2. E envia o token obtido em cada requisição ao servidor MCP',
    resourceNote: 'O parâmetro resource é a Url do servidor MCP, sem a query.',
    renewalNote:
      'O token não é digitado nem gravado no banco. Na execução dos agentes ele fica em memória: é renovado antes de vencer quando o servidor de autorização informa a validade, e trocado quando o servidor MCP o recusa. Cada teste de conexão pede um token novo.',
    resourceMarker: '<url do servidor MCP>',
  },
};
