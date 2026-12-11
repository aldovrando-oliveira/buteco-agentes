import type { OutboundAuthTexts } from '../../../components/outbound-auth/types';

// As frases da Ferramenta no bloco de autenticação compartilhado com o servidor MCP (change
// telas-catalogo-de-ferramentas, D1 e D8). O destino é "a URL base"; o resource vem desligado por padrão,
// com o texto do dono (aprovação da proposta, 10/12/2026).
//
// Sem `urlChangedRequired`: quem não mantém a credencial ao mudar o destino (o Operador) não muda a URL
// base da Ferramenta, que fica travada para ele (D2); o aviso não é alcançável aqui (convenção 25).
//
// A nota da prévia do token é afirmação estrutural sobre o apps/workers (convenção 13), lida em
// apps/workers/src/Buteco.Workers/HttpTools/HttpToolInvoker.cs (o OAuth da chamada pelo OAuthBearerHandler,
// com o cache de token compartilhado) e em OutboundAuth/OAuthBearerHandler.cs (renovação pela validade e
// reenvio único com token novo no 401 da API). GATILHO: o worker deixar de renovar ou de trocar o token no
// 401 torna a nota falsa.
export const httpToolAuthTexts: OutboundAuthTexts = {
  rebindLabels: {
    url: 'a URL base',
    tokenUrl: 'a URL de token',
    clientId: 'o client id',
  },
  oauthRebindRequiredTail:
    'Informe o client secret de novo: o secret salvo não é reaproveitado com outra URL base, outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca mantendo o salvo.',
  urlChangedKept: {
    credential:
      'Mudou a URL base. Ao salvar, a credencial salva passa a ser usada na URL nova. Para usar outra credencial, informe-a abaixo.',
    token:
      'Mudou a URL base. Ao salvar, o token salvo passa a ser usado na URL nova. Para usar outro token, informe-o abaixo.',
  },
  resourceDefault: false,
  resourceDescription:
    'Desligado por padrão: o parâmetro resource é exigência da especificação MCP, não de API REST. Ligue se o servidor de autorização pedir.',
  tokenFlow: {
    sendStep: '2. E envia o token obtido em cada requisição à API da Ferramenta',
    resourceNote: 'O parâmetro resource é a URL base, sem a query.',
    renewalNote:
      'O token não é digitado nem gravado no banco. Na execução dos agentes ele fica em memória: é renovado antes de vencer quando o servidor de autorização informa a validade, e trocado quando a API da Ferramenta o recusa. Cada teste de conexão pede um token novo.',
    resourceMarker: '<url base>',
  },
};
