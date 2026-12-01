**Issue:** #310 (a tela do tipo `OAuthClientCredentials`; depende da #161, no `main` em `f288f11`, o
merge do PR #331). Protótipo aprovado pelo dono: canvas
https://claude.ai/artifact/LRznsvYJ5CspQVpxMts3PK, versão `1796015944-5763`.

## Why

O backend do tipo de autenticação OAuth 2.0 client credentials está mesclado (#161, change arquivada
`openspec/changes/archive/2026-11-30-mcp-autenticacao-oauth-client-credentials/`), e a tela não o
conhece. Hoje, um servidor `OAuthClientCredentials` criado pela API:

- aparece com o rótulo do tipo **vazio** na tabela e no card de configuração
  (`apps/frontend/src/features/mcp-servers/utils/authTypeLabels.ts:12-16` não tem a chave);
- **não é salvo** pelo formulário de edição, que não envia os campos OAuth, e a API responde 400 em
  `oauthTokenUrl` e `oauthClientId`;
- mostra os seis motivos de falha novos **sem explicação**
  (`ConnectionTestResultAlert.tsx:23-38` não tem as chaves, e a frase sai vazia).

E ninguém cadastra o tipo pelo painel. A #161 deixou essa janela registrada (D13 do design dela) e a
fecha com esta change.

## What Changes

Tudo em **`apps/frontend`**. Nenhuma linha de `apps/api`, `apps/workers` nem `libs/`.

- **Tipos e contrato:** o tipo `OAuthClientCredentials`, os seis campos de fio (`oauthTokenUrl`,
  `oauthClientId`, `oauthScope`, `oauthClientAuthMethod`, `oauthAudience`, `oauthSendResource`) e os
  seis motivos de falha (`TokenEndpointBlocked`, `TokenEndpointUnavailable`, `OAuthClientRejected`,
  `TokenRequestRejected`, `TokenResponseInvalid`, `AccessTokenRejected`). Motivo que a tela não
  conhece passa a mostrar o texto neutro que já existe, e não uma frase vazia (`design.md`, D2).
- **Formulário, criação:** quatro tipos em cartões com radio, em duas colunas; com OAuth, os campos
  na ordem do protótipo (URL de token, Client ID, Client secret, Escopo, Audiência, a forma de
  autenticação do cliente em dois cartões e a caixa "Enviar o parâmetro resource no pedido de
  token"), com Basic e o `resource` ligados por padrão. A tela valida só a obrigatoriedade; o formato
  é da API, que devolve 400 no campo (D3, D4, D5).
- **Formulário, edição, por papel:** secret em branco mantém o salvo. Mudar a Url do servidor MCP, a
  URL de token ou o client id mostra o aviso composto do protótipo: para o **Admin**, o secret
  continua opcional e o aviso some quando ele é digitado; para o **Operador**, o secret fica
  obrigatório e o aviso continua. O "Testar conexão" fica desabilitado com a frase de cada papel. A
  comparação é a mesma da API, pela lista de `urlChanged.ts`, sem lista nova (D6).
- **Troca de tipo** para OAuth e de OAuth para os outros, com os avisos que já existem (D7).
- **Teste de conexão:** o não salvo leva os seis campos; o salvo usa a configuração gravada, com a
  nota do protótipo; os seis motivos ganham a orientação do quadro `Testes`, e a linha de detalhe
  continua sendo a `message` da API (D8).
- **Detalhe, tabela e card:** o rótulo "OAuth (client credentials)" e a configuração OAuth em claro,
  com o secret sempre mascarado (D9).
- **A caixa do tipo OAuth** ("como o token é obtido e enviado", em dois passos) e o comentário de
  `McpServerForm.tsx:502-514`, cuja cláusula sobre a #161 deixou de valer (D10).

**Pendente do dono antes do apply:** três divergências do protótipo (`design.md`, "Divergências do
protótipo", DP1 a DP3) e as questões abertas.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `mcp-server-catalog-ui`: "Cadastro de servidor MCP pela interface" passa a quatro tipos em duas
  colunas; "Detalhe de servidor MCP", "Edição de servidor MCP pela interface" e "Teste de conexão
  exibido inline na interface" passam a conhecer o tipo OAuth; seis requisitos novos descrevem os
  campos, a caixa, a edição por papel, o teste de conexão, o detalhe e a orientação dos seis motivos.

## Impact

- **apps/frontend:** `features/mcp-servers/` (tipos, cliente da API, rótulos, `connectionTestMode`,
  um utilitário novo `oauthRebind.ts`, o formulário, o alerta de resultado, o card, as páginas de
  edição e de detalhe) e o comentário da permissão em `auth/roles.ts`. Nenhuma dependência nova.
- **Contrato da API:** nenhum. A tela passa a usar campos e motivos que a #161 já serve.
- **apps/api, apps/workers, libs/:** nenhuma mudança. `urlChanged.ts` **não** é alterado, e o teste
  de acordo da lib que o lê (`libs/OutboundDestinations.Tests/EdgeSpaceListAgreementTests.cs:15`)
  continua guardando a lista única.
- **Deploy:** só o `apps/frontend`, sem migração e sem ordem com outro app.
- **Versão:** nenhuma etapa. A entrada fica em `[Unreleased]`.
