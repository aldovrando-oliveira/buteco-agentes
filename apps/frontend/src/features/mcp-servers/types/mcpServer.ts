import type {
  OAuthClientAuthMethod,
  OAuthInput,
  OutboundAuthType,
} from '../../../components/outbound-auth/types';

// Os tipos da autenticação saíram para o bloco compartilhado com a Ferramenta (change
// telas-catalogo-de-ferramentas, D1); os nomes do MCP ficam como sinônimos, para nenhum consumidor do MCP
// mudar de import.
export type McpServerAuthType = OutboundAuthType;

// A forma de autenticação do cliente no endpoint de token, pelo nome do membro da API
// (OAuthClientAuthMethod em apps/api/src/Buteco.Api/OutboundAuth; change telas-mcp-oauth-client-credentials, D2).
export type McpOAuthClientAuthMethod = OAuthClientAuthMethod;

export interface McpServer {
  id: string;
  name: string;
  description: string;
  url: string;
  authType: McpServerAuthType;
  // Nome do header do tipo CustomHeader; nulo nos demais. A API sempre devolve
  // o campo (McpServerResponse, change mcp-autenticacao-header-customizado, D2).
  authHeaderName: string | null;
  isActive: boolean;
  createdAt: string;
  updatedAt: string;
  // Configuração do tipo OAuthClientCredentials, em claro e nula nos outros tipos
  // (McpServerResponse.cs:25-30 em apps/api). Opcionais no tipo porque respostas e fixtures
  // anteriores à #161 não têm as chaves; ausente e nulo são lidos igual (design.md, D2 e D9).
  oauthTokenUrl?: string | null;
  oauthClientId?: string | null;
  oauthScope?: string | null;
  oauthClientAuthMethod?: McpOAuthClientAuthMethod | null;
  oauthAudience?: string | null;
  oauthSendResource?: boolean | null;
}

// Os seis campos OAuth no pedido, com os nomes de fio fixados pela API. Enviados só com
// OAuthClientCredentials; escopo e audiência em branco vão ausentes (D4).
export type McpOAuthInput = OAuthInput;

export interface CreateMcpServerInput extends McpOAuthInput {
  name: string;
  description: string;
  url: string;
  authType: McpServerAuthType;
  credential?: string;
  // Enviado só com CustomHeader (design.md, D4).
  authHeaderName?: string;
}

export type UpdateMcpServerInput = CreateMcpServerInput;

export interface TestMcpServerConfigInput extends McpOAuthInput {
  url: string;
  authType: McpServerAuthType;
  credential?: string;
  authHeaderName?: string;
}

// Os três últimos vêm da política de destino (change mcp-destino-das-requisicoes, D9).
export type McpConnectionTestFailureReason =
  | 'HostUnreachable'
  | 'CredentialRejected'
  | 'CredentialDecryptionFailed'
  | 'Unknown'
  // A credencial salva tem caractere que não pode ir num header (#167; change
  // mcp-credencial-valor-validado, D3). Só sai do re-teste de um servidor salvo.
  | 'SavedCredentialInvalid'
  | 'DestinationBlocked'
  | 'RedirectRefused'
  | 'UnexpectedResponse'
  // Os seis do tipo OAuthClientCredentials (McpConnectionTestFailureReason.cs:39-54 em apps/api).
  | 'TokenEndpointBlocked'
  | 'TokenEndpointUnavailable'
  | 'OAuthClientRejected'
  | 'TokenRequestRejected'
  | 'TokenResponseInvalid'
  | 'AccessTokenRejected';

export interface McpConnectionTestResult {
  success: boolean;
  failureReason: McpConnectionTestFailureReason | null;
  message: string | null;
}

export interface McpServerTool {
  name: string;
  description: string;
}

export interface McpServerToolsResult {
  success: boolean;
  tools: McpServerTool[] | null;
  failureReason: McpConnectionTestFailureReason | null;
  message: string | null;
}
