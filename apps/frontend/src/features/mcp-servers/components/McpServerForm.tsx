import { useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Divider,
  Group,
  Paper,
  Radio,
  SimpleGrid,
  Stack,
  Text,
  TextInput,
  Textarea,
} from '@mantine/core';
import { useForm } from '@mantine/form';
import { PasswordField } from '../../../components/forms/PasswordField';
import { RadioCardOption } from '../../../components/forms/RadioCardOption';
import { SectionLabel } from '../../../components/data/SectionLabel';
import { ApiError } from '../api/mcpServersApi';
import {
  useTestSavedMcpServerConnectionMutation,
  useTestUnsavedMcpServerConnectionMutation,
} from '../api/useMcpServers';
import { urlChanged } from '../utils/urlChanged';
import { oauthRebind } from '../utils/oauthRebind';
import { authTypeLabels } from '../utils/authTypeLabels';
import { connectionTestMode } from '../utils/connectionTestMode';
import { ConnectionTestResultAlert, type ConnectionTestResult } from './ConnectionTestResultAlert';
import { OAuthTokenFlowPreview } from './OAuthTokenFlowPreview';
import type {
  CreateMcpServerInput,
  McpOAuthClientAuthMethod,
  McpOAuthInput,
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

// Descrições dos cartões. As de Bearer, de header customizado e de OAuth afirmam
// como apps/api e apps/workers montam o header — ver os comentários das caixas de
// prévia abaixo, que valem para estas frases também.
const authTypeDescriptions: Record<McpServerAuthType, string> = {
  None: 'O servidor não exige credencial.',
  BearerToken: 'Envia o token em Authorization: Bearer.',
  CustomHeader: 'Envia o token no header que o serviço exige, como X-API-TOKEN.',
  OAuthClientCredentials:
    'Obtém o token com client id e secret e o envia em Authorization: Bearer.',
};

const authTypeOrder: McpServerAuthType[] = [
  'None',
  'BearerToken',
  'CustomHeader',
  'OAuthClientCredentials',
];

// Corte do empilhamento dos cartões, por largura do FORMULÁRIO (container
// query), não da viewport: a navbar de 224px colapsa em `sm` e mudaria o corte
// por baixo. Uma coluna ou duas: com quatro tipos, duas colunas fecham 2 × 2
// sem cartão órfão (decisão 2 do dono no protótipo da #161/#310).
// MEDIDO em 30/11/2026 (tarefa 1.3 da change telas-mcp-oauth-client-credentials):
// o pior título é "Token em header customizado", 169,02px (IBM Plex Sans 600,
// 12px; o mesmo valor da medição de 18/10/2026), e a sobra do cartão é 62,33px
// (bordas de 2px, padding 14, indicador e gap). Em duas colunas com espaçamento
// 12, cabe em uma linha a partir de 474,7px; o corte fica em 480px (171,67px
// úteis). Vale também para os dois cartões da forma de autenticação do cliente
// ("Header Authorization: Basic", 155,97px). GATILHO: título, fonte, tamanho,
// padding do cartão ou tema mudarem; medir de novo antes de mexer no número.
const cardsColumns = { base: 1, '480px': 2 };

const clientAuthMethodOptions: { value: McpOAuthClientAuthMethod; title: string; description: string }[] =
  [
    {
      value: 'ClientSecretBasic',
      title: 'Header Authorization: Basic',
      description: 'Padrão. O client id e o secret vão no header do pedido de token.',
    },
    {
      value: 'ClientSecretPost',
      title: 'Corpo do pedido',
      description: 'O client id e o secret vão como campos do formulário. Use se o serviço exigir.',
    },
  ];

const monospaceInput = { input: { fontFamily: 'var(--mantine-font-family-monospace)' } };

// Mensagens de obrigatoriedade do tipo OAuth: as mesmas constantes da API
// (apps/api/src/Buteco.Api/McpServers/Validation/McpOAuthRules.cs:14, :18 e :20), para que a
// tela e a API digam o mesmo do mesmo campo. Só "vazio" é checado aqui; o formato é da API (D4).
const TOKEN_URL_MISSING = 'Informe a URL de token do servidor de autorização.';
const CLIENT_ID_MISSING = 'Informe o client id emitido pelo serviço.';
const SECRET_MISSING = 'O client secret é obrigatório para o tipo de autenticação informado.';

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
    oauthSendResource: input?.oauthSendResource ?? true,
  };
}

