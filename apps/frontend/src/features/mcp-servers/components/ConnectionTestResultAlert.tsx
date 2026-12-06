import { Alert, Code, Group, Stack, Text } from '@mantine/core';
import type { McpConnectionTestFailureReason, McpServerAuthType } from '../types/mcpServer';

export interface ConnectionTestResult {
  success: boolean;
  failureReason?: McpConnectionTestFailureReason | null;
  message: string | null;
  // Momento em que o teste foi executado, mantido apenas em memória: a API
  // não persiste resultado de teste, e a interface diz isso para que
  // ninguém leia a informação como histórico ou monitoramento.
  testedAt?: Date;
}

interface ConnectionTestResultAlertProps {
  result: ConnectionTestResult | undefined;
  // Tipo de autenticação do que foi testado: com OAuthClientCredentials, o sucesso diz que o token
  // foi obtido (change telas-mcp-oauth-client-credentials, D8). Sem o tipo, o texto de sempre.
  authType?: McpServerAuthType;
}

// A API devolve `failureReason` estruturado e uma `message` que concatena
// texto de exceção. A orientação vem daqui, em linguagem do operador; a
// mensagem da API fica como detalhe secundário, porque distinguir falha de
// DNS de recusa de conexão costuma ser o que resolve o caso (Decision 3 do
// design.md da change frontend-mcp-servidor-uso-e-diagnostico).
const failureExplanations: Record<McpConnectionTestFailureReason, string> = {
  HostUnreachable:
    'Host inalcançável — a URL não respondeu. Verifique o endereço e se o servidor está no ar.',
  CredentialRejected:
    'Credencial rejeitada — o servidor recusou a credencial enviada. Gere um novo token e salve a credencial novamente.',
  CredentialDecryptionFailed:
    'Não foi possível decifrar a credencial — a chave de criptografia do ambiente mudou desde que ela foi salva. Salve a credencial novamente.',
  Unknown: 'Falha desconhecida ao conectar ao servidor MCP.',
  // Texto do dono (06/12/2026; change mcp-credencial-valor-validado, D5). Causa local, como a de
  // CredentialDecryptionFailed: nada foi enviado ao servidor, e a ação é informar a credencial
  // de novo. Não é a orientação de CredentialRejected, que é recusa do servidor (convenção 13).
  SavedCredentialInvalid:
    'A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo.',
  // Protótipo aprovado da change mcp-destino-das-requisicoes, versão 1795996961-3745.
  DestinationBlocked:
    'Destino bloqueado — a Url aponta para um endereço que esta instalação não acessa. Use o endereço do servidor MCP que a plataforma pode alcançar.',
  RedirectRefused:
    'Redirecionamento recusado — o servidor respondeu com um redirecionamento, que não é seguido. Cadastre a URL final do servidor MCP.',
  UnexpectedResponse:
    'Resposta inesperada — a Url respondeu, mas não aceitou a conexão MCP. Confira se ela é o endpoint MCP do servidor.',
  // Os seis do tipo OAuth, do quadro `Testes` do protótipo aprovado 1796015944-5763 (change
  // telas-mcp-oauth-client-credentials, T4 a T9). A linha de detalhe é a `message` da API.
  TokenEndpointBlocked:
    'URL de token bloqueada — a URL de token aponta para um endereço que esta instalação não acessa. Use o endereço do servidor de autorização que a plataforma pode alcançar.',
  TokenEndpointUnavailable:
    'Endpoint de token indisponível: a URL de token não respondeu ou respondeu com erro do servidor. Verifique o endereço e se o servidor de autorização está no ar.',
  OAuthClientRejected:
    'Cliente recusado: o servidor de autorização não aceitou o client id e o secret. Confira os dois e a forma de autenticação do cliente.',
  TokenRequestRejected:
    'Pedido de token recusado pelo servidor de autorização. Confira o escopo, a audiência e o envio do parâmetro resource.',
  TokenResponseInvalid:
    'Resposta de token inválida: o servidor de autorização respondeu, mas sem um token que a plataforma possa usar. Confira se a URL de token é mesmo o endpoint de token do serviço.',
  AccessTokenRejected:
    'Token recusado pelo servidor MCP: o token foi obtido, e o servidor MCP não o aceitou. Confira o escopo, a audiência e se o cliente tem acesso a este servidor.',
};

// O texto do resultado sem motivo. Vale também para um motivo que esta tela não conhece (uma API
// à frente do frontend): o `Record` exaustivo só protege em tempo de compilação, e o valor vem
// da rede. Nunca a orientação de outro motivo (convenção 13; change
// telas-mcp-oauth-client-credentials, D2).
const NEUTRAL_FAILURE = 'Não foi possível conectar ao servidor MCP.';

export function ConnectionTestResultAlert({ result, authType }: ConnectionTestResultAlertProps) {
  if (!result) {
    return null;
  }

  // Com OAuth, um sucesso só existe depois de o token ter sido obtido (o teste da API pede o token
  // antes de conectar e para na falha dele: McpConnectionTester.cs:108-129 em apps/api).
  const explanation = result.success
    ? authType === 'OAuthClientCredentials'
      ? 'O token foi obtido e a conexão com o servidor MCP foi estabelecida.'
      : 'A conexão com o servidor MCP foi estabelecida.'
    : result.failureReason
      ? (failureExplanations[result.failureReason] ?? NEUTRAL_FAILURE)
      : NEUTRAL_FAILURE;

  const testedAtLabel = result.testedAt
    ? `testado às ${result.testedAt.toLocaleTimeString('pt-BR')}`
    : 'testado agora';

  return (
    <Alert
      color={result.success ? 'green' : 'red'}
      title={result.success ? 'Conexão bem-sucedida' : 'Falha na conexão'}
      data-testid="connection-test-result"
    >
      <Stack gap={6}>
        <Group gap="xs" wrap="nowrap" align="flex-start">
          {!result.success && result.failureReason && (
            <Code data-testid="connection-test-failure-reason">{result.failureReason}</Code>
          )}
          <Text size="sm">{explanation}</Text>
        </Group>

        {!result.success && result.message && (
          <Text size="xs" c="dimmed" data-testid="connection-test-api-message">
            {result.message}
          </Text>
        )}

        <Text size="xs" c="dimmed">
          {testedAtLabel} · resultado não é persistido
        </Text>
      </Stack>
    </Alert>
  );
}
