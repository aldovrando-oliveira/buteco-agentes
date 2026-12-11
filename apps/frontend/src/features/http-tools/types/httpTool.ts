import type {
  OAuthClientAuthMethod,
  OAuthInput,
  OutboundAuthType,
} from '../../../components/outbound-auth/types';

// A Ferramenta como a API a devolve (HttpToolResponse em apps/api; spec http-tool-catalog). Os campos de um
// tipo de autenticação são nulos nos outros, e a credencial nunca volta.
export interface HttpTool {
  id: string;
  name: string;
  // Só para quem opera o painel: não vai para o modelo (spec http-tool-catalog).
  description: string;
  baseUrl: string;
  authType: OutboundAuthType;
  authHeaderName: string | null;
  oauthTokenUrl: string | null;
  oauthClientId: string | null;
  oauthScope: string | null;
  oauthClientAuthMethod: OAuthClientAuthMethod | null;
  oauthAudience: string | null;
  oauthSendResource: boolean | null;
  defaultTimeoutSeconds: number;
  responseMaxCharacters: number;
  // A quantidade de operações gravadas: a coluna "Endpoints" (change telas-catalogo-de-ferramentas, D4).
  operationCount: number;
  isActive: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface HttpToolInput extends OAuthInput {
  name: string;
  description: string;
  baseUrl: string;
  defaultTimeoutSeconds: number;
  responseMaxCharacters: number;
  authType: OutboundAuthType;
  credential?: string;
  // Enviado só com CustomHeader.
  authHeaderName?: string;
}

// O teste de token de uma configuração não salva (só o Admin; POST /http-tools/token-test).
export interface HttpToolTokenTestInput extends OAuthInput {
  baseUrl: string;
  authType: OutboundAuthType;
  credential?: string;
}

// Os motivos do teste de token da Ferramenta, pelo nome do membro que a API escreve
// (HttpToolTokenTestFailureReason em apps/api/src/Buteco.Api/HttpTools/Connectivity). Lista própria, sem ler
// a do servidor MCP (change telas-catalogo-de-ferramentas, D5); o HttpToolFailureReasonWireAgreementTests do
// apps/api lê esta união e reprova se ela divergir do enum.
export type HttpToolTokenTestFailureReason =
  | 'TokenEndpointBlocked'
  | 'TokenEndpointUnavailable'
  | 'OAuthClientRejected'
  | 'TokenRequestRejected'
  | 'TokenResponseInvalid'
  | 'CredentialDecryptionFailed'
  | 'Unknown';

export interface HttpToolTokenTestResult {
  success: boolean;
  // `string`, e não só a união: o valor vem da rede, e uma API à frente pode mandar um motivo que esta tela
  // não conhece (D5: texto neutro, nunca o de outro motivo).
  failureReason: HttpToolTokenTestFailureReason | string | null;
  message: string | null;
}

// Só o que esta change lê de uma operação: o `secret` de cada parâmetro, para o aviso dos segredos na troca
// da URL base (D3). O valor fixo secreto nunca volta da API.
export interface HttpToolOperationSummary {
  id: string;
  parameters: { name: string; secret: boolean }[];
}
