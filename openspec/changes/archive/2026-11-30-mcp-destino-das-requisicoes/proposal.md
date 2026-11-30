**Issue:** #320 (e #317, #318: ver "Escopo")

## Why

As requisições que a plataforma faz a servidores MCP, no `apps/api` (teste de
conexão, re-teste, descoberta de tools, vínculo de tools a um agente) e no
`apps/workers` (execução), não têm política de destino. O achado está registrado no
advisory privado `GHSA-3j3v-pm5v-5jqv` (componentes: `apps/api`, cadastro e teste
de servidor MCP; `apps/workers`, execução), e esta change o corrige, com origem na
issue pública neutra #320. Pela exceção de segurança da convenção 23, os artefatos
descrevem cada regra como comportamento e não trazem reprodução.

A correção vem depois da `mcp-edicao-servidor-url` (#316) e antes do apply da
`mcp-autenticacao-oauth-client-credentials` (#161), que herda a política daqui
(decisão do dono, 25/11/2026).

## What Changes

- **Formato da URL (#317).** `POST /mcp-servers`, `PUT /mcp-servers/{id}` e
  `POST /mcp-servers/test` respondem 400 em `url` para valor que não seja URI
  absoluta `http` ou `https`, ou que tenha usuário e senha. O 500 do teste não
  salvo com URL inválida deixa de existir. A Url é aparada nas pontas, pela mesma lista
  de espaços da regra de edição da #316, antes da validação, e é gravada e usada aparada;
  uma linha salva antes, com espaço nas pontas, é aparada na leitura (D15).
- **Destino na hora da conexão.** Toda conexão a servidor MCP, nos dois apps, passa
  por uma guarda sobre o **IP resolvido**, no momento de abrir o socket, e conecta
  no IP que foi conferido. Endereços de metadados de nuvem, link-local, multicast,
  reservados e não especificados são **sempre** recusados. `localhost` e loopback
  são recusados por padrão (permitidos em desenvolvimento); rede privada é
  permitida por padrão, com opção para restringir.
- **Redirect.** Nenhum redirect é seguido, nos quatro tipos de autenticação. A
  falha orienta a cadastrar a URL final.
- **Resultado do teste sem conteúdo da resposta.** O teste de conexão, a descoberta
  de tools e o vínculo de tools devolvem o motivo e um texto fixo, com o status
  HTTP quando houver. Nada do corpo da resposta, nem a mensagem da exceção.
- **Motivos novos** no resultado do teste: `DestinationBlocked`, `RedirectRefused`
  e `UnexpectedResponse`. É contrato com o frontend, que ganha a orientação de cada
  um (protótipo, portão 0.3).
- **Log do `apps/workers` (#318).** A falha de conexão e de `tools/list` é logada
  sem a mensagem da exceção: tipo, status HTTP e categoria de rede.
- **Configuração** nova nos dois apps: `Mcp:Destinations:AllowLoopback` (padrão
  `false`, `true` em `appsettings.Development.json`) e
  `Mcp:Destinations:AllowPrivateNetwork` (padrão `true`, com a recomendação de
  desligar quando não houver servidor MCP interno).
- **Guarda da falha de tool:** a execução já não entrega ao modelo o corpo de uma
  resposta de erro do `tools/call` (medido); um teste passa a garantir isso.
- **BREAKING (comportamento, para quem opera):**
  - servidor MCP que hoje só funciona por redirect passa a falhar com
    `RedirectRefused`, até a URL final ser cadastrada;
  - o proxy do ambiente (`HTTP_PROXY`, `HTTPS_PROXY`) é ignorado nas conexões a
    servidores MCP: uma instalação que só sai à internet por proxy deixa de
    alcançar servidores MCP externos;
  - servidor MCP cadastrado em `localhost` ou loopback passa a falhar com
    `DestinationBlocked` fora do desenvolvimento.

## Escopo

- **Fecha:** #320, #317 e #318 (`Closes` das três; decisão do dono, 29/11/2026).
- **Fora do escopo:** a autenticação OAuth e a URL de token (#161, que herda a
  política, D13); a validação visual da tela (protótipo, portão 0.3); a issue
  #314.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `mcp-server-catalog`: formato da URL; destino, redirect e resultado sem conteúdo
  da resposta nas conexões do `apps/api`.
- `mcp-tool-execution`: destino, redirect e log sem conteúdo da resposta nas
  conexões do `apps/workers`, e a falha de chamada de tool sem conteúdo da resposta
  no que chega ao modelo.
- `mcp-server-catalog-ui`: orientação dos três motivos novos e erro do formato da
  URL.

## Impact

- `libs/OutboundDestinations` (novo): a classificação de endereço e a fábrica do
  `ConnectCallback`, uma só para os dois apps (D3).
- `apps/api`: `McpConnectionTester`, o registro do `HttpClient` dele no
  `Program.cs`, `McpConnectionTestFailureReason`, `McpServerEndpoints`
  (validação da URL), options.
- `apps/workers`: `McpTransportFactory`, `McpToolSetResolver`, options, e um teste
  da montagem da execução (`AgentExecutionService`).
- `apps/frontend`: `McpConnectionTestFailureReason`, `ConnectionTestResultAlert`,
  o erro do campo Url.
- `appsettings.Development.json` dos dois apps; os Dockerfiles de `apps/api`,
  `apps/workers` e `deploy/migrate` (a lib nova).
- Docs: `docs/configuration.md`, `docs/deployment.md`, `docs/conventions.md`,
  `docs/architecture.md`, `docs/development.md`, `CHANGELOG.md`, `02`. Compose: nada
  muda.
- Entra na `main` com a entrada em `[Unreleased]` do `CHANGELOG`, e sai na versão que o
  dono decidir fechar; o advisory é publicado pelo dono depois dessa versão implantada
  (D12).
