import type { ReactNode } from 'react';
import type { GetInputPropsReturnType } from '@mantine/form';
import { Alert, Box, Checkbox, Radio, SimpleGrid, Stack, Text, TextInput } from '@mantine/core';
import { PasswordField } from '../forms/PasswordField';
import { RadioCardOption } from '../forms/RadioCardOption';
import { SectionLabel } from '../data/SectionLabel';
import { authTypeLabels } from './authTypeLabels';
import { OAuthTokenFlowBox } from './OAuthTokenFlowBox';
import {
  destinationMovedOf,
  keepsSavedCredentialOf,
  rebindOf,
  savedAuthTypeOf,
  typeChangedOf,
  type OutboundAuthContext,
} from './outboundAuthRules';
import type {
  OAuthClientAuthMethod,
  OutboundAuthField,
  OutboundAuthType,
  OutboundAuthValues,
} from './types';

// O bloco de autenticação de saída do formulário, comum ao servidor MCP e à Ferramenta (change
// telas-catalogo-de-ferramentas, D1; convenção 2: a Ferramenta é o segundo consumidor real). Saiu do
// McpServerForm sem mudar marcação, ordem nem texto: as frases que dependem do consumidor vêm de
// `context.texts`, declaradas por inteiro em cada feature. O teste de conexão (botão, notas e
// resultado) NÃO entra aqui: os dois consumidores têm regras diferentes para ele.
//
// O bloco não conhece o formulário do consumidor por tipo concreto: recebe os valores e as três funções
// de que precisa. Nada aqui pergunta qual é o consumidor; se precisar, a extração está errada (regra de
// parada da change).
export interface OutboundAuthFieldsProps {
  values: OutboundAuthValues;
  getInputProps: (
    field: OutboundAuthField,
    options?: { type: 'checkbox' },
  ) => GetInputPropsReturnType;
  // Os dois controles de cartões, que não passam pelo getInputProps.
  onAuthTypeChange: (value: OutboundAuthType) => void;
  onClientAuthMethodChange: (value: OAuthClientAuthMethod) => void;
  fieldError: (field: OutboundAuthField) => ReactNode;
  context: OutboundAuthContext;
  // A URL de token travada, com a nota no lugar da descrição: a Ferramenta para quem não é Admin (D2).
  tokenUrlLockedNote?: string;
  // O cartão OAuth desabilitado, com a nota: a Ferramenta para quem não é Admin, fora do OAuth (D2).
  oauthCardDisabledNote?: string;
}

// Descrições dos cartões. As de Bearer, de header customizado e de OAuth afirmam como apps/api e
// apps/workers montam o header — ver os comentários das caixas de prévia abaixo, que valem para estas
// frases também.
const authTypeDescriptions: Record<OutboundAuthType, string> = {
  None: 'O servidor não exige credencial.',
  BearerToken: 'Envia o token em Authorization: Bearer.',
  CustomHeader: 'Envia o token no header que o serviço exige, como X-API-TOKEN.',
  OAuthClientCredentials:
    'Obtém o token com client id e secret e o envia em Authorization: Bearer.',
};

