**Issue:** #342

## Why

Não há onde cadastrar uma API REST: hoje a única ação externa de um agente é um servidor MCP
(#340). Esta é a fatia 1 da #340, a primeira visível: o catálogo de **Ferramentas** (`HttpTool`)
no `apps/api`, sobre as regras de autenticação de saída que a #341 tirou do domínio MCP
(`41c0d09`). Operações, vínculo, execução e telas ficam para #343, #344, #345 e #347.

## What Changes

- **Entidade `HttpTool`** (`apps/api`), tabela `http_tools` com migração: nome, descrição (só
  para o operador), URL base, tipo de autenticação e os campos de cada tipo, credencial cifrada,
  timeout padrão (15 s) e limite da resposta ao modelo (8.000 caracteres), ativa ou inativa.
- **Rotas** `/http-tools`: criar, listar, detalhar, editar, ativar e desativar; teste de token
  OAuth da configuração não salva e da Ferramenta salva. Sem `DELETE`: a Ferramenta só se
  desativa (critério da #108, design D6).
- **Autenticação**: as quatro opções do MCP, pelas regras de `OutboundAuth/`, com a credencial só
  de escrita e presa ao destino, inclusive a exceção do Admin da #324. O `resource` do OAuth vem
  desligado por padrão (`defaultSendResource: false`).
- **V2 da #340**: cadastrar uma Ferramenta, ou alterar a URL base ou a URL de token, é só do
  Admin pelo papel gravado; o Operador recebe `403` e nada é gravado. O motivo é registrado
  citando o advisory `GHSA-3j3v-pm5v-5jqv` só pelo identificador.
- **Destino**: todo pedido de saída desta fatia (o de token) passa pelo `GuardedConnect`, com as
  opções de `Mcp:Destinations` (D3 da #340).
- **D7 da #341**: o cliente de token do `apps/api` sai do domínio MCP para `OutboundAuth/`, com um
  enum de motivos neutro. O MCP continua com os mesmos motivos e as mesmas mensagens; a
  Ferramenta ganha um enum de fio próprio, `HttpToolTokenTestFailureReason`, com teste de
  serialização no `apps/api`; o acordo com o painel nasce com a tela (#347).
- **Dívidas de nome que a Ferramenta tocaria**: o pedido de token da Ferramenta sai por um
  `HttpClient` próprio (`"HttpToolOAuthToken"`), e o prefixo `Mcp-` deixa de ser reservado no
  header da Ferramenta (continua no MCP). O resto fica como dívida registrada.
- **Chave de cifra própria** (`HttpTools:CredentialEncryptionKey`), com checagem de boot no
  `apps/api` (convenção 8, R9 da #342). **BREAKING (implantação):** o `apps/api` deixa de subir
  sem a chave nova; o `.env.prod` ganha `HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY`, repassada ao `api`
  pelo `docker-compose.prod.yml` (a #336 mostrou que variável fora do `environment:` não chega), com
  entrada BREAKING no `CHANGELOG.md` e item de homologação no contêiner.
- **`RoleRoutes`**: linhas novas, conferidas no boot pela checagem que já existe.

## Capabilities

### New Capabilities

- `http-tool-catalog`: o cadastro de Ferramentas no `apps/api`: campos, autenticação e
  credencial, quem altera a URL base e a URL de token, ativar e desativar, teste de token OAuth e
  os motivos dele, destino das conexões, chave de cifra e a checagem de boot dela.

### Modified Capabilities

- `route-roles`: a matriz do `apps/api` ganha as rotas de `/http-tools`, com a criação e o teste
  de token não salvo só do Admin.
- `server-deployment`: o nginx do stack encaminha o prefixo `/http-tools` ao `apps/api` (achado no
  fechamento pelo `NginxRouteCoverageTests`: sem o bloco, a rota cairia no fallback do SPA, como o
  `/applications` da #268).

`panel-roles` **não** muda nesta change: ela descreve só o `apps/frontend`, que não é tocado aqui
(a tela é a #347). O motivo está no design (D12).

## Impact

- **`apps/api`**: pasta nova `HttpTools/` (entidade, comandos, consultas, endpoints, cifra,
  tester de token); `OutboundAuth/` recebe o cliente de token que hoje está em
  `McpServers/OAuth/`, e `OutboundAuthHeaderRules.ValidateHeaderName` ganha o parâmetro do
  prefixo `Mcp-`; `McpConnectionTester` passa a chamar o cliente movido sem mudar motivo nem
  mensagem; `Auth/RoleRoutes.cs`; `Program.cs` (cifra, `HttpClient` do token, checagem de boot);
  `Infrastructure/AppDbContext.cs` e uma migração.
- **Configuração e implantação**: `appsettings.Development.json`, `.env.example`,
  `docker-compose.prod.yml` (serviço `api`), `.env.prod.example`, `docs/configuration.md`,
  `docs/deployment.md` e `CHANGELOG.md` (BREAKING) com a chave nova.
- **Testes**: `apps/api/tests` (novos e os do cliente de token movido, só por nome);
  `tests/InboxOrchestratorRoundTrip.Tests` e `tests/ApiConnectorsRoundTrip.Tests` sobem o
  `apps/api` e precisam da chave nova.
- **`apps/frontend/deploy/nginx.conf`**: `http-tools` no bloco de prefixos do `apps/api`. Nenhum
  código de tela muda.
- **Não tocados**: `apps/workers` (o espelho é da #345), o código do `apps/frontend` (#347), `libs/`.
