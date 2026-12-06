import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { MantineProvider } from '@mantine/core';
import { theme } from '../../../theme';
import { ConnectionTestResultAlert, type ConnectionTestResult } from './ConnectionTestResultAlert';

function renderAlert(result: ConnectionTestResult | undefined) {
  return render(
    <MantineProvider theme={theme}>
      <ConnectionTestResultAlert result={result} />
    </MantineProvider>,
  );
}

describe('ConnectionTestResultAlert', () => {
  it('não renderiza nada quando não há resultado', () => {
    renderAlert(undefined);

    expect(screen.queryByTestId('connection-test-result')).not.toBeInTheDocument();
  });

  it('exibe uma indicação de sucesso, sem afirmar quantidade de tools', () => {
    renderAlert({ success: true, failureReason: null, message: null });

    expect(screen.getByText('Conexão bem-sucedida')).toBeInTheDocument();
    expect(screen.getByText('A conexão com o servidor MCP foi estabelecida.')).toBeInTheDocument();
    expect(screen.queryByText(/tools disponíveis/i)).not.toBeInTheDocument();
  });

  it('explica host inalcançável indicando o que verificar', () => {
    renderAlert({ success: false, failureReason: 'HostUnreachable', message: null });

    expect(screen.getByText(/Host inalcançável/)).toBeInTheDocument();
    expect(screen.getByText(/Verifique o endereço e se o servidor está no ar/)).toBeInTheDocument();
    expect(screen.getByTestId('connection-test-failure-reason')).toHaveTextContent(
      'HostUnreachable',
    );
  });

  it('explica credencial rejeitada indicando gerar um novo token', () => {
    renderAlert({ success: false, failureReason: 'CredentialRejected', message: null });

    expect(screen.getByText(/Credencial rejeitada/)).toBeInTheDocument();
    expect(screen.getByText(/Gere um novo token/)).toBeInTheDocument();
  });

  it('explica falha ao decifrar a credencial indicando a mudança da chave do ambiente', () => {
    renderAlert({ success: false, failureReason: 'CredentialDecryptionFailed', message: null });

    expect(screen.getByText(/chave de criptografia do ambiente mudou/)).toBeInTheDocument();
    expect(screen.getByText(/Salve a credencial novamente/)).toBeInTheDocument();
  });

  // #167 (change mcp-credencial-valor-validado, D5): a credencial salva que reprova na
  // reconferência. A asserção que protege a convenção 13 é a NEGATIVA: a orientação não é a da
  // credencial recusada pelo servidor nem a da chave de criptografia trocada.
  it('explica a credencial salva com caractere não permitido, sem a orientação de recusa ou de chave', () => {
    renderAlert({ success: false, failureReason: 'SavedCredentialInvalid', message: null });

    expect(
      screen.getByText(
        'A credencial salva contém caracteres não permitidos. Edite o servidor e informe a credencial de novo.',
      ),
    ).toBeInTheDocument();
    expect(screen.getByText('SavedCredentialInvalid')).toBeInTheDocument();
    expect(screen.queryByText(/Credencial rejeitada/)).not.toBeInTheDocument();
    expect(screen.queryByText(/chave de criptografia/)).not.toBeInTheDocument();
  });

  it('explica a falha desconhecida', () => {
    renderAlert({ success: false, failureReason: 'Unknown', message: null });

    expect(screen.getByText('Falha desconhecida ao conectar ao servidor MCP.')).toBeInTheDocument();
  });

  it('exibe uma explicação genérica quando a falha não traz motivo', () => {
    renderAlert({ success: false, failureReason: null, message: null });

    expect(screen.getByText('Não foi possível conectar ao servidor MCP.')).toBeInTheDocument();
    expect(screen.queryByTestId('connection-test-failure-reason')).not.toBeInTheDocument();
  });

  it('exibe a mensagem da API como detalhe secundário, sem substituir a explicação', () => {
    renderAlert({
      success: false,
      failureReason: 'HostUnreachable',
      message: 'Não foi possível conectar ao servidor MCP: Connection refused.',
    });

    expect(screen.getByTestId('connection-test-api-message')).toHaveTextContent(
      'Connection refused',
    );
    expect(screen.getByText(/Host inalcançável/)).toBeInTheDocument();
  });

  it('indica quando o teste foi feito e que o resultado não é persistido', () => {
    renderAlert({
      success: true,
      failureReason: null,
      message: null,
      testedAt: new Date('2026-09-05T14:30:00'),
    });

    expect(screen.getByText(/testado às/)).toBeInTheDocument();
    expect(screen.getByText(/resultado não é persistido/)).toBeInTheDocument();
  });

  it('indica não persistência também em falha', () => {
    renderAlert({ success: false, failureReason: 'Unknown', message: null });

    expect(screen.getByText(/resultado não é persistido/)).toBeInTheDocument();
  });

  // Os três motivos da política de destino (change mcp-destino-das-requisicoes, D9), com
  // os textos do protótipo aprovado e a mensagem fixa da API como detalhe secundário.
  it.each([
    [
      'DestinationBlocked',
      'Destino bloqueado — a Url aponta para um endereço que esta instalação não acessa. Use o endereço do servidor MCP que a plataforma pode alcançar.',
      'O destino do servidor MCP não é permitido nesta instalação. Nenhuma requisição foi feita.',
    ],
    [
      'RedirectRefused',
      'Redirecionamento recusado — o servidor respondeu com um redirecionamento, que não é seguido. Cadastre a URL final do servidor MCP.',
      'O servidor MCP respondeu com HTTP 307, um redirecionamento, que não é seguido. Cadastre a URL final do servidor.',
    ],
    [
      'UnexpectedResponse',
      'Resposta inesperada — a Url respondeu, mas não aceitou a conexão MCP. Confira se ela é o endpoint MCP do servidor.',
      'O servidor MCP respondeu com HTTP 500.',
    ],
  ] as const)(
    'explica %s com a orientação aprovada e a mensagem da API',
    (reason, explanation, message) => {
      renderAlert({ success: false, failureReason: reason, message });

      expect(screen.getByText(explanation)).toBeInTheDocument();
      expect(screen.getByTestId('connection-test-failure-reason')).toHaveTextContent(reason);
      expect(screen.getByTestId('connection-test-api-message')).toHaveTextContent(message);
    },
  );
});

