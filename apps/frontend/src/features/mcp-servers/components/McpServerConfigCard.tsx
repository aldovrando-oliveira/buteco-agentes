import { Group, Stack, Text } from '@mantine/core';
import { SectionedCard } from '../../../components/data/SectionedCard';
import { authTypeLabels } from '../utils/authTypeLabels';
import type { McpOAuthClientAuthMethod, McpServer } from '../types/mcpServer';

interface McpServerConfigCardProps {
  mcpServer: McpServer;
}

const clientAuthMethodLabels: Record<McpOAuthClientAuthMethod, string> = {
  ClientSecretBasic: 'Header Authorization: Basic',
  ClientSecretPost: 'Corpo do pedido',
};

function ConfigRow({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <Group justify="space-between" gap="sm" wrap="nowrap" align="flex-start">
      <Text size="sm" c="dimmed" style={{ flexShrink: 0 }}>
        {label}
      </Text>
      {children}
    </Group>
  );
}

export function McpServerConfigCard({ mcpServer }: McpServerConfigCardProps) {
  return (
    <SectionedCard title="Configuração">
      <Stack gap="sm" px="md" py="sm">
        <ConfigRow label="Url">
          <Text size="sm" ff="monospace" ta="right" style={{ wordBreak: 'break-all' }}>
            {mcpServer.url}
          </Text>
        </ConfigRow>

        <ConfigRow label="Autenticação">
          <Text size="sm" ta="right">
            {authTypeLabels[mcpServer.authType]}
          </Text>
        </ConfigRow>

        {/* Só com CustomHeader, que é o único tipo com nome de header
            (design.md da change frontend-mcp-autenticacao-header-customizado,
            D7). A API não aceita CustomHeader sem o nome; se ele chegar nulo
            assim mesmo, é registro que não veio, e a linha diz `—` em vez de
            ficar vazia (convenção 13). */}
        {mcpServer.authType === 'CustomHeader' && (
          <ConfigRow label="Header">
            <Text
              size="sm"
              ff="monospace"
              ta="right"
              style={{ wordBreak: 'break-all' }}
              data-testid="auth-header-row"
            >
              {mcpServer.authHeaderName ?? '—'}
            </Text>
          </ConfigRow>
        )}

        {/* Configuração do tipo OAuth, em claro, na ordem do quadro `Detalhe` do protótipo
            aprovado 1796015944-5763 (change telas-mcp-oauth-client-credentials, D9). Três
            estados por linha (convenção 13): o valor; a frase de "não vai" para escopo e
            audiência nulos, que é decisão gravada; e `—` para o campo que a API sempre grava com
            OAuth (McpServer.cs:157-166 em apps/api) e chegou nulo, que é registro que não veio. */}
        {mcpServer.authType === 'OAuthClientCredentials' && (
          <>
            <ConfigRow label="URL de token">
              <Text
                size="sm"
                ff="monospace"
                ta="right"
                style={{ wordBreak: 'break-all' }}
                data-testid="oauth-token-url-row"
              >
                {mcpServer.oauthTokenUrl ?? '—'}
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
                {mcpServer.oauthClientId ?? '—'}
              </Text>
            </ConfigRow>
            <ConfigRow label="Escopo">
              {mcpServer.oauthScope ? (
                <Text
                  size="sm"
                  ff="monospace"
                  ta="right"
                  style={{ wordBreak: 'break-all' }}
                  data-testid="oauth-scope-row"
                >
                  {mcpServer.oauthScope}
                </Text>
              ) : (
                <Text size="sm" c="dimmed" ta="right" data-testid="oauth-scope-row">
                  Nenhum (o pedido de token vai sem escopo)
                </Text>
              )}
            </ConfigRow>
            <ConfigRow label="Audiência">
              {mcpServer.oauthAudience ? (
                <Text
                  size="sm"
                  ff="monospace"
                  ta="right"
                  style={{ wordBreak: 'break-all' }}
                  data-testid="oauth-audience-row"
                >
                  {mcpServer.oauthAudience}
                </Text>
              ) : (
                <Text size="sm" c="dimmed" ta="right" data-testid="oauth-audience-row">
                  Nenhuma (o pedido de token vai sem audience)
                </Text>
              )}
            </ConfigRow>
            <ConfigRow label="Parâmetro resource">
              <Text size="sm" ta="right" data-testid="oauth-send-resource-row">
                {mcpServer.oauthSendResource == null
                  ? '—'
                  : mcpServer.oauthSendResource
                    ? 'Enviado'
                    : 'Não enviado'}
              </Text>
            </ConfigRow>
            <ConfigRow label="Autenticação do cliente">
              <Text size="sm" ta="right" data-testid="oauth-client-auth-method-row">
                {mcpServer.oauthClientAuthMethod
                  ? (clientAuthMethodLabels[mcpServer.oauthClientAuthMethod] ?? '—')
                  : '—'}
              </Text>
            </ConfigRow>
          </>
        )}

        {/* A API nunca devolve o valor da credencial. A linha existe para
            responder se existe credencial salva, e diz que está cifrada
            para que a máscara não seja lida como truncamento (Decision 7
            do design.md da change frontend-mcp-servidor-uso-e-diagnostico). */}
        {mcpServer.authType !== 'None' &&
          (mcpServer.authType === 'OAuthClientCredentials' ? (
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

        <ConfigRow label="Criado em">
          <Text size="sm" ta="right">
            {new Date(mcpServer.createdAt).toLocaleString('pt-BR')}
          </Text>
        </ConfigRow>

        <ConfigRow label="Atualizado em">
          <Text size="sm" ta="right">
            {new Date(mcpServer.updatedAt).toLocaleString('pt-BR')}
          </Text>
        </ConfigRow>
      </Stack>
    </SectionedCard>
  );
}
