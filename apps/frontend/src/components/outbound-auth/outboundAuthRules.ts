import { authTypeLabels } from './authTypeLabels';
import { destinationRebind, type DestinationRebind } from './destinationRebind';
import { urlChanged } from './urlChanged';
import type { OAuthInput, OutboundAuthTexts, OutboundAuthValues, SavedOutboundAuth } from './types';

// As regras do bloco de autenticação que decidem o que a tela mostra e o que envia, comuns ao servidor MCP
// e à Ferramenta. Estavam em closures do McpServerForm e saíram quando a Ferramenta virou o segundo
// consumidor (change telas-catalogo-de-ferramentas, D1). Afirmação estrutural sobre outro app (convenção
// 13): a regra que prende a credencial ao tipo e ao destino é a de OutboundCredentialBinding em
// apps/api/src/Buteco.Api/OutboundAuth, que os dois catálogos usam desde a #341 (MCP: McpServer.UpdateDetails;
// Ferramenta: UpdateHttpToolCommandHandler). GATILHO: a regra mudar para um dos papéis torna os avisos
// falsos.

// Mensagens de obrigatoriedade do tipo OAuth: as mesmas constantes da API (OutboundAuth/OAuthRules), para
// que a tela e a API digam o mesmo do mesmo campo. Só "vazio" é checado aqui; o formato é da API.
export const TOKEN_URL_MISSING = 'Informe a URL de token do servidor de autorização.';
export const CLIENT_ID_MISSING = 'Informe o client id emitido pelo serviço.';
export const SECRET_MISSING =
  'O client secret é obrigatório para o tipo de autenticação informado.';

export interface OutboundAuthContext {
  isEditing: boolean;
  // O que está gravado; no cadastro, nada (o tipo salvo vale None, e as URLs, vazias).
  saved?: SavedOutboundAuth;
  // O papel da sessão mantém a credencial salva ao mudar o destino: só o Admin (change
  // mcp-url-credencial-por-papel, D4). A decisão é da API, pelo papel gravado; isto escolhe a tela.
  keepsCredentialOnDestinationChange: boolean;
  texts: OutboundAuthTexts;
}

export function savedAuthTypeOf(context: OutboundAuthContext) {
  return context.saved?.authType ?? 'None';
}

export function rebindOf(
  context: OutboundAuthContext,
  values: OutboundAuthValues,
): DestinationRebind {
  return destinationRebind(
    {
      savedUrl: context.saved?.url ?? '',
      url: values.url,
      savedTokenUrl: context.saved?.tokenUrl ?? '',
      tokenUrl: values.oauthTokenUrl,
      savedClientId: context.saved?.clientId ?? '',
      clientId: values.oauthClientId,
    },
    context.texts.rebindLabels,
  );
}

export function typeChangedOf(context: OutboundAuthContext, values: OutboundAuthValues) {
  return context.isEditing && values.authType !== savedAuthTypeOf(context);
}

// Com o tipo salvo mantido e exigindo credencial, o destino mudado: a Url (ou a URL base) nos tipos com
// credencial; com OAuth, também a URL de token e o client id (change telas-mcp-oauth-client-credentials, D6).
export function destinationMovedOf(context: OutboundAuthContext, values: OutboundAuthValues) {
  return (
    context.isEditing &&
    values.authType !== 'None' &&
    values.authType === savedAuthTypeOf(context) &&
    (values.authType === 'OAuthClientCredentials'
      ? rebindOf(context, values).items.length > 0
      : urlChanged(context.saved?.url ?? '', values.url))
  );
}

// Em edição com o tipo e o destino mantidos, credencial em branco mantém a atual; para o Admin, também com
// o destino mudado.
export function keepsSavedCredentialOf(context: OutboundAuthContext, values: OutboundAuthValues) {
  return (
    context.isEditing &&
    !typeChangedOf(context, values) &&
    !(destinationMovedOf(context, values) && !context.keepsCredentialOnDestinationChange)
  );
}

// A mensagem de credencial obrigatória do cliente, ou nula. Só obrigatoriedade: o formato é da API.
export function credentialError(
  context: OutboundAuthContext,
  values: OutboundAuthValues,
): string | null {
  if (values.authType === 'None' || values.credential.trim()) {
    return null;
  }
  if (!context.isEditing) {
    return values.authType === 'OAuthClientCredentials'
      ? SECRET_MISSING
      : 'A credencial é obrigatória para o tipo de autenticação informado.';
  }
  // Em edição, em branco mantém a credencial atual — salvo na troca de tipo, em que a API a apaga e exige
  // uma nova (D4 da #160), e na mudança do destino com o tipo mantido para quem não a mantém.
  if (typeChangedOf(context, values)) {
    return `Informe a credencial nova para o tipo ${authTypeLabels[values.authType]}.`;
  }
  if (!context.keepsCredentialOnDestinationChange && destinationMovedOf(context, values)) {
    return values.authType === 'OAuthClientCredentials'
      ? 'Informe o client secret de novo para salvar esta alteração.'
      : values.authType === 'CustomHeader'
        ? 'Informe o token de novo para salvar esta alteração.'
        : 'Informe a credencial de novo para salvar esta alteração.';
  }
  return null;
}

export function oauthFieldError(
  field: 'oauthTokenUrl' | 'oauthClientId',
  values: OutboundAuthValues,
) {
  if (values.authType !== 'OAuthClientCredentials' || values[field].trim()) {
    return null;
  }
  return field === 'oauthTokenUrl' ? TOKEN_URL_MISSING : CLIENT_ID_MISSING;
}

export function authHeaderNameError(values: OutboundAuthValues) {
  return values.authType === 'CustomHeader' && !values.authHeaderName.trim()
    ? 'Informe o nome do header em que o serviço espera o token.'
    : null;
}

// Os seis campos OAuth como a API os recebe: URL de token e client id como digitados (a API apara a URL de
// token e recusa espaço no client id com mensagem própria; aparar aqui seria corrigir no cliente o que é
// dela), método e envio do resource sempre, e escopo e audiência só quando não estão em branco, porque a
// API recusa `""` nos dois.
export function oauthPayload(values: {
  oauthTokenUrl: string;
  oauthClientId: string;
  oauthScope: string;
  oauthAudience: string;
  oauthClientAuthMethod: OutboundAuthValues['oauthClientAuthMethod'];
  oauthSendResource: boolean;
}): OAuthInput {
  return {
    oauthTokenUrl: values.oauthTokenUrl,
    oauthClientId: values.oauthClientId,
    ...(values.oauthScope.trim() ? { oauthScope: values.oauthScope } : {}),
    oauthClientAuthMethod: values.oauthClientAuthMethod,
    ...(values.oauthAudience.trim() ? { oauthAudience: values.oauthAudience } : {}),
    oauthSendResource: values.oauthSendResource,
  };
}

// A autenticação como o corpo de cadastro e de edição a leva: credencial só quando digitada e o tipo a
// exige, o nome do header só com CustomHeader e os campos OAuth só com OAuth. O nome do header vai como
// digitado, sem `trim`: a API recusa espaço com mensagem própria.
export function authPayload(values: OutboundAuthValues) {
  return {
    authType: values.authType,
    credential:
      values.authType === 'None' || !values.credential.trim() ? undefined : values.credential,
    ...(values.authType === 'CustomHeader' ? { authHeaderName: values.authHeaderName } : {}),
    ...(values.authType === 'OAuthClientCredentials' ? oauthPayload(values) : {}),
  };
}
