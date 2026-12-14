import { describe, expect, it } from 'vitest';
import { screen } from '@testing-library/react';
import { renderPlain } from '../test/fixtures';
import { TokenTestResultAlert } from './TokenTestResultAlert';

const ORIENTACOES: [string, string][] = [
  ['TokenEndpointBlocked', 'URL de token bloqueada'],
  ['TokenEndpointUnavailable', 'Endpoint de token indisponível'],
  ['OAuthClientRejected', 'Cliente recusado'],
  ['TokenRequestRejected', 'Pedido de token recusado pelo servidor de autorização'],
  ['TokenResponseInvalid', 'Resposta de token inválida'],
  ['CredentialDecryptionFailed', 'Não foi possível decifrar a credencial'],
  ['Unknown', 'Falha desconhecida ao conectar ao servidor MCP.'],
];

describe('TokenTestResultAlert', () => {
  it('sucesso: token obtido, sem falar de conexão com a API', () => {
    renderPlain(<TokenTestResultAlert result={{ success: true, failureReason: null, message: null }} />);

    expect(screen.getByText('Token obtido')).toBeInTheDocument();
    expect(
      screen.getByText(
        'O servidor de autorização emitiu um token. Nenhuma requisição foi feita à API da Ferramenta.',
      ),
    ).toBeInTheDocument();
    expect(screen.queryByText('Conexão bem-sucedida')).not.toBeInTheDocument();
  });

  it.each(ORIENTACOES)('%s tem a sua orientação, e nenhuma outra', (reason, trecho) => {
    renderPlain(
      <TokenTestResultAlert result={{ success: false, failureReason: reason, message: 'da API' }} />,
    );

    expect(screen.getByText('Falha ao obter o token')).toBeInTheDocument();
    expect(screen.getByTestId('token-test-failure-reason')).toHaveTextContent(reason);
    expect(screen.getByText(trecho, { exact: false })).toBeInTheDocument();
    expect(screen.getByText('da API')).toBeInTheDocument();
    for (const [, outro] of ORIENTACOES.filter(([r]) => r !== reason)) {
      expect(screen.queryByText(outro, { exact: false })).not.toBeInTheDocument();
    }
  });

  // GUARDA G105: reprova com o motivo desconhecido recebendo a orientação de outro.
  it('motivo desconhecido: o texto neutro, o rótulo e a mensagem', () => {
    renderPlain(
      <TokenTestResultAlert
        result={{ success: false, failureReason: 'AccessTokenRejected', message: 'da API' }}
      />,
    );

    expect(screen.getByText('Não foi possível obter o token.')).toBeInTheDocument();
    expect(screen.getByTestId('token-test-failure-reason')).toHaveTextContent('AccessTokenRejected');
    for (const [, trecho] of ORIENTACOES) {
      expect(screen.queryByText(trecho, { exact: false })).not.toBeInTheDocument();
    }
  });

  it('diz que o resultado não é guardado', () => {
    renderPlain(<TokenTestResultAlert result={{ success: true, failureReason: null, message: null }} />);
    expect(screen.getByText(/resultado não é persistido/)).toBeInTheDocument();
  });
});
