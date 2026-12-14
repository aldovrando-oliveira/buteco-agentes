import { Box, Stack, Text } from '@mantine/core';
import { resourceLikeApi } from './oauthResource';
import type { OAuthClientAuthMethod, OutboundAuthTexts } from './types';

export interface OAuthTokenFlowBoxProps {
  url: string;
  tokenUrl: string;
  clientId: string;
  scope: string;
  audience: string;
  clientAuthMethod: OAuthClientAuthMethod;
  sendResource: boolean;
  // O passo 2, as notas e o marcador do resource, do consumidor (D1 da change telas-catalogo-de-ferramentas).
  texts: OutboundAuthTexts['tokenFlow'];
}

const MASK = '••••••••';

// A caixa "como o token é obtido e enviado" do tipo OAuth, comum ao servidor MCP e à Ferramenta (saiu de
// features/mcp-servers na change telas-catalogo-de-ferramentas, D1; o MCP a usa pelo OAuthTokenFlowPreview,
// com os textos dele). Origem (protótipo aprovado 1796015944-5763,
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
export function OAuthTokenFlowBox({
  url,
  tokenUrl,
  clientId,
  scope,
  audience,
  clientAuthMethod,
  sendResource,
  texts,
}: OAuthTokenFlowBoxProps) {
  const body =
    'grant_type=client_credentials' +
    (clientAuthMethod === 'ClientSecretPost'
      ? `&client_id=${clientId.trim() || '<client id>'}&client_secret=${MASK}`
      : '') +
    (scope.trim() ? `&scope=${scope.trim().split(/\s+/).join('+')}` : '') +
    (audience.trim() ? `&audience=${audience.trim()}` : '') +
    (sendResource ? `&resource=${resourceLikeApi(url) ?? texts.resourceMarker}` : '');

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
            {texts.sendStep}
          </Text>
          {line('Authorization: Bearer <token obtido>', 'oauth-preview-bearer')}
        </Stack>
        <Text size="xs" c="dimmed" data-testid="oauth-preview-note">
          {sendResource ? texts.resourceNote : 'O parâmetro resource não é enviado.'}{' '}
          {texts.renewalNote}
        </Text>
      </Stack>
    </Box>
  );
}