// Tipo OAuthClientCredentials (change telas-mcp-oauth-client-credentials, G2, G3 e G13). Os
// textos vêm do quadro `Testes` do protótipo aprovado 1796015944-5763, escritos aqui, e as
// mensagens são exemplos no formato real da API (McpOAuthTokenClient.cs em apps/api).
describe('ConnectionTestResultAlert com OAuth client credentials', () => {
  function renderWith(
    result: ConnectionTestResult,
    authType?: 'None' | 'BearerToken' | 'CustomHeader' | 'OAuthClientCredentials',
  ) {
    return render(
      <MantineProvider theme={theme}>
        <ConnectionTestResultAlert result={result} authType={authType} />
      </MantineProvider>,
    );
  }

  const cases: [string, string, string][] = [
    [
      'TokenEndpointBlocked',
      'URL de token bloqueada — a URL de token aponta para um endereço que esta instalação não acessa. Use o endereço do servidor de autorização que a plataforma pode alcançar.',
      'O destino da URL de token não é permitido nesta instalação. Nenhuma requisição foi feita.',
    ],
    [
      'TokenEndpointUnavailable',
      'Endpoint de token indisponível: a URL de token não respondeu ou respondeu com erro do servidor. Verifique o endereço e se o servidor de autorização está no ar.',
      'Não foi possível obter o token em auth.exemplo.com: HTTP 429. Nenhuma requisição foi feita ao servidor MCP.',
    ],
    [
      'OAuthClientRejected',
      'Cliente recusado: o servidor de autorização não aceitou o client id e o secret. Confira os dois e a forma de autenticação do cliente.',
      'O servidor de autorização auth.exemplo.com recusou o cliente (401, invalid_client). Nenhuma requisição foi feita ao servidor MCP.',
    ],
    [
      'TokenRequestRejected',
      'Pedido de token recusado pelo servidor de autorização. Confira o escopo, a audiência e o envio do parâmetro resource.',
      'O servidor de autorização auth.exemplo.com recusou o pedido de token (400, invalid_target). Se o servidor de autorização não aceita o parâmetro resource, desligue o envio dele. Nenhuma requisição foi feita ao servidor MCP.',
    ],
    [
      'TokenResponseInvalid',
      'Resposta de token inválida: o servidor de autorização respondeu, mas sem um token que a plataforma possa usar. Confira se a URL de token é mesmo o endpoint de token do serviço.',
      'A resposta do endpoint de token auth.exemplo.com não pode ser usada: resposta sem access_token. Nenhuma requisição foi feita ao servidor MCP.',
    ],
    [
      'AccessTokenRejected',
      'Token recusado pelo servidor MCP: o token foi obtido, e o servidor MCP não o aceitou. Confira o escopo, a audiência e se o cliente tem acesso a este servidor.',
      'O servidor MCP recusou o token obtido (HTTP 401).',
    ],
  ];

  it.each(cases)(
    '%s: orientação do protótipo e a mensagem da API como detalhe',
    (reason, text, message) => {
      renderWith(
        {
          success: false,
          failureReason: reason as ConnectionTestResult['failureReason'],
          message,
        },
        'OAuthClientCredentials',
      );

      expect(screen.getByText('Falha na conexão')).toBeInTheDocument();
      expect(screen.getByTestId('connection-test-failure-reason')).toHaveTextContent(reason);
      expect(screen.getByText(text)).toBeInTheDocument();
      expect(screen.getByTestId('connection-test-api-message')).toHaveTextContent(message);
      for (const [other, otherText] of cases) {
        if (other !== reason) expect(screen.queryByText(otherText)).not.toBeInTheDocument();
      }
    },
  );

  it('motivo que a tela não conhece recebe a explicação neutra, o código cru e a mensagem', () => {
    renderWith(
      {
        success: false,
        failureReason: 'MotivoFuturo' as unknown as ConnectionTestResult['failureReason'],
        message: 'Mensagem da API.',
      },
      'OAuthClientCredentials',
    );

    expect(screen.getByText('Não foi possível conectar ao servidor MCP.')).toBeInTheDocument();
    expect(screen.getByTestId('connection-test-failure-reason')).toHaveTextContent('MotivoFuturo');
    expect(screen.getByTestId('connection-test-api-message')).toHaveTextContent('Mensagem da API.');
    for (const [, otherText] of cases) {
      expect(screen.queryByText(otherText)).not.toBeInTheDocument();
    }
    expect(screen.queryByText(/Host inalcançável/)).not.toBeInTheDocument();
  });

  it('sucesso do OAuth diz que o token foi obtido', () => {
    renderWith({ success: true, failureReason: null, message: null }, 'OAuthClientCredentials');

    expect(screen.getByText('Conexão bem-sucedida')).toBeInTheDocument();
    expect(
      screen.getByText('O token foi obtido e a conexão com o servidor MCP foi estabelecida.'),
    ).toBeInTheDocument();
  });

  it('sucesso dos outros tipos não fala de token', () => {
    renderWith({ success: true, failureReason: null, message: null }, 'BearerToken');

    expect(screen.getByText('A conexão com o servidor MCP foi estabelecida.')).toBeInTheDocument();
    expect(screen.queryByText(/O token foi obtido/)).not.toBeInTheDocument();
  });
});
