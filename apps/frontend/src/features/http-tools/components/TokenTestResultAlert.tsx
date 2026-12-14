import { Alert, Code, Group, Stack, Text } from '@mantine/core';
import type { HttpToolTokenTestFailureReason } from '../types/httpTool';

export interface TokenTestResult {
  success: boolean;
  failureReason?: string | null;
  message: string | null;
  // Momento do teste, só em memória: a API não guarda resultado de teste.
  testedAt?: Date;
}

// As orientações dos motivos do teste de token da Ferramenta, numa lista própria, sem ler a do servidor MCP
// (change telas-catalogo-de-ferramentas, D5). O HttpToolFailureReasonWireAgreementTests do apps/api lê as
// chaves deste Record e reprova se elas divergirem do enum HttpToolTokenTestFailureReason.
//
// Os cinco de token são os textos do protótipo aprovado do MCP (1796015944-5763), que falam só do servidor de
// autorização. CredentialDecryptionFailed e Unknown são os textos que a tela do MCP usa para os mesmos motivos,
// por decisão do dono na aprovação da proposta (10/12/2026).
const failureExplanations: Record<HttpToolTokenTestFailureReason, string> = {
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
  CredentialDecryptionFailed:
    'Não foi possível decifrar a credencial — a chave de criptografia do ambiente mudou desde que ela foi salva. Salve a credencial novamente.',
  Unknown: 'Falha desconhecida ao conectar ao servidor MCP.',
};

// O resultado sem motivo, e o de um motivo que esta tela não conhece (o valor vem da rede): nunca a
// orientação de outro motivo (convenção 13).
const NEUTRAL_FAILURE = 'Não foi possível obter o token.';

function explanationOf(reason: string | null | undefined): string {
  if (!reason) return NEUTRAL_FAILURE;
  return Object.prototype.hasOwnProperty.call(failureExplanations, reason)
    ? failureExplanations[reason as HttpToolTokenTestFailureReason]
    : NEUTRAL_FAILURE;
}

// O teste de token só pede o token: nenhuma requisição vai à URL base (spec http-tool-catalog, "Teste de
// token OAuth da Ferramenta"). Por isso o sucesso não fala de conexão com a API.
export function TokenTestResultAlert({ result }: { result: TokenTestResult | undefined }) {
  if (!result) {
    return null;
  }

  const testedAtLabel = result.testedAt
    ? `testado às ${result.testedAt.toLocaleTimeString('pt-BR')}`
    : 'testado agora';

  return (
    <Alert
      color={result.success ? 'green' : 'red'}
      title={result.success ? 'Token obtido' : 'Falha ao obter o token'}
      data-testid="token-test-result"
    >
      <Stack gap={6}>
        <Group gap="xs" wrap="nowrap" align="flex-start">
          {!result.success && result.failureReason && (
            <Code data-testid="token-test-failure-reason">{result.failureReason}</Code>
          )}
          <Text size="sm">
            {result.success
              ? 'O servidor de autorização emitiu um token. Nenhuma requisição foi feita à API da Ferramenta.'
              : explanationOf(result.failureReason)}
          </Text>
        </Group>

        {!result.success && result.message && (
          <Text size="xs" c="dimmed" data-testid="token-test-api-message">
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