const authTypeOrder: OutboundAuthType[] = [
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

const clientAuthMethodOptions: {
  value: OAuthClientAuthMethod;
  title: string;
  description: string;
}[] = [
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

export function OutboundAuthFields({
  values,
  getInputProps,
  onAuthTypeChange,
  onClientAuthMethodChange,
  fieldError,
  context,
  tokenUrlLockedNote,
  oauthCardDisabledNote,
}: OutboundAuthFieldsProps) {
  const { authType } = values;
  const { texts } = context;
  const savedAuthType = savedAuthTypeOf(context);
  const isCustomHeader = authType === 'CustomHeader';
  const isOAuth = authType === 'OAuthClientCredentials';
  const typeChanged = typeChangedOf(context, values);
  const urlMoved = destinationMovedOf(context, values);
  const rebind = rebindOf(context, values);
  const keepsSavedCredential = keepsSavedCredentialOf(context, values);
  const keepsOnMove = context.keepsCredentialOnDestinationChange;

  // Afirmação estrutural sobre outro app (convenção 13): a regra de OutboundCredentialBinding em
  // apps/api/src/Buteco.Api/OutboundAuth (o tipo trocado tira a credencial salva de uso, e sem
  // credencial para o tipo novo a API responde 400 antes de salvar). GATILHO: a API voltar a manter a
  // credencial na troca entre tipos com credencial torna "não é reaproveitada" falsa.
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
  // - quem não mantém a credencial: continua visível depois de a credencial ser digitada, porque a
  //   causa continua verdadeira (D6 da change mcp-edicao-servidor-url);
  // - quem mantém (o Admin): só com a credencial em branco. Digitada, "a credencial salva passa a ser
  //   usada" deixa de ser verdade (convenção 13).
  // Com OAuthClientCredentials, o aviso composto do protótipo aprovado 1796015944-5763, com a lista do
  // que mudou ("Mudou a URL de token e o client id."), pela mesma regra de papel (change
  // telas-mcp-oauth-client-credentials, D6).
  const credentialBlank = !values.credential.trim();
  const requiredText = isCustomHeader
    ? texts.urlChangedRequired?.token
    : texts.urlChangedRequired?.credential;
  const urlChangeWarning = !urlMoved ? null : keepsOnMove ? (
    credentialBlank ? (
      <Alert color="yellow" mb={8} data-testid="url-change-kept-warning">
        <Text size="sm">
          {isOAuth
            ? `${rebind.text} Ao salvar, o client secret salvo passa a ser usado com os valores novos. Para usar outro secret, informe-o abaixo.`
            : isCustomHeader
              ? texts.urlChangedKept.token
              : texts.urlChangedKept.credential}
        </Text>
      </Alert>
    ) : null
  ) : isOAuth || requiredText ? (
    <Alert color="yellow" mb={8} data-testid="url-change-warning">
      <Text size="sm">
        {isOAuth ? `${rebind.text} ${texts.oauthRebindRequiredTail}` : requiredText}
      </Text>
    </Alert>
  ) : null;

  return (
    <>
      <SectionLabel>Autenticação</SectionLabel>

      <Radio.Group
        label="Tipo de autenticação"
        withAsterisk
        value={authType}
        onChange={(value) => onAuthTypeChange(value as OutboundAuthType)}
        error={fieldError('authType')}
      >
        <SimpleGrid type="container" cols={cardsColumns} spacing={12} mt={4}>
          {authTypeOrder.map((type) => {
            const disabled = type === 'OAuthClientCredentials' && !!oauthCardDisabledNote;
            return (
              <RadioCardOption
                key={type}
                value={type}
                title={authTypeLabels[type]}
                description={authTypeDescriptions[type]}
                disabled={disabled}
                note={disabled ? oauthCardDisabledNote : undefined}
              />
            );
          })}
        </SimpleGrid>
      </Radio.Group>

      {/* Afirmação estrutural sobre outro app (convenção 13): OutboundCredentialBinding em
          apps/api/src/Buteco.Api/OutboundAuth (o tipo None apaga a credencial).
          GATILHO: o update deixar de limpar a credencial ao ir para None
          torna "é apagada" falsa. */}
      {typeChanged && authType === 'None' && (
        <Alert color="yellow" data-testid="credential-removal-warning">
          <Text size="sm">
            Ao salvar, a credencial atual ({authTypeLabels[savedAuthType]}) é apagada. Ela não fica
            guardada sem uso.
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
          {...getInputProps('authHeaderName')}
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
            description={
              tokenUrlLockedNote ??
              'O endpoint do servidor de autorização que emite o token, como está na documentação do serviço. Só https.'
            }
            placeholder="https://auth.exemplo.com/oauth/token"
            withAsterisk
            autoComplete="off"
            spellCheck={false}
            styles={monospaceInput}
            {...getInputProps('oauthTokenUrl')}
            disabled={!!tokenUrlLockedNote}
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
            {...getInputProps('oauthClientId')}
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
          {...getInputProps('credential')}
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
            {...getInputProps('oauthScope')}
            error={fieldError('oauthScope')}
          />
          <TextInput
            label="Audiência"
            description="Opcional. Vai no parâmetro audience do pedido de token. Preencha se o servidor de autorização exigir."
            placeholder="https://api.exemplo.com"
            autoComplete="off"
            spellCheck={false}
            styles={monospaceInput}
            {...getInputProps('oauthAudience')}
            error={fieldError('oauthAudience')}
          />
          <Radio.Group
            label="Como o cliente se autentica no endpoint de token"
            withAsterisk
            value={values.oauthClientAuthMethod}
            onChange={(value) => onClientAuthMethodChange(value as OAuthClientAuthMethod)}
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
            description={texts.resourceDescription}
            {...getInputProps('oauthSendResource', { type: 'checkbox' })}
            error={fieldError('oauthSendResource')}
          />
        </>
      )}

      {/* Afirmação estrutural sobre outros apps (convenção 13): o servidor MCP (apps/api,
          McpServers/Connectivity, e apps/workers, Mcp/McpTransportFactory) e a Ferramenta (apps/workers,
          HttpTools/HttpToolInvoker, e libs/HttpToolContract) montam o header customizado com
          `[nome] = credencial`, cru, sem prefixo e sem Authorization (BearerToken é o único que monta
          `Authorization: Bearer` com a credencial digitada); medido para o MCP na V1 de
          openspec/changes/archive/2026-10-18-mcp-autenticacao-header-customizado/design.md e para a
          Ferramenta na spec http-tool-execution ("Header customizado"). Vale também para as descrições
          dos cartões BearerToken e CustomHeader acima. GATILHO: a montagem do header mudar em qualquer
          dos apps torna esta caixa falsa. O tipo OAuth tem a caixa própria (OAuthTokenFlowBox). O valor
          do token nunca entra aqui (decisão 2 do dono na #168). */}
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
              {values.authHeaderName.trim() || '<nome do header>'}: ••••••••
            </Text>
            <Text size="xs" c="dimmed">
              O valor vai como foi digitado, sem prefixo. Authorization não é enviado.
            </Text>
          </Stack>
        </Box>
      )}

      {isOAuth && (
        <OAuthTokenFlowBox
          url={values.url}
          tokenUrl={values.oauthTokenUrl}
          clientId={values.oauthClientId}
          scope={values.oauthScope}
          audience={values.oauthAudience}
          clientAuthMethod={values.oauthClientAuthMethod}
          sendResource={values.oauthSendResource}
          texts={texts.tokenFlow}
        />
      )}
    </>
  );
}
