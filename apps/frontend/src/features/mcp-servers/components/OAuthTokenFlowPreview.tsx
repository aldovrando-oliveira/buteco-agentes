import { Box, Stack, Text } from '@mantine/core';
import { resourceLikeApi } from '../utils/oauthResource';
import type { McpOAuthClientAuthMethod } from '../types/mcpServer';

interface OAuthTokenFlowPreviewProps {
  url: string;
  tokenUrl: string;
  clientId: string;
  scope: string;
  audience: string;
  clientAuthMethod: McpOAuthClientAuthMethod;
  sendResource: boolean;
}

const MASK = '••••••••';

// A caixa "como o token é obtido e enviado" do tipo OAuth (protótipo aprovado 1796015944-5763,
// decisão 8 do dono; change telas-mcp-oauth-client-credentials, D10). O secret e o token nunca
// entram: o secret vai mascarado, e o token é o marcador `<token obtido>`.
//
// Afirmação estrutural sobre outros apps (convenção 13), lida em apps/api:
// - o pedido: `POST` na URL de token, `grant_type=client_credentials`, `scope` e `audience` só
//   quando presentes, `resource` só com o envio ligado, `client_id` e `client_secret` no corpo com
//   ClientSecretPost, e `Authorization: Basic` com ClientSecretBasic
//   (McpServers/OAuth/McpOAuthTokenClient.cs:76-110);
// - o `resource`: McpServers/OAuth/McpOAuthResource.cs:11-15 (ver utils/oauthResource.ts);
// - o envio do token: `Authorization: Bearer` (McpServers/Connectivity/McpConnectionTester.cs:204,
//   e o espelho em apps/workers);
// - a nota: specs `mcp-oauth-client-credentials`, "Token em cache por servidor em apps/workers",
//   "401 e 403 do servidor MCP com token obtido em apps/workers" e "apps/api pede token novo a
//   cada conexão".
// O corpo aparece legível, sem a codificação de formulário; só o espaço do escopo vira `+`, como
// no protótipo (DP1). GATILHO: mudar o corpo do pedido, o default do método ou do resource, ou a
// política de cache e renovação do token em apps/workers, torna esta caixa falsa.
export function OAuthTokenFlowPreview({
  url,
  tokenUrl,
  clientId,
  scope,
  audience,
  clientAuthMethod,
  sendResource,
}: OAuthTokenFlowPreviewProps) {
  const body =
    'grant_type=client_credentials' +
    (clientAuthMethod === 'ClientSecretPost'
      ? `&client_id=${clientId.trim() || '<client id>'}&client_secret=${MASK}`
      : '') +
    (scope.trim() ? `&scope=${scope.trim().split(/\s+/).join('+')}` : '') +
    (audience.trim() ? `&audience=${audience.trim()}` : '') +
    (sendResource ? `&resource=${resourceLikeApi(url) ?? '<url do servidor MCP>'}` : '');

  const line = (text: string, testId: string) => (
    <Text size="sm" ff="monospace" style={{ wordBreak: 'break-all' }} data-testid={testId}>
      {text}
    </Text>
  );

  return (
    <Box
      p="sm"
      bg="var(--buteco-surface-subtle)"
      style={{
        borderRadius: 'var(--mantine-radius-sm)',
        border: '1px solid var(--mantine-color-default-border)',
      }}
      data-testid="oauth-token-flow-preview"
    >
      <Stack gap={10}>
        <Stack gap={5}>
          <Text size="xs" c="dimmed">
            1. A plataforma pede o token ao servidor de autorização
          </Text>
          {line(`POST ${tokenUrl.trim() || '<url de token>'}`, 'oauth-preview-request')}
          {clientAuthMethod === 'ClientSecretBasic' &&
            line(`Authorization: Basic ${MASK}`, 'oauth-preview-basic')}
          {line(body, 'oauth-preview-body')}
        </Stack>
        <Stack gap={5}>
          <Text size="xs" c="dimmed">
            2. E envia o token obtido em cada requisição ao servidor MCP
          </Text>
          {line('Authorization: Bearer <token obtido>', 'oauth-preview-bearer')}
        </Stack>
        <Text size="xs" c="dimmed" data-testid="oauth-preview-note">
          {sendResource
            ? 'O parâmetro resource é a Url do servidor MCP, sem a query.'
            : 'O parâmetro resource não é enviado.'}{' '}
          O token não é digitado nem gravado no banco. Na execução dos agentes ele fica em memória:
          é renovado antes de vencer quando o servidor de autorização informa a validade, e trocado
          quando o servidor MCP o recusa. Cada teste de conexão pede um token novo.
        </Text>
      </Stack>
    </Box>
  );
}
