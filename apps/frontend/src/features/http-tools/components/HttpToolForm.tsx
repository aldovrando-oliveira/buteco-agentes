import { useState } from 'react';
import {
  Alert,
  Button,
  Divider,
  Group,
  NumberInput,
  Paper,
  Stack,
  Text,
  TextInput,
  Textarea,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import { SectionLabel } from '../../../components/data/SectionLabel';
import { OutboundAuthFields } from '../../../components/outbound-auth/OutboundAuthFields';
import {
  CLIENT_ID_MISSING,
  SECRET_MISSING,
  TOKEN_URL_MISSING,
  authHeaderNameError,
  authPayload,
  credentialError,
  oauthFieldError,
  oauthPayload,
  typeChangedOf,
  type OutboundAuthContext,
} from '../../../components/outbound-auth/outboundAuthRules';
import type {
  OAuthClientAuthMethod,
  OutboundAuthType,
  OutboundAuthValues,
} from '../../../components/outbound-auth/types';
import { urlChanged } from '../../../components/outbound-auth/urlChanged';
import { ApiError } from '../api/httpToolsApi';
import {
  useTestSavedHttpToolTokenMutation,
  useTestUnsavedHttpToolTokenMutation,
} from '../api/useHttpTools';
import type { HttpTool, HttpToolInput } from '../types/httpTool';
import { httpToolAuthTexts } from '../utils/httpToolAuthTexts';
import { SECRETS_UNKNOWN_WARNING, secretsWarningText } from '../utils/secretOperations';
import { tokenTestMode } from '../utils/tokenTestMode';
import { TokenTestResultAlert, type TokenTestResult } from './TokenTestResultAlert';

interface HttpToolFormValues {
  name: string;
  description: string;
  baseUrl: string;
  defaultTimeoutSeconds: number | string;
  responseMaxCharacters: number | string;
  authType: OutboundAuthType;
  authHeaderName: string;
  credential: string;
  oauthTokenUrl: string;
  oauthClientId: string;
  oauthScope: string;
  oauthAudience: string;
  oauthClientAuthMethod: OAuthClientAuthMethod;
  oauthSendResource: boolean;
}

type FieldName = keyof HttpToolFormValues;

export interface HttpToolFormProps {
  onSubmit: (input: HttpToolInput) => void;
  onCancel: () => void;
  // O 400 da API, por campo, com os nomes de fio.
  errors?: Record<string, string>;
  submitting?: boolean;
  // Em edição, a Ferramenta gravada: decide os avisos, o destino salvo e o teste salvo.
  saved?: HttpTool;
  // O papel altera o destino (URL base, URL de token, entrada no OAuth) e testa o não salvo: só o Admin (V2
  // da #340; D2). A decisão é da API, pelo papel gravado; isto escolhe a tela.
  canChangeDestination: boolean;
  // Quantas operações têm valor fixo secreto, para o aviso da troca da URL base (D3): ausente quando o aviso
  // não se aplica (cadastro, Operador), nulo quando a contagem é desconhecida (operações em falha ou
  // carregando).
  secretOperationsCount?: number | null;
}

// O que o último teste devolveu: um resultado, um 400 da API (que não é resultado de teste nenhum), ou a
// barreira local dos obrigatórios, antes de qualquer requisição.
type TestOutcome =
  | { kind: 'result'; result: TokenTestResult }
  | { kind: 'invalid'; unmatchedMessages: string[] }
  | { kind: 'missing' };

// O que o teste usou: mudar qualquer um destes depois de um teste apaga o resultado da tela.
const testedFields = [
  'baseUrl',
  'authType',
  'credential',
  'oauthTokenUrl',
  'oauthClientId',
  'oauthScope',
  'oauthAudience',
  'oauthClientAuthMethod',
  'oauthSendResource',
] as const;

type TestedConfig = Pick<HttpToolFormValues, (typeof testedFields)[number]>;

// Campos da tela que recebem um 400 do teste; chave fora daqui vai no próprio aviso, para não sumir.
const testErrorFields: string[] = [...testedFields];

const monospaceInput = { input: { fontFamily: 'var(--mantine-font-family-monospace)' } };

// Textos do dono (aprovação da proposta, 10/12/2026). Afirmação estrutural sobre o apps/workers (convenção
// 13): o prazo é por chamada e prende a conversa enquanto ela espera (spec http-tool-execution, "Prazo por
// chamada que libera o lock de contexto"), e a resposta acima do limite é cortada no stream e o modelo
// recebe a marca de corte (spec http-tool-execution, "Resposta lida com limite no stream"). GATILHO: o
// worker deixar de cortar com aviso, ou o prazo deixar de valer por chamada, torna a ajuda falsa.
const TIMEOUT_HELP = 'De 1 a 30 s. Enquanto a chamada espera, a conversa do contato fica parada.';
const LIMIT_HELP = 'De 1.000 a 20.000. Acima do limite, a resposta é cortada e o modelo é avisado.';

const BASE_URL_LOCKED =
  'Só o Admin altera a URL base: ela decide para onde vão as chamadas e a credencial.';
const TOKEN_URL_LOCKED = 'Só o Admin altera a URL de token.';
const OAUTH_CARD_LOCKED = 'Entrar no OAuth acrescenta um destino: só o Admin.';

function toFormValues(saved?: HttpTool): HttpToolFormValues {
  return {
    name: saved?.name ?? '',
    description: saved?.description ?? '',
    baseUrl: saved?.baseUrl ?? '',
    defaultTimeoutSeconds: saved?.defaultTimeoutSeconds ?? 15,
    responseMaxCharacters: saved?.responseMaxCharacters ?? 8000,
    authType: saved?.authType ?? 'None',
    authHeaderName: saved?.authHeaderName ?? '',
    credential: '',
    oauthTokenUrl: saved?.oauthTokenUrl ?? '',
    oauthClientId: saved?.oauthClientId ?? '',
    oauthScope: saved?.oauthScope ?? '',
    oauthAudience: saved?.oauthAudience ?? '',
    oauthClientAuthMethod: saved?.oauthClientAuthMethod ?? 'ClientSecretBasic',
    // Desligado por padrão na Ferramenta, como na API (spec http-tool-catalog, "Autenticação da Ferramenta").
    oauthSendResource: saved?.oauthSendResource ?? httpToolAuthTexts.resourceDefault,
  };
}

function authValuesOf(values: HttpToolFormValues): OutboundAuthValues {
  return { ...values, url: values.baseUrl };
}

export function HttpToolForm({
  onSubmit,
  onCancel,
  errors,
  submitting,
  saved,
  canChangeDestination,
  secretOperationsCount,
}: HttpToolFormProps) {
  const isEditing = !!saved;

  const authContext: OutboundAuthContext = {
    isEditing,
    saved: saved
      ? {
          authType: saved.authType,
          url: saved.baseUrl,
          tokenUrl: saved.oauthTokenUrl ?? '',
          clientId: saved.oauthClientId ?? '',
        }
      : undefined,
    keepsCredentialOnDestinationChange: canChangeDestination,
    texts: httpToolAuthTexts,
  };

  // O erro do envio de um campo deixa de aparecer quando o campo é editado, ou quando um 400 do teste é
  // aplicado a ele (a mesma precedência do formulário do servidor MCP).
  const [pageErrorsDismissed, setPageErrorsDismissed] = useState<Set<string>>(() => new Set());
  const [pageErrorsSeen, setPageErrorsSeen] = useState(errors);
  if (errors !== pageErrorsSeen) {
    setPageErrorsSeen(errors);
    setPageErrorsDismissed(new Set());
  }
  const dismissPageErrors = (fields: string[]) =>
    setPageErrorsDismissed((current) => new Set([...current, ...fields]));

  const form = useForm<HttpToolFormValues>({
    initialValues: toFormValues(saved),
    onValuesChange: (values, previous) => {
      const changed = (Object.keys(values) as FieldName[]).filter(
        (field) => values[field] !== previous[field],
      );
      if (changed.length > 0) {
        dismissPageErrors(changed);
      }
    },
    // Só obrigatoriedade; o formato e as faixas são da API, e o 400 dela vai ao campo.
    validate: {
      name: (value) => (value.trim() ? null : 'O nome da Ferramenta é obrigatório.'),
      baseUrl: (value) => (value.trim() ? null : 'A URL base da Ferramenta é obrigatória.'),
      defaultTimeoutSeconds: (value) => (value === '' ? 'Informe o timeout.' : null),
      responseMaxCharacters: (value) => (value === '' ? 'Informe o limite da resposta.' : null),
      authHeaderName: (_value, values) => authHeaderNameError(authValuesOf(values)),
      oauthTokenUrl: (_value, values) => oauthFieldError('oauthTokenUrl', authValuesOf(values)),
      oauthClientId: (_value, values) => oauthFieldError('oauthClientId', authValuesOf(values)),
      credential: (_value, values) => credentialError(authContext, authValuesOf(values)),
    },
  });

  const [testState, setTestState] = useState<
    { config: TestedConfig; outcome: TestOutcome } | undefined
  >();
  const unsavedTest = useTestUnsavedHttpToolTokenMutation();
  const savedTest = useTestSavedHttpToolTokenMutation();

  const values = form.values;
  const authValues = authValuesOf(values);
  const isOAuth = values.authType === 'OAuthClientCredentials';
  const typeChanged = typeChangedOf(authContext, authValues);

  const testMode = tokenTestMode({
    isEditing,
    canTestUnsaved: canChangeDestination,
    savedAuthType: saved?.authType ?? 'None',
    authType: values.authType,
    credential: values.credential,
    savedUrl: saved?.baseUrl ?? '',
    url: values.baseUrl,
    savedTokenUrl: saved?.oauthTokenUrl ?? '',
    tokenUrl: values.oauthTokenUrl,
    savedClientId: saved?.oauthClientId ?? '',
    clientId: values.oauthClientId,
  });

  const currentConfig = Object.fromEntries(
    testedFields.map((field) => [field, values[field]]),
  ) as TestedConfig;
  const testOutcome =
    testState && testedFields.every((field) => testState.config[field] === currentConfig[field])
      ? testState.outcome
      : undefined;

  const fieldError = (field: string) =>
    (pageErrorsDismissed.has(field) ? undefined : errors?.[field]) ??
    (form.errors[field] as string | undefined);

  const showResult = (config: TestedConfig, result: Omit<TokenTestResult, 'testedAt'>) =>
    setTestState({
      config,
      outcome: { kind: 'result', result: { ...result, testedAt: new Date() } },
    });

  const showUnexpectedFailure = (config: TestedConfig) =>
    showResult(config, {
      success: false,
      failureReason: null,
      message: 'Não foi possível testar a conexão. Tente novamente.',
    });

  const handleTestToken = () => {
    const config = currentConfig;
    if (testMode === 'blocked') {
      return;
    }

    if (testMode === 'saved') {
      savedTest.mutate(saved!.id, {
        onSuccess: (result) => showResult(config, result),
        onError: () => showUnexpectedFailure(config),
      });
      return;
    }

    // Só os vazios, antes da requisição; o formato é da API.
    const missing: [FieldName, string][] = [];
    if (!values.baseUrl.trim())
      missing.push(['baseUrl', 'A URL base da Ferramenta é obrigatória.']);
    if (!values.oauthTokenUrl.trim()) missing.push(['oauthTokenUrl', TOKEN_URL_MISSING]);
    if (!values.oauthClientId.trim()) missing.push(['oauthClientId', CLIENT_ID_MISSING]);
    if (!values.credential.trim()) missing.push(['credential', SECRET_MISSING]);
    if (missing.length > 0) {
      missing.forEach(([field, message]) => form.setFieldError(field, message));
      dismissPageErrors(missing.map(([field]) => field));
      setTestState({ config, outcome: { kind: 'missing' } });
      return;
    }

    unsavedTest.mutate(
      {
        baseUrl: values.baseUrl,
        authType: values.authType,
        credential: values.credential,
        ...oauthPayload(values),
      },
      {
        onSuccess: (result) => showResult(config, result),
        onError: (error) => {
          if (error instanceof ApiError && error.status === 400 && error.problem?.errors) {
            const unmatchedMessages: string[] = [];
            const appliedFields: string[] = [];
            Object.entries(error.problem.errors).forEach(([field, messages]) => {
              if (testErrorFields.includes(field)) {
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

  const handleSubmit = (submitted: HttpToolFormValues) => {
    onSubmit({
      name: submitted.name,
      description: submitted.description,
      baseUrl: submitted.baseUrl,
      defaultTimeoutSeconds: Number(submitted.defaultTimeoutSeconds),
      responseMaxCharacters: Number(submitted.responseMaxCharacters),
      ...authPayload(authValuesOf(submitted)),
    });
  };

  // O aviso dos segredos (D3): só para quem altera o destino, só com a URL base mudada pela comparação da API.
  const baseUrlMoved = isEditing && urlChanged(saved!.baseUrl, values.baseUrl);
  const secretsWarning =
    canChangeDestination && baseUrlMoved && secretOperationsCount !== undefined
      ? secretOperationsCount === null
        ? SECRETS_UNKNOWN_WARNING
        : secretsWarningText(secretOperationsCount)
      : null;

  const destinationLocked = isEditing && !canChangeDestination;

  return (
    <form onSubmit={form.onSubmit(handleSubmit)}>
      <Paper withBorder radius="md" p="lg">
        <Stack>
          <SectionLabel>Identificação</SectionLabel>
          <TextInput
            label="Nome"
            placeholder="Pedidos"
            withAsterisk
            {...form.getInputProps('name')}
            error={fieldError('name')}
          />
          <Textarea
            label="Descrição"
            description="Só para quem opera o painel: não vai para o modelo."
            rows={3}
            resize="vertical"
            {...form.getInputProps('description')}
            error={fieldError('description')}
          />

          <Divider mt={4} />
          <SectionLabel>Destino</SectionLabel>
          <TextInput
            label="URL base"
            description={destinationLocked ? BASE_URL_LOCKED : undefined}
            placeholder="https://api.exemplo.com/v1"
            withAsterisk
            autoComplete="off"
            spellCheck={false}
            styles={monospaceInput}
            {...form.getInputProps('baseUrl')}
            disabled={destinationLocked}
            error={fieldError('baseUrl')}
          />
          {secretsWarning && (
            <Alert color="yellow" data-testid="secret-operations-warning">
              <Text size="sm">{secretsWarning}</Text>
            </Alert>
          )}
          <Group grow align="flex-start">
            <NumberInput
              label="Timeout (segundos)"
              description={TIMEOUT_HELP}
              withAsterisk
              allowDecimal={false}
              {...form.getInputProps('defaultTimeoutSeconds')}
              error={fieldError('defaultTimeoutSeconds')}
            />
            <NumberInput
              label="Limite da resposta (caracteres)"
              description={LIMIT_HELP}
              withAsterisk
              allowDecimal={false}
              thousandSeparator="."
              decimalSeparator=","
              {...form.getInputProps('responseMaxCharacters')}
              error={fieldError('responseMaxCharacters')}
            />
          </Group>

          <Divider mt={4} />
          <OutboundAuthFields
            values={authValues}
            getInputProps={(field, options) => form.getInputProps(field, options)}
            onAuthTypeChange={(value) => form.setFieldValue('authType', value)}
            onClientAuthMethodChange={(value) => form.setFieldValue('oauthClientAuthMethod', value)}
            fieldError={fieldError}
            context={authContext}
            tokenUrlLockedNote={destinationLocked ? TOKEN_URL_LOCKED : undefined}
            oauthCardDisabledNote={
              destinationLocked && saved!.authType !== 'OAuthClientCredentials'
                ? OAUTH_CARD_LOCKED
                : undefined
            }
          />

          {isOAuth && testMode === 'saved' && (
            <Text size="xs" c="dimmed" data-testid="saved-token-test-note">
              {canChangeDestination
                ? 'Sem digitar o client secret, o teste usa a configuração salva desta Ferramenta, inclusive o escopo, a audiência, o envio do resource e a forma de autenticação do cliente: uma alteração neles só é testada depois de salvar.'
                : 'O teste usa a configuração salva. Salve as alterações para testar com elas.'}
            </Text>
          )}
          {isOAuth && testMode === 'blocked' && (
            <Text size="xs" c="dimmed" data-testid="blocked-token-test-note">
              {typeChanged
                ? 'Para testar o tipo novo, informe a credencial nova.'
                : 'Com o client secret salvo, estas alterações só são testadas depois de salvar. Para testar agora, informe o client secret.'}
            </Text>
          )}

          {isOAuth && testOutcome?.kind === 'result' && (
            <TokenTestResultAlert result={testOutcome.result} />
          )}
          {isOAuth && testOutcome?.kind === 'invalid' && (
            <Alert color="red" data-testid="token-test-invalid">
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
          {isOAuth && testOutcome?.kind === 'missing' && (
            <Alert color="red" data-testid="token-test-missing">
              <Text size="sm">
                Corrija os campos destacados antes de testar. Nenhuma requisição foi feita.
              </Text>
            </Alert>
          )}

          {/* Convenção do dono (D9): ações no fim, à esquerda, nesta ordem: principal, Cancelar e
              secundária. O botão diz só a ação. */}
          <Group>
            <Button type="submit" loading={submitting}>
              {isEditing ? 'Salvar' : 'Cadastrar'}
            </Button>
            <Button type="button" variant="default" onClick={onCancel}>
              Cancelar
            </Button>
            {isOAuth && (
              <Button
                type="button"
                variant="outline"
                onClick={handleTestToken}
                disabled={testMode === 'blocked'}
                loading={unsavedTest.isPending || savedTest.isPending}
              >
                Testar conexão
              </Button>
            )}
          </Group>
        </Stack>
      </Paper>
    </form>
  );
}
