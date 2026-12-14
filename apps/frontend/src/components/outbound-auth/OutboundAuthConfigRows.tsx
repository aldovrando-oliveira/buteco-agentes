import type { ReactNode } from 'react';
import { Group, Text } from '@mantine/core';
import { authTypeLabels } from './authTypeLabels';
import type { OAuthClientAuthMethod, OutboundAuthType } from './types';

// As linhas de autenticação do quadro de configuração do detalhe, comuns ao servidor MCP e à Ferramenta.
// Saíram do McpServerConfigCard quando a Ferramenta virou o segundo consumidor (change
// telas-catalogo-de-ferramentas, D7), sem mudar marcação, rótulo nem texto.
export interface OutboundAuthSummary {
  authType: OutboundAuthType;
  authHeaderName: string | null;
  oauthTokenUrl?: string | null;
  oauthClientId?: string | null;
  oauthScope?: string | null;
  oauthClientAuthMethod?: OAuthClientAuthMethod | null;
  oauthAudience?: string | null;
  oauthSendResource?: boolean | null;
}

const clientAuthMethodLabels: Record<OAuthClientAuthMethod, string> = {
  ClientSecretBasic: 'Header Authorization: Basic',
  ClientSecretPost: 'Corpo do pedido',
};

export function ConfigRow({ label, children }: { label: string; children: ReactNode }) {
  return (
    <Group justify="space-between" gap="sm" wrap="nowrap" align="flex-start">
      <Text size="sm" c="dimmed" style={{ flexShrink: 0 }}>
        {label}
      </Text>
      {children}
    </Group>
  );
}

export function OutboundAuthConfigRows({ auth }: { auth: OutboundAuthSummary }) {
  return (
    <>
      <ConfigRow label="Autenticação">
        <Text size="sm" ta="right">
          {authTypeLabels[auth.authType]}
        </Text>
      </ConfigRow>

      {/* Só com CustomHeader, que é o único tipo com nome de header
              (design.md da change frontend-mcp-autenticacao-header-customizado,
              D7). A API não aceita CustomHeader sem o nome; se ele chegar nulo
              assim mesmo, é registro que não veio, e a linha diz `—` em vez de
              ficar vazia (convenção 13). */}
      {auth.authType === 'CustomHeader' && (
        <ConfigRow label="Header">
          <Text
            size="sm"
            ff="monospace"
            ta="right"
            style={{ wordBreak: 'break-all' }}
            data-testid="auth-header-row"
          >
            {auth.authHeaderName ?? '—'}
          </Text>
        </ConfigRow>
      )}

      {/* Configuração do tipo OAuth, em claro, na ordem do quadro `Detalhe` do protótipo
              aprovado 1796015944-5763 (change telas-mcp-oauth-client-credentials, D9). Três
              estados por linha (convenção 13): o valor; a frase de "não vai" para escopo e
              audiência nulos, que é decisão gravada; e `—` para o campo que a API sempre grava com
              OAuth (McpServer.cs e HttpTool.cs em apps/api) e chegou nulo, que é registro que não veio. */}
      {auth.authType === 'OAuthClientCredentials' && (
        <>
          <ConfigRow label="URL de token">
            <Text
              size="sm"
              ff="monospace"
              ta="right"
              style={{ wordBreak: 'break-all' }}
              data-testid="oauth-token-url-row"
            >
              {auth.oauthTokenUrl ?? '—'}
            </Text>
          </ConfigRow>
          <ConfigRow label="Client ID">
            <Text
              size="sm"
              ff="monospace"
              ta="right"
              style={{ wordBreak: 'break-all' }}
              data-testid="oauth-client-id-row"
            >
              {auth.oauthClientId ?? '—'}
            </Text>
          </ConfigRow>
          <ConfigRow label="Escopo">
            {auth.oauthScope ? (
              <Text
                size="sm"
                ff="monospace"
                ta="right"
                style={{ wordBreak: 'break-all' }}
                data-testid="oauth-scope-row"
              >
                {auth.oauthScope}
              </Text>
            ) : (
              <Text size="sm" c="dimmed" ta="right" data-testid="oauth-scope-row">
                Nenhum (o pedido de token vai sem escopo)
              </Text>
            )}
          </ConfigRow>
          <ConfigRow label="Audiência">
            {auth.oauthAudience ? (
              <Text
                size="sm"
                ff="monospace"
                ta="right"
                style={{ wordBreak: 'break-all' }}
                data-testid="oauth-audience-row"
              >
                {auth.oauthAudience}
              </Text>
            ) : (
              <Text size="sm" c="dimmed" ta="right" data-testid="oauth-audience-row">
                Nenhuma (o pedido de token vai sem audience)
              </Text>
            )}
          </ConfigRow>
          <ConfigRow label="Parâmetro resource">
            <Text size="sm" ta="right" data-testid="oauth-send-resource-row">
              {auth.oauthSendResource == null
                ? '—'
                : auth.oauthSendResource
                  ? 'Enviado'
                  : 'Não enviado'}
            </Text>
          </ConfigRow>
          <ConfigRow label="Autenticação do cliente">
            <Text size="sm" ta="right" data-testid="oauth-client-auth-method-row">
              {auth.oauthClientAuthMethod
                ? (clientAuthMethodLabels[auth.oauthClientAuthMethod] ?? '—')
                : '—'}
            </Text>
          </ConfigRow>
        </>
      )}

      {/* A API nunca devolve o valor da credencial. A linha existe para
              responder se existe credencial salva, e diz que está cifrada
              para que a máscara não seja lida como truncamento (Decision 7
              do design.md da change frontend-mcp-servidor-uso-e-diagnostico). */}
      {auth.authType !== 'None' &&
        (auth.authType === 'OAuthClientCredentials' ? (
          <ConfigRow label="Client secret">
            <Text size="sm" c="dimmed" ta="right" data-testid="credential-row">
              •••••••• cifrado, nunca devolvido pela API
            </Text>
          </ConfigRow>
        ) : (
          <ConfigRow label="Credencial">
            <Text size="sm" c="dimmed" ta="right" data-testid="credential-row">
              •••••••• cifrada, nunca devolvida pela API
            </Text>
          </ConfigRow>
        ))}
    </>
  );
}
