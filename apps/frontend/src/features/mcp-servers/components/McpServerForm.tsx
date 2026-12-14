import { useState } from 'react';
import {
  Alert,
  Button,
  Divider,
  Group,
  Paper,
  Stack,
  Text,
  TextInput,
  Textarea,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import { OutboundAuthFields } from '../../../components/outbound-auth/OutboundAuthFields';
import {
  CLIENT_ID_MISSING,
  TOKEN_URL_MISSING,
  authHeaderNameError,
  authPayload,
  credentialError,
  oauthFieldError,
  oauthPayload,
  typeChangedOf,
  type OutboundAuthContext,
} from '../../../components/outbound-auth/outboundAuthRules';
import { ApiError } from '../api/mcpServersApi';
import {
  useTestSavedMcpServerConnectionMutation,
  useTestUnsavedMcpServerConnectionMutation,
} from '../api/useMcpServers';
import { connectionTestMode } from '../utils/connectionTestMode';
import { mcpAuthTexts } from '../utils/mcpAuthTexts';
import { ConnectionTestResultAlert, type ConnectionTestResult } from './ConnectionTestResultAlert';
import type {
  CreateMcpServerInput,
  McpOAuthClientAuthMethod,
  McpServerAuthType,
} from '../types/mcpServer';

interface McpServerFormValues {
  name: string;
  description: string;
  url: string;
  authType: McpServerAuthType;
  // Fica no estado mesmo quando o tipo deixa de ser CustomHeader, para quem
  // passa pelos cartões e volta não perder o que digitou; só não é enviado
  // (design.md da change frontend-mcp-autenticacao-header-customizado, D4).
  authHeaderName: string;
  credential: string;
  // Os seis campos do tipo OAuthClientCredentials, com os NOMES DE FIO da API: a chave de um
  // 400 é o nome do campo da tela, sem mapa (change telas-mcp-oauth-client-credentials, D3).
  // Como o nome do header, ficam no estado quando o tipo muda e só não são enviados.
  oauthTokenUrl: string;
  oauthClientId: string;
  oauthScope: string;
  oauthAudience: string;
  oauthClientAuthMethod: McpOAuthClientAuthMethod;
  oauthSendResource: boolean;
}

type FieldName = keyof McpServerFormValues;

interface McpServerFormProps {
  onSubmit: (values: CreateMcpServerInput) => void;
  onCancel: () => void;
  errors?: Record<string, string>;
  submitting?: boolean;
  // Em edição, `authType` é também o tipo SALVO do servidor, que decide os
  // avisos de troca de tipo e o teste de conexão (D4). Não há prop separada
  // para ele: seria a segunda via do mesmo valor, vindo da mesma resposta.
  // Com OAuth, a URL de token e o client id dos `initialValues` são os salvos.
  initialValues?: CreateMcpServerInput;
  submitLabel?: string;
  mode?: 'create' | 'edit';
  // Necessário para testar a conexão do servidor já salvo, no caso em que
  // a credencial fica em branco durante a edição (Decision 6 do design.md
  // da change frontend-mcp-servidor-uso-e-diagnostico).
  mcpServerId?: string;
  // O papel da sessão permite trocar a URL mantendo a credencial salva: só o Admin
  // (change mcp-url-credencial-por-papel, D4; `permissoes` em auth/roles.ts). Com
  // OAuthClientCredentials, vale também para a URL de token e o client id, que a API trata
  // pela mesma política (change telas-mcp-oauth-client-credentials, D6). A decisão é da
  // API, pelo papel gravado; esta prop só escolhe o que a tela mostra.
  keepsCredentialOnUrlChange?: boolean;
}

interface TestedConnectionConfig {
  url: string;
  authType: McpServerAuthType;
  authHeaderName: string;
  credential: string;
  oauthTokenUrl: string;
  oauthClientId: string;
  oauthScope: string;
  oauthAudience: string;
  oauthClientAuthMethod: McpOAuthClientAuthMethod;
  oauthSendResource: boolean;
}

// O que o último teste devolveu: um resultado de conexão, um 400 da API,
// que não é resultado de conexão nenhuma (D5), ou a barreira local do tipo
// OAuth, antes de qualquer requisição (DP3 da change telas-mcp-oauth-client-credentials).
type TestOutcome =
  | { kind: 'result'; result: ConnectionTestResult }
  | { kind: 'invalid'; unmatchedMessages: string[] }
  | { kind: 'oauth-missing' };

// Campos da tela que podem receber um 400 do teste. Chave fora daqui vai no
// próprio aviso, para não sumir (D5).
const testErrorFields: FieldName[] = [
  'url',
  'authType',
  'authHeaderName',
  'credential',
  'oauthTokenUrl',
  'oauthClientId',
  'oauthScope',
  'oauthAudience',
  'oauthClientAuthMethod',
  'oauthSendResource',
];

function toFormValues(input?: CreateMcpServerInput): McpServerFormValues {
  return {
    name: input?.name ?? '',
    description: input?.description ?? '',
    url: input?.url ?? '',
    authType: input?.authType ?? 'None',
    authHeaderName: input?.authHeaderName ?? '',
    credential: '',
    oauthTokenUrl: input?.oauthTokenUrl ?? '',
    oauthClientId: input?.oauthClientId ?? '',
    oauthScope: input?.oauthScope ?? '',
    oauthAudience: input?.oauthAudience ?? '',
    // Os defaults do protótipo e da API: Basic e o resource ligado (D3).
    oauthClientAuthMethod: input?.oauthClientAuthMethod ?? 'ClientSecretBasic',
    oauthSendResource: input?.oauthSendResource ?? mcpAuthTexts.resourceDefault,
  };
}

// Superfície própria: o fundo da página deixou de ser branco (change
// frontend-tema-identidade-visual, D4/D12), então o conteúdo precisa declarar
// a sua em vez de herdar o branco do body.
export function McpServerForm({
  onSubmit,
  onCancel,
  errors,
  submitting,
  initialValues,
  submitLabel = 'Cadastrar servidor',
  mode = 'create',
  mcpServerId,
  keepsCredentialOnUrlChange = false,
}: McpServerFormProps) {
  const isEditing = mode === 'edit';
  const savedAuthType: McpServerAuthType = initialValues?.authType ?? 'None';
  const savedUrl = initialValues?.url ?? '';
  const savedTokenUrl = initialValues?.oauthTokenUrl ?? '';
  const savedClientId = initialValues?.oauthClientId ?? '';

  // O contexto do bloco de autenticação compartilhado (change telas-catalogo-de-ferramentas, D1): o que
  // está gravado, o papel e os textos do MCP. As regras que eram closures aqui (tipo mudado, Url mudada,
  // credencial obrigatória) estão em components/outbound-auth/outboundAuthRules.ts, com o comentário da
  // regra da API que elas espelham.
  const authContext: OutboundAuthContext = {
    isEditing,
    saved: isEditing
      ? { authType: savedAuthType, url: savedUrl, tokenUrl: savedTokenUrl, clientId: savedClientId }
      : undefined,
    keepsCredentialOnDestinationChange: keepsCredentialOnUrlChange,
    texts: mcpAuthTexts,
  };

  // Precedência entre o erro da página (400 do submit, em `errors`) e o do
  // formulário (`form.errors`), D5: o erro da página de um campo deixa de ser
  // exibido quando o campo é editado, ou quando um 400 do teste é aplicado a
  // ele. Sem isso, a mensagem do submit ficava no campo até o próximo submit,
  // falando de um valor que já não está lá, e escondia o 400 do teste no mesmo
  // campo. Recusada: exibir o mais recente entre os dois, que exige ordenar as
  // duas fontes e, enquanto se edita sem testar, ainda mostra a do submit.
  const [pageErrorsDismissed, setPageErrorsDismissed] = useState<Set<string>>(() => new Set());
  const [pageErrorsSeen, setPageErrorsSeen] = useState(errors);
  if (errors !== pageErrorsSeen) {
    // Um `errors` novo é um submit novo: o que foi editado antes dele não conta.
    setPageErrorsSeen(errors);
    setPageErrorsDismissed(new Set());
  }
  const dismissPageErrors = (fields: string[]) =>
    setPageErrorsDismissed((current) => new Set([...current, ...fields]));

  const form = useForm<McpServerFormValues>({
    initialValues: toFormValues(initialValues),
    onValuesChange: (values, previous) => {
      const changed = (Object.keys(values) as FieldName[]).filter(
        (field) => values[field] !== previous[field],
      );
      if (changed.length > 0) {
        dismissPageErrors(changed);
      }
    },
    // Só obrigatoriedade (D5). O formato do nome do header e do token é da API,
    // que devolve 400 com a mensagem; uma segunda lista de headers reservados
    // aqui envelheceria (regra 4 da #168). O mesmo para os campos OAuth (regra 4 do
    // PROTOTIPO.md da #161/#310).
    validate: {
      name: (value) => (value.trim() ? null : 'O nome do servidor MCP é obrigatório.'),
      url: (value) => (value.trim() ? null : 'A URL do servidor MCP é obrigatória.'),
      authHeaderName: (_value, values) => authHeaderNameError(values),
      oauthTokenUrl: (_value, values) => oauthFieldError('oauthTokenUrl', values),
      oauthClientId: (_value, values) => oauthFieldError('oauthClientId', values),
      credential: (_value, values) => credentialError(authContext, values),
    },
  });

  const [testState, setTestState] = useState<
    { config: TestedConnectionConfig; outcome: TestOutcome } | undefined
  >();
  const testMutation = useTestUnsavedMcpServerConnectionMutation();
  const testSavedMutation = useTestSavedMcpServerConnectionMutation();

  const { authType } = form.values;
  const isCustomHeader = authType === 'CustomHeader';
  const isOAuth = authType === 'OAuthClientCredentials';
  const typeChanged = typeChangedOf(authContext, form.values);

  const testMode = connectionTestMode({
    isEditing,
    hasServerId: !!mcpServerId,
    savedAuthType,
    authType,
    credential: form.values.credential,
    savedUrl,
    url: form.values.url,
    savedTokenUrl,
    tokenUrl: form.values.oauthTokenUrl,
    savedClientId,
    clientId: form.values.oauthClientId,
  });

  const currentConfig: TestedConnectionConfig = {
    url: form.values.url,
    authType,
    authHeaderName: form.values.authHeaderName,
    credential: form.values.credential,
    oauthTokenUrl: form.values.oauthTokenUrl,
    oauthClientId: form.values.oauthClientId,
    oauthScope: form.values.oauthScope,
    oauthAudience: form.values.oauthAudience,
    oauthClientAuthMethod: form.values.oauthClientAuthMethod,
    oauthSendResource: form.values.oauthSendResource,
  };
  // O nome do header entra na comparação: sem ele, um sucesso continuaria na
  // tela depois de editar o nome, para um header que nunca foi testado (V4). Pelo
  // mesmo motivo, os seis campos OAuth (D8).
  const testOutcome =
    testState &&
    (Object.keys(currentConfig) as (keyof TestedConnectionConfig)[]).every(
      (key) => testState.config[key] === currentConfig[key],
    )
      ? testState.outcome
      : undefined;

  const fieldError = (field: FieldName) =>
    (pageErrorsDismissed.has(field) ? undefined : errors?.[field]) ?? form.errors[field];

  const showResult = (
    config: TestedConnectionConfig,
    result: Omit<ConnectionTestResult, 'testedAt'>,
  ) =>
    setTestState({
      config,
      outcome: { kind: 'result', result: { ...result, testedAt: new Date() } },
    });

  const showUnexpectedFailure = (config: TestedConnectionConfig) =>
    showResult(config, {
      success: false,
      failureReason: null,
      message: 'Não foi possível testar a conexão. Tente novamente.',
    });

  const handleTestConnection = () => {
    const config = currentConfig;

    if (testMode === 'blocked') {
      return;
    }

    // Só obrigatoriedade, antes da requisição, como a URL sempre foi. Com
    // CustomHeader a API exige nome e token no teste não salvo (D5); barrar
    // aqui deixa inalcançáveis as duas mensagens dela que citam o nome
    // técnico `CustomHeader`.
    const missing: [FieldName, string][] = [];
    if (!config.url.trim()) {
      missing.push(['url', 'Informe a Url antes de testar.']);
    }
    if (testMode === 'unsaved' && isCustomHeader) {
      if (!config.authHeaderName.trim()) {
        missing.push(['authHeaderName', 'Informe o nome do header antes de testar.']);
      }
      if (!config.credential.trim()) {
        missing.push(['credential', 'Informe o token antes de testar.']);
      }
    }
    // Com OAuth, a URL de token e o client id VAZIOS, com as mensagens de obrigatoriedade nos
    // campos e o aviso do protótipo (DP3, decidida em 30/11/2026). Valor malformado segue para a
    // API, e o 400 volta aos campos com o aviso de hoje.
    const oauthMissing =
      testMode === 'unsaved' &&
      isOAuth &&
      (!config.oauthTokenUrl.trim() || !config.oauthClientId.trim());
    if (testMode === 'unsaved' && isOAuth) {
      if (!config.oauthTokenUrl.trim()) missing.push(['oauthTokenUrl', TOKEN_URL_MISSING]);
      if (!config.oauthClientId.trim()) missing.push(['oauthClientId', CLIENT_ID_MISSING]);
    }
    if (missing.length > 0) {
      missing.forEach(([field, message]) => form.setFieldError(field, message));
      dismissPageErrors(missing.map(([field]) => field));
      if (oauthMissing) {
        setTestState({ config, outcome: { kind: 'oauth-missing' } });
      }
      return;
    }

    if (testMode === 'saved') {
      testSavedMutation.mutate(mcpServerId!, {
        onSuccess: (result) => showResult(config, result),
        onError: () => showUnexpectedFailure(config),
      });
      return;
    }

    testMutation.mutate(
      {
        url: config.url,
        authType: config.authType,
        credential: config.credential || undefined,
        ...(config.authType === 'CustomHeader' ? { authHeaderName: config.authHeaderName } : {}),
        ...(config.authType === 'OAuthClientCredentials' ? oauthPayload(config) : {}),
      },
      {
        onSuccess: (result) => showResult(config, result),
        onError: (error) => {
          if (error instanceof ApiError && error.status === 400 && error.problem?.errors) {
            // Um 400 do teste não é resultado de conexão: vai para os campos,
            // como no submit, e não para o alerta "Falha na conexão" (D5, que
            // substitui a Decision 1 de frontend-mcp-servidores-catalogo).
            const unmatchedMessages: string[] = [];
            const appliedFields: string[] = [];
            Object.entries(error.problem.errors).forEach(([field, messages]) => {
              if ((testErrorFields as string[]).includes(field)) {
                form.setFieldError(field, messages[0]);
                appliedFields.push(field);
              } else {
                unmatchedMessages.push(messages[0]);
              }
            });
            dismissPageErrors(appliedFields);
            setTestState({ config, outcome: { kind: 'invalid', unmatchedMessages } });
            return;
          }
          showUnexpectedFailure(config);
        },
      },
    );
  };

  const handleSubmit = (values: McpServerFormValues) => {
    onSubmit({
      name: values.name,
      description: values.description,
      url: values.url,
      ...authPayload(values),
    });
  };

  return (
    <form onSubmit={form.onSubmit(handleSubmit)}>
      <Paper withBorder radius="md" p="lg">
        <Stack>
          <TextInput
            label="Nome"
            placeholder="Nome do servidor MCP"
            withAsterisk
            {...form.getInputProps('name')}
            error={fieldError('name')}
          />
          <Textarea
            label="Descrição"
            placeholder="Descrição do servidor MCP"
            rows={4}
            resize="vertical"
            {...form.getInputProps('description')}
            error={fieldError('description')}
          />
          <TextInput
            label="Url"
            placeholder="https://mcp.exemplo.com/sse"
            withAsterisk
            {...form.getInputProps('url')}
            error={fieldError('url')}
          />

          <Divider mt={4} />
          <OutboundAuthFields
            values={form.values}
            getInputProps={(field, options) => form.getInputProps(field, options)}
            onAuthTypeChange={(value) => form.setFieldValue('authType', value)}
            onClientAuthMethodChange={(value) => form.setFieldValue('oauthClientAuthMethod', value)}
            fieldError={fieldError}
            context={authContext}
          />

          {testMode === 'saved' && (
            <Text size="xs" c="dimmed" data-testid="saved-credential-test-note">
              {isOAuth
                ? 'Sem digitar o client secret, o teste usa a configuração salva deste servidor, inclusive o escopo, a audiência, o envio do resource e a forma de autenticação do cliente: uma alteração neles só é testada depois de salvar.'
                : 'Sem digitar a credencial, o teste usa a configuração salva deste servidor'}
              {isOAuth
                ? null
                : isCustomHeader
                  ? ', inclusive o nome do header: uma alteração no nome só é testada depois de salvar.'
                  : '.'}
            </Text>
          )}
          {testMode === 'blocked' && (
            <Text size="xs" c="dimmed" data-testid="blocked-test-note">
              {typeChanged
                ? 'Para testar o tipo novo, informe a credencial nova.'
                : keepsCredentialOnUrlChange
                  ? // O teste salvo usaria a Url salva, e o não salvo não usa a
                    // credencial salva (D4): só depois de salvar.
                    isOAuth
                    ? 'Com o client secret salvo, estas alterações só são testadas depois de salvar. Para testar agora, informe o client secret.'
                    : isCustomHeader
                      ? 'Com o token salvo, a Url nova só é testada depois de salvar. Para testar agora, informe o token.'
                      : 'Com a credencial salva, a Url nova só é testada depois de salvar. Para testar agora, informe a credencial.'
                  : isOAuth
                    ? 'Para testar esta alteração, informe o client secret.'
                    : isCustomHeader
                      ? 'Para testar esta alteração, informe o token.'
                      : 'Para testar esta alteração, informe a credencial.'}
            </Text>
          )}

          {testOutcome?.kind === 'result' && (
            <ConnectionTestResultAlert
              result={testOutcome.result}
              authType={testState?.config.authType}
            />
          )}
          {/* Afirmação estrutural sobre outro app (convenção 13), lida em
              apps/api/src/Buteco.Api/McpServers/Endpoints/McpServerEndpoints.cs:151-155:
              o 400 do teste não salvo sai de ValidateTestShape, antes do
              `mediator.Send` que conecta. GATILHO: a validação de forma do
              teste passar a rodar depois de conectar torna "Nenhuma conexão
              foi tentada" falsa. */}
          {testOutcome?.kind === 'invalid' && (
            <Alert color="red" data-testid="connection-test-invalid">
              <Stack gap={4}>
                <Text size="sm">
                  Corrija os campos destacados antes de testar. Nenhuma conexão foi tentada.
                </Text>
                {testOutcome.unmatchedMessages.map((message) => (
                  <Text key={message} size="sm">
                    {message}
                  </Text>
                ))}
              </Stack>
            </Alert>
          )}
          {/* A barreira local do tipo OAuth não chega à rede: "Nenhuma requisição foi feita" é
              verdade por construção (DP3). */}
          {testOutcome?.kind === 'oauth-missing' && (
            <Alert color="red" data-testid="connection-test-oauth-missing">
              <Text size="sm">
                Corrija a URL de token e o client id antes de testar. Nenhuma requisição foi feita.
              </Text>
            </Alert>
          )}

          <Group>
            <Button type="submit" loading={submitting}>
              {submitLabel}
            </Button>
            <Button type="button" variant="default" onClick={onCancel}>
              Cancelar
            </Button>
            <Button
              type="button"
              variant="outline"
              onClick={handleTestConnection}
              disabled={testMode === 'blocked'}
              loading={testMutation.isPending || testSavedMutation.isPending}
            >
              Testar conexão
            </Button>
          </Group>
        </Stack>
      </Paper>
    </form>
  );
}