// Os seis campos OAuth como a API os recebe (D4): URL de token e client id como digitados (a API
// apara a URL de token e recusa espaço no client id com mensagem própria; aparar aqui seria
// corrigir no cliente o que é dela), método e envio do resource sempre, e escopo e audiência só
// quando não estão em branco, porque a API recusa `""` nos dois (McpOAuthRules.cs:93 e :103).
function oauthPayload(values: {
  oauthTokenUrl: string;
  oauthClientId: string;
  oauthScope: string;
  oauthAudience: string;
  oauthClientAuthMethod: McpOAuthClientAuthMethod;
  oauthSendResource: boolean;
}): McpOAuthInput {
  return {
    oauthTokenUrl: values.oauthTokenUrl,
    oauthClientId: values.oauthClientId,
    ...(values.oauthScope.trim() ? { oauthScope: values.oauthScope } : {}),
    oauthClientAuthMethod: values.oauthClientAuthMethod,
    ...(values.oauthAudience.trim() ? { oauthAudience: values.oauthAudience } : {}),
    oauthSendResource: values.oauthSendResource,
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

  // Com o tipo salvo mantido e exigindo credencial, a URL mudada torna a
  // credencial obrigatória (change mcp-edicao-servidor-url, D5). Afirmação
  // estrutural sobre outro app (convenção 13), lida em
  // apps/api/src/Buteco.Api/McpServers/Entities/McpServer.cs (UpdateDetails: com o
  // tipo mantido e `UrlChanged`, a credencial é limpa e o handler responde 400) e
  // na mesma regra de texto de utils/urlChanged.ts. Para o Admin (pelo papel
  // gravado), o UpdateDetails mantém a credencial (change mcp-url-credencial-por-papel,
  // D1), e a credencial deixa de ser obrigatória (`urlRequiresCredential`). Com
  // OAuthClientCredentials mantido, a mesma regra vale para a Url, a URL de token e o client
  // id (McpServer.cs:111, change telas-mcp-oauth-client-credentials, D6), por `oauthRebind`.
  // GATILHO: o UpdateDetails mudar a regra para um dos papéis torna o aviso dele falso.
  const rebindFor = (values: McpServerFormValues) =>
    oauthRebind({
      savedUrl,
      url: values.url,
      savedTokenUrl,
      tokenUrl: values.oauthTokenUrl,
      savedClientId,
      clientId: values.oauthClientId,
    });
  const urlMovedFor = (values: McpServerFormValues) =>
    isEditing &&
    values.authType !== 'None' &&
    values.authType === savedAuthType &&
    (values.authType === 'OAuthClientCredentials'
      ? rebindFor(values).items.length > 0
      : urlChanged(savedUrl, values.url));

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
      authHeaderName: (value, values) =>
        values.authType === 'CustomHeader' && !value.trim()
          ? 'Informe o nome do header em que o serviço espera o token.'
          : null,
      oauthTokenUrl: (value, values) =>
        values.authType === 'OAuthClientCredentials' && !value.trim() ? TOKEN_URL_MISSING : null,
      oauthClientId: (value, values) =>
        values.authType === 'OAuthClientCredentials' && !value.trim() ? CLIENT_ID_MISSING : null,
      credential: (value, values) => {
        if (values.authType === 'None' || value.trim()) {
          return null;
        }
        if (!isEditing) {
          return values.authType === 'OAuthClientCredentials'
            ? SECRET_MISSING
            : 'A credencial é obrigatória para o tipo de autenticação informado.';
        }
        // Em edição, em branco mantém a credencial atual — salvo na troca de
        // tipo, em que a API a apaga e exige uma nova (D4 da #160), e na mudança
        // da URL com o tipo mantido (D5 da change mcp-edicao-servidor-url); com OAuth,
        // também da URL de token e do client id (D6).
        if (values.authType !== savedAuthType) {
          return `Informe a credencial nova para o tipo ${authTypeLabels[values.authType]}.`;
        }
        if (!keepsCredentialOnUrlChange && urlMovedFor(values)) {
          return values.authType === 'OAuthClientCredentials'
            ? 'Informe o client secret de novo para salvar esta alteração.'
            : values.authType === 'CustomHeader'
              ? 'Informe o token de novo para salvar esta alteração.'
              : 'Informe a credencial de novo para salvar esta alteração.';
        }
        return null;
      },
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
  const typeChanged = isEditing && authType !== savedAuthType;
  const urlMoved = urlMovedFor(form.values);
  const rebind = rebindFor(form.values);
  const urlRequiresCredential = urlMoved && !keepsCredentialOnUrlChange;
  // Em edição com o tipo e a URL mantidos, credencial em branco mantém a atual; para
  // o Admin, também com a URL mudada (D4).
  const keepsSavedCredential = isEditing && !typeChanged && !urlRequiresCredential;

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
      authType: values.authType,
      credential:
        values.authType === 'None' || !values.credential.trim() ? undefined : values.credential,
      // Como foi digitado, sem `trim`: a API recusa espaço com mensagem
      // própria, e aparar aqui seria corrigir no cliente o que é dela (D4).
      ...(values.authType === 'CustomHeader' ? { authHeaderName: values.authHeaderName } : {}),
      ...(values.authType === 'OAuthClientCredentials' ? oauthPayload(values) : {}),
    });
  };

  // Afirmação estrutural sobre outro app (convenção 13), lida em
  // apps/api/src/Buteco.Api/McpServers/Entities/McpServer.cs:63-78 (UpdateDetails
  // limpa a credencial quando o tipo muda, `authTypeChanged`, :74-76) e em
  // apps/api/src/Buteco.Api/McpServers/Commands/UpdateMcpServer/UpdateMcpServerCommandHandler.cs:33-36
  // (sem credencial para o tipo novo, 400 antes de salvar). GATILHO: o update
  // voltar a manter a credencial na troca entre tipos com credencial torna
  // "não é reaproveitada" falsa.
  const typeChangeWarning =
    typeChanged && authType !== 'None' && savedAuthType !== 'None' ? (
      <Alert color="yellow" mb={8} data-testid="type-change-warning">
        <Text size="sm">
          O tipo mudou de {authTypeLabels[savedAuthType]} para {authTypeLabels[authType]}. Informe a
          credencial nova: a credencial salva era do tipo anterior e não é reaproveitada.
        </Text>
      </Alert>
    ) : null;

  // Mesmo lugar e mesma forma do aviso de troca de tipo, que tem precedência
  // (`urlMoved` só vale com o tipo mantido). Protótipo aprovado 1796012808-76e5
  // (change mcp-url-credencial-por-papel, D4 e D5):
  // - Operador: continua visível depois de a credencial ser digitada, porque a causa
  //   continua verdadeira (D6 da change mcp-edicao-servidor-url);
  // - Admin: só com a credencial em branco. Digitada, "a credencial salva passa a ser
  //   usada" deixa de ser verdade (convenção 13).
  // Com OAuthClientCredentials, o aviso composto do protótipo aprovado 1796015944-5763, com a
  // lista do que mudou ("Mudou a URL de token e o client id."), pela mesma regra de papel
  // (change telas-mcp-oauth-client-credentials, D6).
  const credentialBlank = !form.values.credential.trim();
  const urlChangeWarning = !urlMoved ? null : keepsCredentialOnUrlChange ? (
    credentialBlank ? (
      <Alert color="yellow" mb={8} data-testid="url-change-kept-warning">
        <Text size="sm">
          {isOAuth
            ? `${rebind.text} Ao salvar, o client secret salvo passa a ser usado com os valores novos. Para usar outro secret, informe-o abaixo.`
            : isCustomHeader
              ? 'Mudou a Url do servidor MCP. Ao salvar, o token salvo passa a ser usado na Url nova. Para usar outro token, informe-o abaixo.'
              : 'Mudou a Url do servidor MCP. Ao salvar, a credencial salva passa a ser usada na Url nova. Para usar outra credencial, informe-a abaixo.'}
        </Text>
      </Alert>
    ) : null
  ) : (
    <Alert color="yellow" mb={8} data-testid="url-change-warning">
      <Text size="sm">
        {isOAuth
          ? `${rebind.text} Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca mantendo o salvo.`
          : isCustomHeader
            ? 'Mudou a Url do servidor MCP. Informe o token de novo: o token salvo não é reaproveitado com outra Url. Sem o token, um Admin pode fazer esta troca mantendo o salvo.'
            : 'Mudou a Url do servidor MCP. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url. Sem a credencial, um Admin pode fazer esta troca mantendo a salva.'}
      </Text>
    </Alert>
  );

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
          <SectionLabel>Autenticação</SectionLabel>

          <Radio.Group
            label="Tipo de autenticação"
            withAsterisk
            value={authType}
            onChange={(value) => form.setFieldValue('authType', value as McpServerAuthType)}
            error={fieldError('authType')}
          >
            <SimpleGrid type="container" cols={cardsColumns} spacing={12} mt={4}>
              {authTypeOrder.map((type) => (
                <RadioCardOption
                  key={type}
                  value={type}
                  title={authTypeLabels[type]}
                  description={authTypeDescriptions[type]}
                />
              ))}
            </SimpleGrid>
          </Radio.Group>

          {/* Afirmação estrutural sobre outro app (convenção 13), lida em
              apps/api/src/Buteco.Api/McpServers/Entities/McpServer.cs:74-76
              (o update apaga a credencial quando o tipo vai para None).
              GATILHO: o update deixar de limpar a credencial ao ir para None
              torna "é apagada" falsa. */}
          {typeChanged && authType === 'None' && (
            <Alert color="yellow" data-testid="credential-removal-warning">
              <Text size="sm">
                Ao salvar, a credencial atual ({authTypeLabels[savedAuthType]}) é apagada. Ela não
                fica guardada sem uso.
              </Text>
            </Alert>
          )}

          {isCustomHeader && (
            <TextInput
              label="Nome do header"
              description="O header em que o serviço espera o token, como está na documentação dele."
              placeholder="X-API-TOKEN"
              withAsterisk
              autoComplete="off"
              spellCheck={false}
              styles={monospaceInput}
              {...form.getInputProps('authHeaderName')}
              error={fieldError('authHeaderName')}
            />
          )}

          {/* Campos do tipo OAuth, na ordem do protótipo aprovado 1796015944-5763: URL de token,
              Client ID, Client secret (o campo abaixo), Escopo, Audiência, a forma de
              autenticação do cliente e o envio do resource (change
              telas-mcp-oauth-client-credentials, D4). */}
          {isOAuth && (
            <>
              <TextInput
                label="URL de token"
                description="O endpoint do servidor de autorização que emite o token, como está na documentação do serviço. Só https."
                placeholder="https://auth.exemplo.com/oauth/token"
                withAsterisk
                autoComplete="off"
                spellCheck={false}
                styles={monospaceInput}
                {...form.getInputProps('oauthTokenUrl')}
                error={fieldError('oauthTokenUrl')}
              />
              <TextInput
                label="Client ID"
                description="O identificador do cliente emitido pelo serviço. Não é segredo: aparece no detalhe do servidor."
                placeholder="buteco-agentes"
                withAsterisk
                autoComplete="off"
                spellCheck={false}
                styles={monospaceInput}
                {...form.getInputProps('oauthClientId')}
                error={fieldError('oauthClientId')}
              />
            </>
          )}

          {authType !== 'None' && (
            <PasswordField
              label={isOAuth ? 'Client secret' : isCustomHeader ? 'Token' : 'Credencial'}
              placeholder={
                keepsSavedCredential
                  ? isOAuth
                    ? 'Deixe em branco para manter o client secret atual'
                    : 'Deixe em branco para manter a credencial atual'
                  : isOAuth
                    ? 'Client secret'
                    : 'Credencial de acesso'
              }
              description={
                keepsSavedCredential
                  ? isOAuth
                    ? 'Deixe em branco para manter o client secret atual.'
                    : 'Deixe em branco para manter a credencial atual.'
                  : isOAuth
                    ? 'Enviado cifrado (AES-GCM) e nunca retorna na API.'
                    : 'Enviada cifrada (AES-GCM) e nunca retorna na API.'
              }
              withAsterisk={!keepsSavedCredential}
              // O aviso de troca de tipo fica DENTRO do campo, entre a descrição
              // e a caixa: a descrição do Mantine é um <p>
              // (InputDescription.mjs:34), que não pode conter o Alert.
              inputContainer={(children) => (
                <>
                  {typeChangeWarning}
                  {urlChangeWarning}
                  {children}
                </>
              )}
              {...form.getInputProps('credential')}
              error={fieldError('credential')}
            />
          )}

          {isOAuth && (
            <>
              <TextInput
                label="Escopo"
                description="Opcional. Um ou mais escopos separados por espaço. Em branco, o pedido de token vai sem escopo."
                placeholder="mcp:read mcp:tools"
                autoComplete="off"
                spellCheck={false}
                styles={monospaceInput}
                {...form.getInputProps('oauthScope')}
                error={fieldError('oauthScope')}
              />
              <TextInput
                label="Audiência"
                description="Opcional. Vai no parâmetro audience do pedido de token. Preencha se o servidor de autorização exigir."
                placeholder="https://api.exemplo.com"
                autoComplete="off"
                spellCheck={false}
                styles={monospaceInput}
                {...form.getInputProps('oauthAudience')}
                error={fieldError('oauthAudience')}
              />
              <Radio.Group
                label="Como o cliente se autentica no endpoint de token"
                withAsterisk
                value={form.values.oauthClientAuthMethod}
                onChange={(value) =>
                  form.setFieldValue('oauthClientAuthMethod', value as McpOAuthClientAuthMethod)
                }
                error={fieldError('oauthClientAuthMethod')}
              >
                <SimpleGrid type="container" cols={cardsColumns} spacing={12} mt={4}>
                  {clientAuthMethodOptions.map((option) => (
                    <RadioCardOption
                      key={option.value}
                      value={option.value}
                      title={option.title}
                      description={option.description}
                    />
                  ))}
                </SimpleGrid>
              </Radio.Group>
              <Checkbox
                label="Enviar o parâmetro resource no pedido de token"
                description="Ligado por padrão, como pede a especificação MCP. Desligue se o servidor de autorização recusar o parâmetro."
                {...form.getInputProps('oauthSendResource', { type: 'checkbox' })}
                error={fieldError('oauthSendResource')}
              />
            </>
          )}

          {/* Afirmação estrutural sobre outro app (convenção 13), lida em
              apps/api/src/Buteco.Api/McpServers/Connectivity/McpConnectionTester.cs:126-140
              e apps/workers/src/Buteco.Workers/Mcp/McpTransportFactory.cs:68-82:
              os dois montam `AdditionalHeaders` com `[nome] = credencial`, cru,
              sem prefixo e sem Authorization (BearerToken é o único que monta
              `Authorization: Bearer` com a credencial digitada), e o SDK manda
              AdditionalHeaders em toda requisição da sessão (medido na V1 de
              openspec/changes/archive/2026-10-18-mcp-autenticacao-header-customizado/design.md).
              Vale também para as descrições dos cartões BearerToken e
              CustomHeader acima. GATILHO: a montagem do header mudar em
              qualquer dos dois apps torna esta caixa falsa. O tipo OAuth tem a
              caixa própria (OAuthTokenFlowPreview). O valor do token nunca entra
              aqui (decisão 2 do dono na #168). */}
          {isCustomHeader && (
            <Box
              px="sm"
              py={10}
              bg="var(--buteco-surface-subtle)"
              style={{
                borderRadius: 'var(--mantine-radius-sm)',
                border: '1px solid var(--mantine-color-default-border)',
              }}
              data-testid="credential-preview"
            >
              <Stack gap={5}>
                <Text size="xs" c="dimmed">
                  Como a credencial sai em cada requisição ao servidor
                </Text>
                <Text size="sm" ff="monospace" style={{ wordBreak: 'break-all' }}>
                  {form.values.authHeaderName.trim() || '<nome do header>'}: ••••••••
                </Text>
                <Text size="xs" c="dimmed">
                  O valor vai como foi digitado, sem prefixo. Authorization não é enviado.
                </Text>
              </Stack>
            </Box>
          )}

          {isOAuth && (
            <OAuthTokenFlowPreview
              url={form.values.url}
              tokenUrl={form.values.oauthTokenUrl}
              clientId={form.values.oauthClientId}
              scope={form.values.oauthScope}
              audience={form.values.oauthAudience}
              clientAuthMethod={form.values.oauthClientAuthMethod}
              sendResource={form.values.oauthSendResource}
            />
          )}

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
