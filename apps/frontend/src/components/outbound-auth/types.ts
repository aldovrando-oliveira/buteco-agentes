// Os tipos do bloco de autenticação de saída, comum ao servidor MCP e à Ferramenta (change
// telas-catalogo-de-ferramentas, D1). Os nomes são os do fio dos dois catálogos: `OutboundAuthType` e
// `OAuthClientAuthMethod` em apps/api/src/Buteco.Api/OutboundAuth, que os dois usam desde a #341.
export type OutboundAuthType = 'None' | 'BearerToken' | 'CustomHeader' | 'OAuthClientCredentials';

export type OAuthClientAuthMethod = 'ClientSecretBasic' | 'ClientSecretPost';

// O que o bloco lê do formulário do consumidor. `url` é o destino (a Url do servidor MCP, a URL base da
// Ferramenta): o bloco não a edita, mas a compara com a salva e a usa na prévia do token.
export interface OutboundAuthValues {
  url: string;
  authType: OutboundAuthType;
  // Fica no estado mesmo quando o tipo deixa de ser CustomHeader, para quem passa pelos cartões e volta
  // não perder o que digitou; só não é enviado (design.md da change
  // frontend-mcp-autenticacao-header-customizado, D4).
  authHeaderName: string;
  credential: string;
  // Os seis campos do tipo OAuthClientCredentials, com os NOMES DE FIO da API: a chave de um 400 é o nome
  // do campo da tela, sem mapa (change telas-mcp-oauth-client-credentials, D3).
  oauthTokenUrl: string;
  oauthClientId: string;
  oauthScope: string;
  oauthAudience: string;
  oauthClientAuthMethod: OAuthClientAuthMethod;
  oauthSendResource: boolean;
}

export type OutboundAuthField = Exclude<keyof OutboundAuthValues, 'url'>;

// Os seis campos OAuth no pedido, com os nomes de fio. Enviados só com OAuthClientCredentials; escopo e
// audiência em branco vão ausentes.
export interface OAuthInput {
  oauthTokenUrl?: string;
  oauthClientId?: string;
  oauthScope?: string;
  oauthClientAuthMethod?: OAuthClientAuthMethod;
  oauthAudience?: string;
  oauthSendResource?: boolean;
}

// O que está gravado, em edição. No cadastro, o consumidor não passa nada.
export interface SavedOutboundAuth {
  authType: OutboundAuthType;
  url: string;
  tokenUrl: string;
  clientId: string;
}

// As frases que nomeiam o destino ou mudam de um consumidor para o outro. Cada consumidor declara as
// suas por inteiro (`mcpAuthTexts`, `httpToolAuthTexts`), letra por letra: montar a frase por pedaço
// esconderia uma diferença de texto do MCP atrás de uma concatenação (D1).
export interface OutboundAuthTexts {
  // Os itens de "Mudou <lista>." do tipo OAuth, na ordem: destino, URL de token, client id.
  rebindLabels: { url: string; tokenUrl: string; clientId: string };
  // Com OAuth, o fim do aviso de rebind para quem não mantém o secret salvo.
  oauthRebindRequiredTail: string;
  // Tipo mantido (exceto OAuth) e destino mudado, para quem mantém a credencial salva (o Admin).
  urlChangedKept: { credential: string; token: string };
  // O mesmo para quem não a mantém. Ausente no consumidor em que esse papel não muda o destino (a
  // Ferramenta, que trava a URL base para o Operador; D2): o caso não é alcançável ali (convenção 25).
  urlChangedRequired?: { credential: string; token: string };
  // A caixa do parâmetro resource: o padrão no cadastro e a descrição.
  resourceDefault: boolean;
  resourceDescription: string;
  // A caixa de como o token é obtido e enviado.
  tokenFlow: {
    sendStep: string;
    resourceNote: string;
    renewalNote: string;
    resourceMarker: string;
  };
}
