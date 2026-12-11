import { Alert, Code, Group, ScrollArea, Stack, Table, Text } from '@mantine/core';
import { SectionLabel } from '../../../components/data/SectionLabel';
import type { HttpToolOperationTestOutcome, HttpToolOperationTestResult } from '../types/httpToolOperation';

// Os desfechos do "Testar" da operação, numa lista própria (change telas-da-operacao, D10), com os textos aprovados
// pelo dono na proposta e conferidos contra o HttpToolOperationTester na tarefa 1.1. O
// HttpToolOperationTestOutcomeWireAgreementTests do apps/api lê as chaves deste Record e reprova se elas divergirem
// do enum HttpToolOperationTestOutcome.
const outcomeTexts: Record<HttpToolOperationTestOutcome, { title: string; note: string; ok: boolean }> = {
  Delivered: {
    title: 'Entregue ao modelo',
    note: 'O modelo recebe o status e o corpo da resposta.',
    ok: true,
  },
  DeliveredTruncated: {
    title: 'Entregue, com corte',
    note: 'A resposta passou do limite: o modelo recebe o começo do corpo e o aviso de corte.',
    ok: true,
  },
  NotJson: {
    title: 'Resposta não é JSON',
    note: 'Você vê o corpo; o modelo recebe só um texto fixo com o status, sem o corpo.',
    ok: false,
  },
  Redirect: {
    title: 'Redirecionamento não seguido',
    note: 'A plataforma não segue redirecionamento. Você vê a resposta; o modelo recebe só um texto fixo.',
    ok: false,
  },
  ServerError: {
    title: 'Erro do servidor da API',
    note: 'Você vê o corpo; o modelo recebe só o texto fixo de erro com o status, sem o corpo.',
    ok: false,
  },
  InvalidArguments: {
    title: 'Argumentos inválidos',
    note: 'Nenhuma requisição foi feita. O modelo recebe a lista dos problemas.',
    ok: false,
  },
  DestinationBlocked: {
    title: 'Destino recusado',
    note: 'A URL base salva aponta para um endereço que esta instalação não acessa. Nenhuma requisição saiu; o modelo recebe só um texto fixo.',
    ok: false,
  },
  AuthenticationFailed: {
    title: 'Falha de autenticação',
    note: 'O token OAuth não foi obtido, e nada foi enviado à API, ou a API recusou o token (401 ou 403). O modelo recebe só um texto fixo.',
    ok: false,
  },
  NetworkFailure: {
    title: 'Falha de rede',
    note: 'A API não respondeu. O modelo recebe só um texto fixo.',
    ok: false,
  },
  Timeout: {
    title: 'Prazo esgotado',
    note: 'A chamada passou do timeout efetivo. O modelo recebe só um texto fixo.',
    ok: false,
  },
  SavedConfigurationInvalid: {
    title: 'Configuração salva inutilizável',
    note: 'A Ferramenta salva não pode ser usada. Na execução, as funções dela saem do agente, e o modelo não recebe nada.',
    ok: false,
  },
};

export const UNKNOWN_OUTCOME = 'Desfecho não reconhecido por esta tela.';

// O desfecho que esta tela não conhece (o valor vem da rede): o texto neutro, nunca a nota de outro.
function textsOf(outcome: string) {
  return Object.prototype.hasOwnProperty.call(outcomeTexts, outcome)
    ? outcomeTexts[outcome as HttpToolOperationTestOutcome]
    : undefined;
}

const bytes = (size: number) => `${size.toLocaleString('pt-BR')} bytes`;

export function OperationTestResult({ result }: { result: HttpToolOperationTestResult }) {
  const texts = textsOf(result.outcome);
  const { request, response } = result;

  return (
    <Stack gap="sm" data-testid="operation-test-result">
      <Alert
        color={texts ? (texts.ok ? 'green' : 'red') : 'gray'}
        title={texts?.title ?? UNKNOWN_OUTCOME}
        data-testid="operation-test-status"
      >
        <Stack gap={4}>
          <Group gap="xs">
            <Code data-testid="operation-test-outcome">{result.outcome}</Code>
            {response ? (
              <Text size="sm">
                HTTP {response.status} · {response.durationMs} ms
              </Text>
            ) : (
              request === null && <Text size="sm">Nenhuma requisição enviada</Text>
            )}
          </Group>
          {texts && (
            <Text size="sm" data-testid="operation-test-note">
              {texts.note}
            </Text>
          )}
          {result.message && (
            <Text size="sm" data-testid="operation-test-message">
              {result.message}
            </Text>
          )}
          <Text size="xs" c="dimmed">
            Resultado de teste: não fica guardado.
          </Text>
        </Stack>
      </Alert>

      {result.problems.length > 0 && (
        <Stack gap={2} data-testid="operation-test-problems">
          <SectionLabel>Problemas nos argumentos</SectionLabel>
          {result.problems.map((problem, index) => (
            <Text key={index} size="sm">
              <Code>{problem.path}</Code> {problem.rule}
            </Text>
          ))}
        </Stack>
      )}

      {request && (
        <Stack gap={4} data-testid="operation-test-request">
          <SectionLabel>Requisição enviada</SectionLabel>
          <Text size="sm" ff="monospace" style={{ wordBreak: 'break-all' }}>
            {request.method} {request.url}
          </Text>
          {request.headers.length > 0 && (
            <Table withRowBorders={false} verticalSpacing={2}>
              <Table.Tbody>
                {request.headers.map((header, index) => (
                  <Table.Tr key={index}>
                    <Table.Td>
                      <Text size="sm" ff="monospace">
                        {header.name}
                      </Text>
                    </Table.Td>
                    <Table.Td>
                      <Text size="sm" ff="monospace" style={{ wordBreak: 'break-all' }}>
                        {header.value}
                      </Text>
                    </Table.Td>
                  </Table.Tr>
                ))}
              </Table.Tbody>
            </Table>
          )}
          {request.body !== null && <Code block>{request.body}</Code>}
        </Stack>
      )}

      {response && (
        <Stack gap={4} data-testid="operation-test-response">
          <SectionLabel>Resposta da API</SectionLabel>
          <Text size="sm">
            {response.status} · {response.durationMs} ms · {response.contentType ?? 'sem tipo'} ·{' '}
            {bytes(response.sizeBytes)}
            {response.sizeIsPartial ? ' (parcial)' : ''}
          </Text>
          {response.bodyIsBinary ? (
            <Text size="sm" c="dimmed">
              Corpo binário: não exibido.
            </Text>
          ) : (
            response.body !== null && (
              <ScrollArea.Autosize mah={240}>
                <Code block data-testid="operation-test-response-body">
                  {response.body}
                </Code>
              </ScrollArea.Autosize>
            )
          )}
          {response.bodyTruncated && (
            <Text size="xs" c="dimmed">
              Corpo cortado: só o começo é exibido.
            </Text>
          )}
        </Stack>
      )}

      <Stack gap={4} data-testid="operation-test-model-text">
        <SectionLabel>O que volta para o modelo</SectionLabel>
        {result.modelText === null ? (
          <Text size="sm" c="dimmed">
            Nada volta ao modelo neste caso.
          </Text>
        ) : (
          <ScrollArea.Autosize mah={240}>
            <Code block>{result.modelText}</Code>
          </ScrollArea.Autosize>
        )}
      </Stack>
    </Stack>
  );
}
