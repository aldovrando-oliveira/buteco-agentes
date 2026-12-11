import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MantineProvider } from '@mantine/core';
import { useForm } from '@mantine/form';
import { theme } from '../../theme';
import { mcpAuthTexts } from '../../features/mcp-servers/utils/mcpAuthTexts';
import { httpToolAuthTexts } from '../../features/http-tools/utils/httpToolAuthTexts';
import { OutboundAuthFields } from './OutboundAuthFields';
import type { OutboundAuthContext } from './outboundAuthRules';
import type { OutboundAuthTexts, OutboundAuthValues } from './types';

// O bloco compartilhado (change telas-catalogo-de-ferramentas, D1), montado com um formulário mínimo. O
// comportamento do MCP continua provado pelos testes do McpServerForm, que não mudaram; aqui, o que o bloco
// ganhou: os textos de cada consumidor e as duas travas da Ferramenta (D2).
function Harness({
  initial,
  context,
  tokenUrlLockedNote,
  oauthCardDisabledNote,
}: {
  initial: Partial<OutboundAuthValues>;
  context: OutboundAuthContext;
  tokenUrlLockedNote?: string;
  oauthCardDisabledNote?: string;
}) {
  const form = useForm<OutboundAuthValues>({
    initialValues: {
      url: 'https://api.exemplo.test/v1',
      authType: 'None',
      authHeaderName: '',
      credential: '',
      oauthTokenUrl: '',
      oauthClientId: '',
      oauthScope: '',
      oauthAudience: '',
      oauthClientAuthMethod: 'ClientSecretBasic',
      oauthSendResource: context.texts.resourceDefault,
      ...initial,
    },
  });
  return (
    <OutboundAuthFields
      values={form.values}
      getInputProps={(field, options) => form.getInputProps(field, options)}
      onAuthTypeChange={(value) => form.setFieldValue('authType', value)}
      onClientAuthMethodChange={(value) => form.setFieldValue('oauthClientAuthMethod', value)}
      fieldError={() => undefined}
      context={context}
      tokenUrlLockedNote={tokenUrlLockedNote}
      oauthCardDisabledNote={oauthCardDisabledNote}
    />
  );
}

const create = (texts: OutboundAuthTexts): OutboundAuthContext => ({
  isEditing: false,
  keepsCredentialOnDestinationChange: true,
  texts,
});

function renderHarness(props: Parameters<typeof Harness>[0]) {
  return render(
    <MantineProvider theme={theme}>
      <Harness {...props} />
    </MantineProvider>,
  );
}

describe('OutboundAuthFields', () => {
  it('com os textos do MCP, o resource vem ligado e a prévia fala do servidor MCP', () => {
    renderHarness({
      initial: { authType: 'OAuthClientCredentials' },
      context: create(mcpAuthTexts),
    });

    expect(screen.getByLabelText(/Enviar o parâmetro resource/)).toBeChecked();
    expect(
      screen.getByText(
        'Ligado por padrão, como pede a especificação MCP. Desligue se o servidor de autorização recusar o parâmetro.',
      ),
    ).toBeInTheDocument();
    expect(
      screen.getByText('2. E envia o token obtido em cada requisição ao servidor MCP'),
    ).toBeInTheDocument();
  });

  // GUARDA G94: reprova com o resource ligado por padrão para a Ferramenta.
  it('com os textos da Ferramenta, o resource vem desligado e nada fala do servidor MCP', () => {
    renderHarness({
      initial: { authType: 'OAuthClientCredentials' },
      context: create(httpToolAuthTexts),
    });

    expect(screen.getByLabelText(/Enviar o parâmetro resource/)).not.toBeChecked();
    expect(
      screen.getByText(
        'Desligado por padrão: o parâmetro resource é exigência da especificação MCP, não de API REST. Ligue se o servidor de autorização pedir.',
      ),
    ).toBeInTheDocument();
    expect(
      screen.getByText('2. E envia o token obtido em cada requisição à API da Ferramenta'),
    ).toBeInTheDocument();
    expect(screen.getByTestId('oauth-preview-note')).toHaveTextContent(
      'O parâmetro resource não é enviado.',
    );
    expect(screen.getByTestId('oauth-token-flow-preview')).not.toHaveTextContent('servidor MCP');
  });

  it('a prévia da Ferramenta com o resource ligado usa a URL base sem a query', async () => {
    const user = userEvent.setup();
    renderHarness({
      initial: { authType: 'OAuthClientCredentials', url: 'https://api.exemplo.test/v1?x=1' },
      context: create(httpToolAuthTexts),
    });

    await user.click(screen.getByLabelText(/Enviar o parâmetro resource/));

    expect(screen.getByTestId('oauth-preview-body')).toHaveTextContent(
      'resource=https://api.exemplo.test/v1',
    );
    expect(screen.getByTestId('oauth-preview-note')).toHaveTextContent(
      'O parâmetro resource é a URL base, sem a query.',
    );
  });

  it('o cartão OAuth desabilitado, com a nota', () => {
    renderHarness({
      initial: { authType: 'BearerToken' },
      context: create(httpToolAuthTexts),
      oauthCardDisabledNote: 'Entrar no OAuth acrescenta um destino: só o Admin.',
    });

    expect(screen.getByRole('radio', { name: /OAuth \(client credentials\)/ })).toBeDisabled();
    expect(screen.getByRole('radio', { name: /Bearer Token/ })).not.toBeDisabled();
    expect(
      screen.getByText('Entrar no OAuth acrescenta um destino: só o Admin.'),
    ).toBeInTheDocument();
  });

  it('a URL de token travada, com a nota no lugar da descrição', () => {
    renderHarness({
      initial: { authType: 'OAuthClientCredentials', oauthTokenUrl: 'https://auth.test/token' },
      context: create(httpToolAuthTexts),
      tokenUrlLockedNote: 'Só o Admin altera a URL de token.',
    });

    expect(screen.getByLabelText(/URL de token/)).toBeDisabled();
    expect(screen.getByLabelText(/URL de token/)).toHaveValue('https://auth.test/token');
    expect(screen.getByText('Só o Admin altera a URL de token.')).toBeInTheDocument();
  });

  it('Admin com a URL base mudada: o aviso da Ferramenta', () => {
    renderHarness({
      initial: { authType: 'BearerToken', url: 'https://outra.exemplo.test/v1' },
      context: {
        isEditing: true,
        saved: {
          authType: 'BearerToken',
          url: 'https://api.exemplo.test/v1',
          tokenUrl: '',
          clientId: '',
        },
        keepsCredentialOnDestinationChange: true,
        texts: httpToolAuthTexts,
      },
    });

    expect(screen.getByTestId('url-change-kept-warning')).toHaveTextContent(
      'Mudou a URL base. Ao salvar, a credencial salva passa a ser usada na URL nova. Para usar outra credencial, informe-a abaixo.',
    );
  });
});
