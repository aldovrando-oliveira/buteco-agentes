import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import { renderPlain } from '../test/fixtures';
import type { HttpToolOperationTestOutcome, HttpToolOperationTestResult } from '../types/httpToolOperation';
import { OperationTestResult, UNKNOWN_OUTCOME } from './OperationTestResult';

const result = (overrides: Partial<HttpToolOperationTestResult>): HttpToolOperationTestResult => ({
  outcome: 'Delivered',
  request: { method: 'GET', url: 'https://pedidos.exemplo.test/api/pedidos/42?api_key=********', headers: [], body: null },
  response: {
    status: 200,
    durationMs: 12,
    contentType: 'application/json',
    sizeBytes: 15,
    sizeIsPartial: false,
    body: '{"ok": true}',
    bodyTruncated: false,
    bodyIsBinary: false,
  },
  modelText: 'HTTP 200\n{"ok": true}',
  problems: [],
  message: null,
  ...overrides,
});

// A tabela da spec (http-tool-operation-ui, "Resultado do teste"), escrita aqui de novo: o teste reprova se o
// componente trocar um título ou uma nota, ou der a um desfecho a nota de outro.
const TABLE: [HttpToolOperationTestOutcome, string, string][] = [
  ['Delivered', 'Entregue ao modelo', 'O modelo recebe o status e o corpo da resposta.'],
  ['DeliveredTruncated', 'Entregue, com corte', 'A resposta passou do limite: o modelo recebe o começo do corpo e o aviso de corte.'],
  ['NotJson', 'Resposta não é JSON', 'Você vê o corpo; o modelo recebe só um texto fixo com o status, sem o corpo.'],
  ['Redirect', 'Redirecionamento não seguido', 'A plataforma não segue redirecionamento. Você vê a resposta; o modelo recebe só um texto fixo.'],
  ['ServerError', 'Erro do servidor da API', 'Você vê o corpo; o modelo recebe só o texto fixo de erro com o status, sem o corpo.'],
  ['InvalidArguments', 'Argumentos inválidos', 'Nenhuma requisição foi feita. O modelo recebe a lista dos problemas.'],
  ['DestinationBlocked', 'Destino recusado', 'A URL base salva aponta para um endereço que esta instalação não acessa. Nenhuma requisição saiu; o modelo recebe só um texto fixo.'],
  ['AuthenticationFailed', 'Falha de autenticação', 'O token OAuth não foi obtido, e nada foi enviado à API, ou a API recusou o token (401 ou 403). O modelo recebe só um texto fixo.'],
  ['NetworkFailure', 'Falha de rede', 'A API não respondeu. O modelo recebe só um texto fixo.'],
  ['Timeout', 'Prazo esgotado', 'A chamada passou do timeout efetivo. O modelo recebe só um texto fixo.'],
  ['SavedConfigurationInvalid', 'Configuração salva inutilizável', 'A Ferramenta salva não pode ser usada. Na execução, as funções dela saem do agente, e o modelo não recebe nada.'],
];

describe('OperationTestResult', () => {
  it.each(TABLE)('%s com o título e a nota da tabela, e nenhum de outro', (outcome, title, note) => {
    renderPlain(<OperationTestResult result={result({ outcome })} />);

    expect(screen.getByText(title)).toBeInTheDocument();
    expect(screen.getByTestId('operation-test-note')).toHaveTextContent(note);
    for (const [other, otherTitle] of TABLE) {
      if (other !== outcome) expect(screen.queryByText(otherTitle)).not.toBeInTheDocument();
    }
  });

  // GUARDA G124: reprova com o desconhecido recebendo a nota de outro desfecho.
  it('desfecho desconhecido: o texto neutro e o valor, sem nota da tabela', () => {
    renderPlain(<OperationTestResult result={result({ outcome: 'PartiallyDelivered' })} />);

    expect(screen.getByText(UNKNOWN_OUTCOME)).toBeInTheDocument();
    expect(screen.getByTestId('operation-test-outcome')).toHaveTextContent('PartiallyDelivered');
    expect(screen.queryByTestId('operation-test-note')).not.toBeInTheDocument();
    for (const [, title, note] of TABLE) {
      expect(screen.queryByText(title)).not.toBeInTheDocument();
      expect(document.body.textContent).not.toContain(note);
    }
  });

  it('5xx com corpo: o operador vê o corpo, e o modelo, o texto fixo', () => {
    renderPlain(
      <OperationTestResult
        result={result({
          outcome: 'ServerError',
          response: { ...result({}).response!, status: 500, body: '{"erro": "interno"}' },
          modelText: 'HTTP 500. A API respondeu com erro; a resposta não foi entregue.',
        })}
      />,
    );

    expect(screen.getByText('Erro do servidor da API')).toBeInTheDocument();
    expect(screen.getByText(/HTTP 500/, { selector: 'p' })).toBeInTheDocument();
    expect(screen.getByTestId('operation-test-response-body')).toHaveTextContent('{"erro": "interno"}');
    expect(screen.getByTestId('operation-test-model-text')).toHaveTextContent(
      'HTTP 500. A API respondeu com erro; a resposta não foi entregue.',
    );
  });

  it('argumento inválido: nenhuma requisição enviada e os problemas', () => {
    renderPlain(
      <OperationTestResult
        result={result({
          outcome: 'InvalidArguments',
          request: null,
          response: null,
          problems: [{ path: 'body.nome', rule: 'no máximo 10 caracteres' }],
        })}
      />,
    );

    expect(screen.getByText('Nenhuma requisição enviada')).toBeInTheDocument();
    expect(screen.getByTestId('operation-test-problems')).toHaveTextContent('body.nome');
    expect(screen.queryByTestId('operation-test-request')).not.toBeInTheDocument();
  });

  it('corpo binário, cortado e tamanho parcial', () => {
    renderPlain(
      <OperationTestResult
        result={result({
          response: { ...result({}).response!, body: null, bodyIsBinary: true, sizeIsPartial: true, bodyTruncated: true },
        })}
      />,
    );

    expect(screen.getByText('Corpo binário: não exibido.')).toBeInTheDocument();
    expect(screen.getByText(/\(parcial\)/)).toBeInTheDocument();
    expect(screen.getByText('Corpo cortado: só o começo é exibido.')).toBeInTheDocument();
  });

  it('modelText nulo, a message e que não fica guardado', () => {
    renderPlain(
      <OperationTestResult
        result={result({
          outcome: 'SavedConfigurationInvalid',
          request: null,
          response: null,
          modelText: null,
          message: 'A credencial salva não pôde ser decifrada.',
        })}
      />,
    );

    expect(screen.getByText('Nada volta ao modelo neste caso.')).toBeInTheDocument();
    expect(screen.getByTestId('operation-test-message')).toHaveTextContent('A credencial salva não pôde ser decifrada.');
    expect(screen.getByText('Resultado de teste: não fica guardado.')).toBeInTheDocument();
  });

  it('a requisição enviada como a API manda, com os segredos já mascarados', () => {
    renderPlain(
      <OperationTestResult
        result={result({
          request: {
            method: 'POST',
            url: 'https://pedidos.exemplo.test/api/pedidos',
            headers: [{ name: 'Authorization', value: 'Bearer ********' }],
            body: '{"10":1,"a":2}',
          },
        })}
      />,
    );

    const request = screen.getByTestId('operation-test-request');
    expect(request).toHaveTextContent('POST https://pedidos.exemplo.test/api/pedidos');
    expect(request).toHaveTextContent('Bearer ********');
    expect(request).toHaveTextContent('{"10":1,"a":2}');
  });
});
