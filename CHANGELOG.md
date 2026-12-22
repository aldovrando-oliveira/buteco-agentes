# Changelog

Todas as mudanças relevantes deste projeto são registradas aqui.

O formato segue [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/) e
o versionamento segue
[Versionamento Semântico](https://semver.org/lang/pt-BR/).

> A **1.0.0** é a primeira versão e reúne tudo o que foi construído até aqui: os agentes, os provedores de IA,
> as ferramentas MCP, a delegação entre agentes, os canais de mensagem, as bases de conhecimento, os insights, o
> protocolo A2A, as aplicações externas e o acesso (o emissor de identidade, os usuários, os papéis e a entrada
> pelo Google), e não só as entregas M1, M2 e M3.

---

## [Unreleased]

### Added

- **Roteiros de medição de suítes versionados em `scripts/medicao/`** (#383, F4-0 da #357). Rodada, série, guarda
  pela convenção 15 com a tabela de defeitos em JSON, comparação por nome e levantamento de ignorados, para as 12
  suítes do repositório e sem caminho pessoal. O veredito ganhou `VAZIA` (nenhum caso executado nunca aprova), a
  contagem de ignorados, a opção `--ignorado-reprova` e um código de saída por veredito (6 reprovada, 7 ignorado,
  8 inconclusiva, 9 vazia). Também a seção "Medição de suítes" no `docs/development.md`.

### Changed

- **As classes `[MCP]` do `apps/api` no servidor Postgres compartilhado** (#378). Só testes, com uma mudança de
  produção só de lugar.
  - **A suíte do `apps/api` sobe 1 Postgres**, e não 25. As fixtures das Ferramentas e do MCP trocam o contêiner
    próprio pelo banco do template. As 2 classes de migração vão para o banco vazio do servidor compartilhado.
  - **Sem host nem banco:** a `McpServerRestrictedDestinationTests` e 8 métodos da `McpServerDestinationTests` compõem
    o testador de conexão MCP pelo registro real. O registro do cliente saiu do `Program.cs` para
    `McpConnectionTesterHttpClient.Add`, sem mudança de comportamento.
  - **Saem:** a fixture de contêiner próprio do api, a da coleção de migração com contêiner próprio e o teste de apoio
    da exceção.
  - **O inventário de testes** fica sem nenhuma classe `[MCP]`.
- **A trilha da #352 fechada: todos os testes do repositório passam, sem erro e sem ignorado** (#389, F4d da #357;
  fecha a #357 e a #381). Só registro, sem mudança de código nem de teste.
  - **A rodada completa** das 12 suítes (.NET, `apps/frontend` e `scripts/`) em `41d2b1e`: todas com código 0 e zero
    ignorados, 7.876 casos, pelo `scripts/medicao/rodada.sh --ignorado-reprova`.
  - **A rodada anterior**, em `88c763f`, reprovou no `apps/inbox`. A causa foi corrigida na #61, e a rodada nova correu
    sobre a `main` corrigida, sem repetir a que reprovou.
- **Nenhum teste ignorado no `apps/api` nem no `apps/connectors`** (#384, F4b da #357).
  - **O plano do prune:** a `IdentityTokenPruneQueryPlanTests` deixa a asserção de tempo e o `Skip` sem
    `BUTECO_MEDICAO=1`. Ela passa a afirmar sempre a forma do plano das quatro consultas do prune e da revogação de
    tokens: os índices esperados e só os dois `Seq Scan` aceitos. Roda com 50.000 tokens, no servidor Postgres
    compartilhado.
  - **O Drive:** o teste manual contra o Drive real sai da suíte. No lugar dele, um caso sem rede cobre o content
    source composto pelo registro do host.
  - **Roteiros:** a medição de tempo e a conferência no Drive real ficam no `docs/development.md`.
- **Classes de lógica pura do `apps/api` fora do contêiner** (#385, F4a1 da #357). Só testes, sem mudança de
  produção.
  - **Sem host nem banco:** a `IdentityTokenLifetimesTests` lê as durações da composição do emissor, e a
    `UserStatusConversionTests` lê o conversor do modelo, sem conexão.
  - **No host compartilhado de composição:** `Cors`, `HealthCheck`, `NginxNavigationEndpointsWithoutProvider` e
    `ServiceTokenDelegatingHandler`, com o critério da coleção sem mudança.
  - **O card A2A sem o RabbitMQ:** a `AgentCardEndpointTests` sobe só o Postgres, e a URL esperada vem da url pública.
    A suíte do `apps/api` sobe um RabbitMQ a menos (2 → 1).
  - **Fica:** a `AgentCardSecuritySchemeTests`, por decisão do dono.
- **O último caso da #61: a falha forçada atinge só a consulta de candidatos da varredura** (#61, achado pela r1 da
  F4d, #389). Só testes, sem mudança de produção.
  - **A causa:** a falha era armada depois de a mensagem chegar e para qualquer comando sobre `pending_dispatches`.
    Com o arranjo mais longo que a janela de debounce, a própria varredura a consumia na reivindicação, como
    `DbUpdateException`, e o caso estourava o prazo.
  - **A correção:** o interceptor reconhece só a consulta de candidatos (o parâmetro `@cutoff`), e o caso arma antes de
    a mensagem chegar.
  - **O guarda:** com a varredura sem o `catch` da consulta de candidatos, o caso reprova 3/3.
  - **O teste de unidade do predicado** usa os textos de SQL que o EF gerou numa rodada real.
- **Os casos lentos do `apps/frontend` encurtados pela causa, e os prazos por medida** (#399, F4c4 da #357; fecha a
  #226). Só testes e configuração de teste, sem mudança de produção.
  - **As transições do Mantine** desligadas num lugar só, no `setup.ts` da suíte.
  - **A digitação colada** onde o caso não afirma comportamento por tecla.
  - **As novas tentativas do React Query na #226** continuam, sem espera entre elas.
  - **O `AgentToolsTab.httpTools`** espera o botão "Tentar novamente".
  - **O Vitest com 4 processos** (`maxWorkers: 4`), medido nesta máquina.
  - **Os prazos:** `testTimeout` e `hookTimeout` em 25 s, e `asyncUtilTimeout` em 5 s, com a origem registrada.
  - **O relatório dos casos mais lentos** em toda rodada, com aviso acima de 1/5 do prazo.
  - **O `guarda.py`** passa a rodar o frontend (`filt-frontend`).
  - **O `compare-trx.py`** passa a ler também o JUnit do Vitest.
  - **A renderização do `HttpToolOperationCreatePage`** ficou como débito técnico na #402.
- **Os prazos de relógio real dos testes .NET com folga medida** (#398, F4c3 da #357; fecha a #371). Só testes, sem
  mudança de produção.
  - **O início do login federado com o provedor mudo:** o teto passou a sair da medida, e a espera ganhou nome.
  - **A #371:** o teste do serviço de chaves do emissor espera o timer seguinte antes de avançar o relógio falso, no
    inbox e no connectors.
  - **Os dois casos do debounce da #61** deixaram de depender da janela de 300 ms em tempo real.
  - **Os auxiliares de espera** imprimem a linha `[prazo]`.
  - **O levantamento** de toda asserção e todo prazo de relógio real das suítes .NET está na change arquivada.
- **As duas intermitentes do `apps/api` da seção 2 da #381** (#388 e #232, F4c1 da #357). Só testes, sem mudança de
  produção.
  - **A captura do SQL emitido conta só a ação medida:** o fluxo da própria ação ou uma requisição HTTP. O
    aquecimento do emissor, em segundo plano, inflava a contagem da `SummaryQuery_CostDoesNotGrowWithNumberOfBases`
    com a CPU baixa. O guarda é a `EmittedSqlCaptureTests`.
  - **A `TwoFactorRequiredRenewalTests`** fecha por 30 rodadas completas seguidas do `api` sem reprovação. Depois da
    F2, ela não tem mais porta própria.
- **Prazo em toda chamada à VM e limite largo por suíte nos roteiros de medição** (#393, parte da #357).
  - Toda chamada à VM do Podman tem prazo de 30 s, pelo `scripts/medicao/vm.py`. Estourado ou com erro, o passo sai com
    11, "VM não respondeu", nunca `APROVADA`, e a rodada, a série e o guarda param com o motivo.
  - Cada suíte tem um limite largo (5× o máximo medido, piso de 10 min) em `scripts/medicao/limites-suite.txt`. Morta
    por ele, sai com 12, `LIMITE ESTOURADO`.
  - A precedência passa a 6, 7, 12, 9, 10, 11, 8. O `guarda.py` sai com 3 com contêiner de outro dono, como diz a
    tabela.
- **Os três guardas fracos e o caso do debounce que travava** (#387, F4c2 da #357). Só testes, sem mudança de produção.
  - A corrida das duas varreduras de indexação passa a ser forçada.
  - O caso da parada com duas execuções em voo roda sem o reset de sessão do pool.
  - Entra um caso para o detach do Contact no 23505.
  - Cada recepção da `DebounceSessionSerializationTests` tem prazo, medido.

  Cada um reprova 3/3 com o próprio defeito. O que antes travava vira falha nomeada.
- **Classes de lógica pura do `apps/inbox` e o caso do espelho sem banco** (#386, F4a2 da #357). Só testes, sem
  mudança de produção.
  - **Sem banco:** a `IssuerTokenSchemeSelectionTests` e a `IssuerTokenStartupValidationTests` sobem o host real com
    um endereço de banco que recusa conexão, sem a `PostgresOnlyFixture`.
  - **A espera das chaves sem banco:** as três fixtures do inbox ganham a opção `WithoutDatabase`, ligada só pela
    `FixtureIssuerKeysWaitTests`.
  - **O caso do espelho:** a `EnabledLlmModelsCrossAppCompatibilityTests` perde o `IAsyncLifetime`, e só o caso que
    lê pelo workers cria e descarta o próprio banco.
  - **Os mesmos nomes:** 371 casos no `inbox` e 27 no `rt-crossapp`, sem ignorados.

## [1.2.0] - 2026-12-11

### Added

- **Catálogo de Ferramentas no `apps/api`** (#342, fatia 1 da #340): APIs REST cadastradas para virar funções
  dos agentes. Rotas `/http-tools`: cadastrar, listar, ver, editar, ativar e desativar (sem exclusão), com as
  quatro autenticações do MCP (o `resource` do OAuth desligado por padrão), credencial cifrada e só de escrita,
  presa à URL base, timeout padrão de 1 a 30 s (15) e limite da resposta ao modelo de 1.000 a 20.000 caracteres
  (8.000). **Cadastrar uma Ferramenta, ou trocar a URL base ou a URL de token, é só do Admin** pelo papel
  gravado; o Operador recebe `403` e nada é gravado. O teste de token OAuth (`POST /http-tools/{id}/token-test`,
  e `POST /http-tools/token-test` só para o Admin) obtém o token sem devolvê-lo.
- **BREAKING (implantação): variável nova obrigatória `HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY`** (#342), a chave da
  credencial das Ferramentas (`HttpTools:CredentialEncryptionKey`), repassada ao `api` pelo
  `docker-compose.prod.yml`. **Sem ela o `api` não sobe**: a checagem de boot recusa a chave ausente, fora do
  formato (base64 de 32 bytes) ou igual a `MCP_CREDENTIAL_ENCRYPTION_KEY` ou às chaves do emissor, e a
  mensagem nomeia a chave. Gerar com `openssl rand -base64 32` e pôr no `.env.prod` **antes** de subir a
  versão; o passo a passo, com a conferência de que a variável chega ao contêiner, está em
  `docs/deployment.md`, "Chave da credencial das Ferramentas (#342)".
- **Operações das Ferramentas no `apps/api`** (#343, fatia 2 da #340): cada endpoint de uma Ferramenta vira uma
  função para o modelo. Rotas `/http-tools/{id}/operations`: cadastrar, listar, ver, editar e **excluir**, com
  verbo (`GET`, `POST`, `PUT` ou `PATCH`), path relativo que não troca o host da URL base, nome e descrição da
  função, parâmetros de path, query e header preenchidos pelo modelo ou com valor fixo, body em JSON Schema (o
  subconjunto do editor do painel) e timeout e limite da resposta opcionais por operação. O valor fixo pode ser
  **secreto**: cifrado, só de escrita e mascarado. A prévia "O que o agente vê"
  (`GET /http-tools/{id}/operations/{operationId}/preview` e `POST /http-tools/{id}/operations/preview` para o
  rascunho) mostra a função exatamente como o modelo a recebe, pela mesma projeção que a execução vai usar, na
  lib nova `libs/HttpToolContract`. O Operador cria, edita e exclui operações dentro de uma Ferramenta que o
  Admin cadastrou. Sem variável nova: o valor secreto usa a chave da credencial das Ferramentas.
- **Vínculo entre agente e operação de Ferramenta no `apps/api`** (#344, fatia 3 da #340):
  `PUT /agents/{id}/http-tools` com `{ "operationIds": [...] }` substitui o conjunto inteiro, e toda resposta de
  agente traz `httpTools` (`[{ id, operationIds }]`). O vínculo é por operação: uma operação criada depois numa
  Ferramenta já usada não entra sozinha no agente. Duas Ferramentas do mesmo agente com função de mesmo nome são
  recusadas com `400`, no vínculo e ao renomear a função, inclusive com a Ferramenta inativa. Excluir a operação
  tira o vínculo dela de todos os agentes. Admin e Operador vinculam; o Leitor recebe `403`.
- **Execução das Ferramentas no `apps/workers`** (#345, fatia 4 da #340): uma operação vinculada a um agente vira
  uma função que o modelo chama de verdade. A definição é a da prévia "O que o agente vê"; os argumentos são
  conferidos antes de qualquer requisição; cada valor de path é um segmento escapado, sem trocar o host; a
  chamada leva a autenticação da Ferramenta, passa pela guarda de destino, não segue redirect e tem um prazo
  único de 1 a 30 s. O modelo recebe `HTTP <status>` e o corpo só em 2xx/4xx JSON, com o limite da operação e os
  segredos ecoados omitidos; o resto vira texto fixo, e a conversa segue. As funções das Ferramentas entram por
  último no espaço de nome de tools: nunca renomeiam uma tool MCP, de delegação ou de conhecimento.
- **Implantação: o `workers` passa a exigir `HTTP_TOOL_CREDENTIAL_ENCRYPTION_KEY`** (#345), a mesma do `api`, já no
  `.env.prod` desde a #342 e agora repassada também ao `workers` pelo `docker-compose.prod.yml`. Sem ela, ou igual
  a `MCP_CREDENTIAL_ENCRYPTION_KEY`, o `workers` não sobe. Conferência em `docs/deployment.md`, "A chave das
  Ferramentas também no `workers` (#345)".
- **"Testar" da operação no `apps/api`** (#346, fatia 5 da #340): `POST /http-tools/{id}/operations/test` (rascunho)
  e `POST /http-tools/{id}/operations/{operationId}/test` (operação salva) chamam a API de verdade, sempre com a
  Ferramenta salva (URL base, autenticação e credencial); o rascunho vale só para a operação, e campo que tente
  trocar o destino é `400`. A requisição é montada, conferida e lida pela mesma `libs/HttpToolContract` da
  execução, com a guarda de destino, sem proxy, sem redirect e com o prazo da operação. O operador vê a
  requisição enviada (credencial e valores fixos secretos mascarados), a resposta da API (status, duração,
  tamanho, corpo com o limite e os segredos omitidos; binário não exibido) e o texto exato que o modelo
  receberia. Argumento inválido não envia nada; `POST`, `PUT` e `PATCH` exigem `confirmSideEffects`. Admin e
  Operador testam; o Leitor recebe `403`. O teste não entra em histórico nem cria task: só uma linha de log com
  quem testou. Sem variável nova.
- **Telas do catálogo de Ferramentas no painel** (#347, fatia 6 da #340): menu "Ferramentas" (`/http-tools`)
  com a lista (endpoints, agentes e status, sem quadros de contagem), o cadastro, o detalhe, a edição, a ativação
  e a desativação (modal que nomeia os agentes afetados; sem Excluir). "Testar conexão" só com OAuth. O bloco de
  autenticação é o mesmo do servidor MCP, agora compartilhado, com o `resource` do OAuth desligado por padrão na
  Ferramenta. O Operador edita sem trocar a URL base nem a URL de token e não entra no OAuth; o Admin que troca a
  URL base é avisado de quantas operações têm valor fixo secreto. A resposta de `/http-tools` ganha
  `operationCount`.
- **Telas das operações da Ferramenta no painel** (#348, fatia 7 da #340): a tabela "Endpoints" no detalhe da
  Ferramenta (verbo, função, path, o que o modelo preenche, os valores fixos com o secreto como `••••`, "Confirmar
  com o contato" e os agentes; o Leitor só lê), e, para Admin e Operador, o editor de endpoint
  (`/http-tools/{id}/operations/new` e `.../{operationId}/edit`) com a requisição, a função, os parâmetros, a árvore
  do body e os efeitos e limites. "O que o agente vê" mostra a função exata que a API devolve para o rascunho, e
  "Testar" chama a API de verdade, exigindo a confirmação em POST, PUT e PATCH, com a requisição enviada, a resposta
  e o que volta ao modelo. "Excluir" fica no cabeçalho da edição, com modal que nomeia os agentes. O segredo gravado
  nunca chega à tela: salvar sem tocar no campo o mantém, e descartá-lo pede confirmação. A ordem dos campos do body
  é preservada da tela até o modelo, inclusive com nomes numéricos.
- **Aba Ferramentas do agente no painel** (#349, fatia 8 da #340, a última): a aba ganha duas seções, "Servidores
  MCP" (igual) e "Ferramentas", onde Admin e Operador escolhem as funções de cada Ferramenta que o agente usa. O
  vínculo é por função; a caixa da Ferramenta marca ou desmarca todas e fica intermediária com parte, e o resumo diz
  "N de M selecionadas". A Ferramenta inativa aparece com selo e aviso. Enquanto uma seção tem alteração não salva, a
  outra fica travada; a barra é uma só, com "Salvar vínculo" nas duas. Duas Ferramentas com função de mesmo nome são
  avisadas antes de salvar, e o "Salvar vínculo" fica desabilitado; com tool MCP, de conhecimento ou de delegação, uma
  nota diz que a função chega ao modelo com outro nome. O contador da aba soma servidores MCP e Ferramentas
  vinculadas. Com isso, as Ferramentas REST ficam completas no painel.

### Changed

- **A credencial `BearerToken` de servidor MCP passa pela mesma regra de valor do `CustomHeader`** (#167).
  **BREAKING** para clientes da API: em `POST /mcp-servers`, `PUT /mcp-servers/{id}` com credencial nova e
  `POST /mcp-servers/test`, uma credencial `BearerToken` com caractere fora de `0x20`–`0x7E` (quebra de linha,
  caractere de controle, não ASCII) ou com espaço no início ou no fim passa de `201`/`200` a `400` em
  `credential`, com as mensagens do `CustomHeader` e sem o valor. Nenhum token68 é recusado (RFC 9110, §11.2):
  ele não tem espaço nem caractere fora desse conjunto. O tipo OAuth já recusava o mesmo no secret.
- **A credencial salva antes da regra é reconferida no uso, nos dois apps** (#167). Uma credencial
  `BearerToken` ou `CustomHeader` salva com caractere fora de `0x20`–`0x7E` não sai mais numa requisição:
  - no `apps/api`, o re-teste e a descoberta de tools devolvem o motivo novo **`SavedCredentialInvalid`**, e o
    vínculo de agente responde `502` com a mesma mensagem fixa em `detail`; nenhuma requisição é feita;
  - no `apps/workers`, o servidor sai do conjunto de tools da execução, e o agente segue com os demais;
  - nos dois, o evento de log `McpServerSavedCredentialRejected` (`Warning`) registra o servidor, o tipo e o
    motivo, nunca o valor. Para achar servidores afetados depois do deploy: o "Testar conexão" de cada servidor
    `BearerToken` e `CustomHeader`, e a busca do evento nos logs dos dois apps;
  - no painel, o resultado do teste mostra a orientação "A credencial salva contém caracteres não permitidos.
    Edite o servidor e informe a credencial de novo."

  Espaço nas pontas não é reconferido na credencial salva: ele não injeta nada, e um servidor que funciona
  com ele continua funcionando. Um teste de acordo passa a amarrar a lista de motivos do teste de conexão do
  `apps/api` à do `apps/frontend`.

- **A autenticação de saída sai do domínio MCP, sem mudar comportamento** (#341). Reorganização interna, para
  as Ferramentas REST (#340) reusarem as mesmas regras em vez de copiá-las. Nada muda para quem usa o sistema
  nem para clientes da API: nenhuma rota, status, mensagem, campo, valor de `authType` ou
  `oauthClientAuthMethod` no JSON, coluna, migração, evento de log ou motivo do teste de conexão.
  - no `apps/api`, as regras de credencial vivem em `OutboundAuth/`, sem dependência do domínio MCP: a
    validação da autenticação, a decisão de limpar a credencial quando o tipo ou o destino muda, a política
    do Admin na troca de URL (#324) e a montagem dos headers. Os tipos ganham nome neutro, com os mesmos
    membros (`McpServerAuthType` → `OutboundAuthType`, entre outros);
  - no `apps/workers`, o cache de token OAuth e o handler de Bearer recebem um alvo (catálogo, id,
    configuração e impressão) no lugar do servidor MCP, em `OutboundAuth/`. A chave do cache passa a
    distinguir o catálogo do alvo; para o MCP, a impressão e a espera de 10 s depois de falha são as de
    antes. O `HttpClient` do pedido de token continua chamado `McpOAuthToken`, porque o nome aparece na
    categoria de log.

- **O guia A2A completo para a aplicação externa** (#338). Só documentação, em `docs/a2a-integration.md`,
  para quem integra conseguir sair do zero lendo só ele:
  - o pré-requisito do topo diz que a aplicação precisa estar cadastrada, com os agentes liberados, e o
    que pedir ao Admin; a seção nova **"Checklist de integração"** dá a ordem dos passos e separa o que o
    Admin faz no painel do que a aplicação faz;
  - **desativar e reativar**: desativar revoga todos os segredos e corta a rota A2A na hora (`404`);
    reativar não devolve os segredos, e o Admin gera um novo. O texto que dizia que o token seguia
    aceito depois da desativação foi corrigido;
  - **troca do segredo sem parar**, com a conferência pela coluna "Último uso" antes de revogar o
    anterior;
  - **uso do token**: reutilizar, renovar antes de vencer e não pedir um por chamada;
  - **diagnóstico de erros na integração**: `invalid_client`, `invalid_request`, `401`, `403`, `404`,
    `-32001`, `-32602` e a task recusada, com causa e ação;
  - o aviso da operação Notificação push na seção do webhook, e a liberação de agentes pela aba Agentes,
    no lugar do texto que ainda tratava a tela da #188 como futura.

- **Só processo: a convenção 5 ganha a régua de infraestrutura real, reuso de contêiner e dublê nos testes**
  (#352). Motor real quando a asserção depende dele; reuso de contêiner (um servidor por processo, banco próprio
  por classe copiado de um template migrado) como primeiro recurso; dublê só onde a asserção não usa a
  infraestrutura, sem porta de produção criada para teste, e com a prova da convenção 15. O inventário das classes
  com contêiner por categoria virou o documento vivo `docs/inventario-testes.md`, e a régua, a spec
  `test-infrastructure`. Nenhum código de produção nem de teste mudou; o código muda nas fatias.

- **Só testes: o `apps/workers` sem o RabbitMQ que a asserção não usa** (#353, fatia 1 da #352). Uma fixture só de
  Postgres para as classes que não ligam o broker; as que o usavam só como gatilho chamam o
  `AgentExecutionService` direto, e a de delegação usa um publisher em memória atrás do `ITaskJobPublisher`, porta
  que já existia. O caminho consumidor → serviço continua coberto pelo `TaskJobConsumerTests`, com broker real.
  A suíte caiu de 302,7 para 180,8 s na mediana. Nenhum caso saiu nem mudou de asserção, e nenhum código de
  produção mudou.

- **Só testes: o `apps/api` num servidor Postgres compartilhado, com banco por classe copiado de um template**
  (#354, fatia 2 da #352). O arquivo vinculado `tests/Shared/SharedPostgresServer.cs` sobe um servidor por
  processo; as classes de migration usam banco vazio no mesmo servidor, e as que afirmam tempo de execução no
  Postgres e as do MCP anteriores à #340 ficam em contêiner próprio. A série de fechamento foi inconclusiva
  (84,0 s nas medianas, faixas sobrepostas), com −87,6 s nas rodadas comparáveis, só como leitura. Nenhum caso
  saiu nem mudou de asserção, e nenhum código de produção mudou.

## [1.1.0] - 2026-12-01

### Added

- **A tela do tipo OAuth 2.0 client credentials** (#310). `apps/frontend`:
  - o tipo "OAuth (client credentials)" no cadastro e na edição de servidor MCP, com os quatro tipos em duas
    colunas, os campos de URL de token, client id, client secret, escopo, audiência, a forma de autenticação do
    cliente e o envio do parâmetro `resource`, e a caixa de como o token é obtido e enviado;
  - na edição, mudar a Url, a URL de token ou o client id avisa o que mudou: o Admin pode manter o secret salvo, e
    o Operador informa o secret de novo;
  - o teste de conexão leva a configuração OAuth e explica os seis motivos novos de falha; o detalhe e a listagem
    mostram o tipo e a configuração, com o secret sempre mascarado.

- **Servidor MCP com autenticação OAuth 2.0 client credentials** (#161, backend; a tela é a #310).
  `apps/api` e `apps/workers`, com migração aditiva de seis colunas anuláveis em `mcp_servers`:
  - o tipo `OAuthClientCredentials`: URL de token (só https), client id, escopo, audiência, envio do
    parâmetro `resource` (ligado por padrão) e a forma de autenticação do cliente (Basic, o padrão, ou no
    corpo), com o `client_secret` cifrado como as outras credenciais. A plataforma pede o token ao
    endpoint configurado, sem discovery, e o envia em `Authorization: Bearer`;
  - o pedido de token passa pela mesma guarda de destino das conexões MCP, sem proxy e sem seguir
    redirect, com prazo total de 5 s;
  - o teste de conexão, a descoberta e o vínculo pedem um token novo a cada conexão; a execução guarda um
    token por servidor em memória, renova antes de vencer, faz um pedido só por servidor sob concorrência,
    espera 10 s depois de uma falha, e troca o token quando o servidor MCP responde 401 ou 403 (com uma
    repetição só, e o token da repetição recusada também sai do cache);
  - seis motivos novos no teste de conexão (`TokenEndpointBlocked`, `TokenEndpointUnavailable`,
    `OAuthClientRejected`, `TokenRequestRejected`, `TokenResponseInvalid`, `AccessTokenRejected`), que são
    contrato com o frontend. A mensagem cita o host, o status e o código de erro registrado, nunca a
    descrição do servidor de autorização, o secret ou o token;
  - na edição, mudar a Url do servidor, a URL de token ou o client id com o secret em branco mantém o
    secret para o Admin (pelo papel gravado, com registro no log) e responde 400 para os demais, a regra
    da #324.

- **Telas da curadoria de modelos por provedor** (#297). Só `apps/frontend`; as rotas são as da #296.
  - página **"Modelos"** (`/models`), só para o Admin, com o item no menu logo abaixo de "Agentes": um cartão por
    provedor com o selo da chave, os modelos habilitados e a contagem de agentes que usam cada um; o painel das opções
    que o fornecedor lista, com busca por id e por nome e o texto do critério escolhido pelo `filter`; habilitar; e
    retirar com a confirmação na própria linha, sem senha. Depois de habilitar e de retirar, a tela relê a lista e
    mostra a ordem do servidor;
  - a falha do fornecedor é dita pelo `code` e pelo `vendorStatus` (a chave recusada, a lista que não existe no
    endereço, outro status com o número, a resposta fora do contrato, o fornecedor que não respondeu), nunca pelo texto
    do servidor, e não esconde nem trava a lista habilitada. A lista vazia do fornecedor é dita como resposta, e não
    como erro;
  - no provedor sem chave, "Habilitar modelo" desabilitado, "Retirar" disponível, e os textos de retirar sem afirmar
    que os agentes "passam a recusar" (eles já recusam pela chave);
  - agente com modelo retirado: o selo **"Modelo não habilitado"** na lista e no cabeçalho do detalhe, o aviso no
    cartão Modelo e no topo da edição, com o modelo atual como "(indisponível)". Sem indicador enquanto
    `GET /providers` não responde, e para provedor sem chave;
  - no Insights, o motivo de recusa `ModelNotEnabled` com o rótulo "Modelo não habilitado para o provedor";
  - roteiro de homologação em `docs/deployment.md`, "Telas da curadoria de modelos (#297)".

- **Modelos por provedor de LLM curados no painel, a partir da listagem do fornecedor** (#296, backend). `apps/api`
  e `apps/workers`; as telas são a #297.
  - a lista de modelos habilitados de cada provedor fica na tabela `llm_enabled_models` do `apps/api`, e não mais no
    código (o `ProviderModelCatalog` saiu). A migration habilita os nove modelos do catálogo de antes e todo par
    `provider`/`model` já gravado em agentes dos três provedores, para nenhum agente que executava passar a ser
    recusado;
  - rotas só do Admin, com o papel gravado: `GET /providers/models` (a lista curada dos três provedores, com
    `configured` e a contagem de agentes por modelo), `GET /providers/{provider}/vendor-models` (as opções que o
    fornecedor lista para a chave do ambiente, com o `filter` aplicado: `none` na OpenAI, `lifecycle-active` na
    Anthropic, `supports-generate-content` no Gemini), `POST /providers/{provider}/models` (habilita só um modelo que o
    fornecedor listou naquele momento) e `DELETE /providers/{provider}/models?model=` (retira, sem consultar o
    fornecedor, com ou sem a chave);
  - a listagem do fornecedor tem orçamento de 30 s, vai com a chave sempre em cabeçalho, e a falha dela responde
    `503 vendor-unavailable` ou `502 vendor-error` com `vendorStatus` (o status que o fornecedor devolveu, ou `null`).
    Ela nunca roda no boot, em `GET /providers`, na retirada nem no caminho de uma mensagem;
  - o `apps/api` passa a ler `OpenAI:BaseUrl` (que o compose de produção já entregava), para listar no mesmo endpoint em
    que o `apps/workers` conversa.

### Changed

- **Conexões a servidores MCP seguem uma política de destino** (#320, #317, #318). **BREAKING** para quem
  opera. Em `apps/api` (teste de conexão, descoberta de tools, vínculo de tools) e em `apps/workers` (execução):
  - endereços de metadados de nuvem, link-local, multicast e reservados são sempre recusados, conferidos no
    endereço resolvido, na hora da conexão;
  - `localhost` e loopback passam a ser recusados por padrão (`Mcp:Destinations:AllowLoopback`, `true` só em
    desenvolvimento), e a rede privada continua permitida (`Mcp:Destinations:AllowPrivateNetwork`, com a
    recomendação de desligar quando não houver servidor MCP interno);
  - redirecionamentos não são seguidos: um servidor que dependia deles precisa da URL final;
  - o proxy do ambiente (`HTTP_PROXY`, `HTTPS_PROXY`) é ignorado nessas conexões; uma instalação que só sai à
    internet por proxy deixa de alcançar servidores MCP externos (`docs/deployment.md`);
  - o teste de conexão devolve o motivo e o status, sem o conteúdo da resposta do servidor, com três motivos
    novos (`DestinationBlocked`, `RedirectRefused`, `UnexpectedResponse`), e o log do `apps/workers` não traz
    mais a mensagem da exceção;
  - a Url é validada como http ou https, sem usuário e senha, e é gravada e usada sem os espaços das pontas,
    pela mesma lista da regra de edição da #316; uma Url salva antes, com espaço nas pontas, é aparada na
    leitura.

- **O Admin troca a Url de um servidor MCP mantendo a credencial salva** (#324). Na edição de um
  servidor `BearerToken` ou `CustomHeader`, com o tipo mantido e a credencial em branco, a troca da
  Url é aceita para o Admin, conferido pelo papel gravado no banco na própria requisição, e não pelo
  papel do token; o `apps/api` registra a troca no log, em `Information`, com o servidor, o usuário e
  a origem anterior e a nova (sem caminho nem query). O Operador continua precisando informar a
  credencial, e um token sem usuário ou de usuário inativo segue a mesma regra. A troca de tipo não
  muda para nenhum papel. No formulário, o Admin vê um aviso de que a credencial salva passa a ser
  usada na Url nova, que some quando ele digita outra, e o teste de conexão fica bloqueado até salvar
  ou informar a credencial; o aviso do Operador diz que um Admin pode fazer a troca. Só `apps/api` e
  `apps/frontend`, sem migração.

- **Trocar a Url de um servidor MCP passa a exigir a credencial de novo** (#316). Na edição de um
  servidor `BearerToken` ou `CustomHeader`, mudar a Url sem informar a credencial responde 400 em
  `credential`; a Url é comparada inteira, só sem os espaços das pontas. O formulário avisa e
  bloqueia o teste de conexão até a credencial ser informada. Servidores já salvos mantêm a
  credencial que têm, e nada é migrado. Só `apps/api` e `apps/frontend`. Desde a #324, o Admin
  pode trocar a Url mantendo a credencial (entrada acima).

- **Agente cujo modelo saiu da lista recusa novas tarefas** (#296): o `SendMessage` é recusado sem publicar job, com o
  motivo novo `ModelNotEnabled` na métrica de recusa, e a delegação recusa o Source e o Target com modelo não
  habilitado. A edição de um agente que mantém um modelo retirado responde `400` no campo `model`. `GET /providers`
  passa a vir da lista curada, com a mesma forma; um provedor com chave e sem modelo habilitado aparece com
  `models: []`. Para quem integra pela A2A, a resposta é o mesmo `TASK_STATE_REJECTED` das outras recusas, sem campo
  novo; no deploy, nenhum agente muda de comportamento, porque a migration habilita todo modelo em uso.

- **As opções de provedor e modelo do formulário de agente deixam de ficar em cache até recarregar a página** (#297).
  `GET /providers` era guardado para sempre no painel, porque a lista só mudava reiniciando o `apps/api`; desde a #296
  ela muda a cada habilitar e retirar. Agora é relida ao voltar à tela e invalidada pela curadoria, e a lista e o
  detalhe de agente passam a lê-la também, para o selo.

- **Só processo: a seleção dos testes das rodadas intermediárias de uma change sai do diff** (#307). Um script
  novo, `scripts/selecionar-testes.py`, imprime o que rodar e por quê a partir do diff contra o
  `origin/main`: a suíte inteira de cada app .NET tocado e os projetos de `tests/` que dependem
  dele, `related` ou o Vitest inteiro no frontend, regra própria para o `nginx.conf` e para a versão
  do produto (lidos por testes de outra pilha), e tudo quando o caminho não é reconhecido. Ele só
  planeja; a baseline e o fechamento continuam completos. Os testes do script entram no checklist
  antes do PR.

- **Só testes: `KnowledgeBaseCatalogTests` com um host derivado por classe nos casos de cadastro sincronizado**
  (#303). Só testes do `apps/api`: os casos que falam com o connectors falso compartilham um host
  por valor de `clientTimeout`, guardado na fixture, com o estado do duplo reposto a cada caso, e
  requisição deixada em andamento por um caso reprova (no fim dele ou no seguinte, com o nome dele).
  A classe sozinha caiu de 71–73 s para 10 s, e a suíte de 462–464 s para 372–411 s, com 6 threads.

- **Só testes: suíte do `apps/api` com o paralelismo limitado a 6 coleções do xUnit** (#302). Um
  `xunit.runner.json` no `Buteco.Api.Tests`, com as mensagens de diagnóstico ligadas, para o `.trx`
  de toda execução registrar as threads efetivas. Com o padrão (12 nesta máquina), a suíte saía
  inconclusiva em 5 de 12 rodadas; com 6, em 0 de 8, com a mesma duração. O valor é provisório, com
  gatilho de recalibração; a regra de registrar as rodadas entrou na convenção 19.

### Fixed

- **Os selos da coluna Estado da lista de agentes deixam de cortar o texto** (#297). A coluna passa de 14% para 20% e
  a do agente, de 38% para 32%, com a grade ainda fixa da #287; o "Precisa de reconfiguração" saía cortado com
  reticências já em 1280 px. Em tela mais estreita, o selo quebra o texto em duas linhas em vez de cortar.

- **Só testes: os testes do `rt-inbox` esperam uma condição durável, e não o `taskId` do registro de despacho**
  (#309, Refs #176). Em `tests/InboxOrchestratorRoundTrip.Tests`. Doze casos esperavam o
  `taskId` no registro de despacho do inbox, que só existe por ~50–140 ms entre a gravação e o
  fechamento pelo push, e reprovavam por tempo quando a task terminava dentro de uma consulta. Agora
  cada um espera primeiro a task do agente em estado final em `a2a_tasks` (ou, na sentinela do
  `Source3`, a resposta entregue) e só depois a ausência do registro, com `Assert.Single` e a lista
  das tasks na mensagem. Nenhum caso saiu e nenhum código de produção mudou.

- **Só processo: a seleção de testes conhece a suíte da `libs/OutboundDestinations` e o leitor cruzado dela**
  (#326). Os testes de `scripts/tests` reprovavam na `main` depois da #320: a expectativa do
  `scripts/selecionar-testes.py` não tinha o projeto `Buteco.OutboundDestinations.Tests`, e mudar só o
  `urlChanged.ts` do frontend não rodava o teste da lib que lê esse arquivo. As duas regras entraram, com os
  leitores em `LEITURAS_CRUZADAS`. Nenhum código de produção mudou.

## [1.0.0] - 2026-11-19

### Added

- **Telas das contas conectadas** (#279, M3 · 4 de 4). Só o `apps/frontend`.
  - a confirmação de quem chama com o código do app autenticador para quem não tem senha, nos seis formulários
    (convite, novo link, redefinição, promoção a Admin, criar aplicação, gerar segredo) e no conectar; o modo vem de
    `GET /account`, e o corpo leva só `senha` ou só `codigo`;
  - Minha conta com o cartão "Formas de entrada": a senha, as contas conectadas e os provedores sem conta;
    conectar com a confirmação na linha e a volta em `/account` (o aviso verde ou o do motivo, a query limpa por
    `replace`); desconectar a própria conta; a última forma de entrada não sai;
  - Editar usuário com as contas conectadas, e o Admin desconectando a de outra pessoa, com a confirmação e o
    `409` na linha; a sessão dela acaba na próxima renovação;
  - Usuários e Identidade com os textos da M3, e o cartão "Provedores federados" em Identidade;
  - convenção 18, contra o design (~+1.055 / ~+2.000 / +100 / ~127): produção +1.158 / −83, testes +1.397 / −19,
    duplos +79 / −1, 85 casos;
  - **Deploy:** só a imagem do `frontend` (`docs/deployment.md`, "Telas das contas conectadas (#279)").

- **Telas do login e do convite pelo Google** (#190, M3 · 3 de 4; a 4 de 4 é a #279, as contas conectadas). Só o
  `apps/frontend`.
  - "Entrar com Google" no `/entrar`, pela lista de `GET /auth/federated/providers` (sem provedor, nada muda);
    "Redirecionando para o Google…", os avisos do `503`, do `429`, da rede e dos dois `404` do início pelo `title`;
  - a volta do Google no passo do código ou no cadastro, com o aviso verde, e o convite aceito apagando o token da
    aba antes do cadastro; a query limpa por `replace`, mantendo o `retorno`;
  - os avisos de cada recusa, com o e-mail do `sem-acesso` lido uma vez da rota de uso único, e só quando a recusa
    gravada é a da query;
  - o convite com "Continuar com Google" ao lado da senha, o token regravado na aba antes da navegação, a volta das
    recusas com o aviso do motivo, e um novo clique trocando o aviso da recusa pelo do início;
  - convenção 18, contra o design (~+965 / ~+1.625 / +120 / ~103): produção +742 / −19, testes +1.516 / −16, duplos
    +37, 99 casos;
  - **Deploy:** só a imagem do `frontend` (`docs/deployment.md`, "Telas do login e do convite pelo Google (#190)").

- **Aceite de convite pelo Google** (#274, M3 · 2 de 3). Só o backend; as telas são da #190.
  - `POST /auth/invitation/federated/{chave}/start` com o token do link: o convite é conferido antes de ir ao
    Google, e o state leva o id do convidado e o hash do link, nunca o link;
  - o e-mail que o Google devolve **verificado** tem de ser igual ao do convite; o aceite consome o convite
    pela mesma condição do aceite por senha e grava o vínculo na mesma transação, e a pessoa fica **sem
    senha**, com o Google como forma de entrada, e já cai no cadastro das 2 etapas;
  - as recusas voltam ao convite (`/convite?recusa=…`), sem sessão: outro e-mail (com o e-mail confirmado no
    `buteco-recusa`), e-mail não verificado, convite que deixou de valer, conta Google de outro usuário,
    domínio fora do permitido e falha; logs 1202 e 1203 sem dado pessoal;
  - **Deploy:** só a imagem do `api`, sem migration (`docs/deployment.md`, "Aceite de convite pelo Google
    (#274)").

- **Login com Google, atrás do emissor do Buteco** (#189, M3 · 1 de 3). Só o backend; as telas são da
  #190, e o aceite de convite pelo Google veio na #274.
  - provedores federados por configuração (`Identity:FederatedProviders`, chave neutra, tipo `google`,
    segredo só por variável de ambiente, `HostedDomain` opcional), com dez inconsistências que derrubam
    o boot; sem a seção, nada muda;
  - o `apps/api` como cliente OIDC do Google; o login pelo Google **também pede o código das 2 etapas do
    Buteco**, e o token que os apps validam não muda;
  - o vínculo pela conta Google (`issuer`, `sub`), conectado em Minha conta com a senha; desconectar pela
    própria pessoa ou pelo Admin (que encerra as sessões); a última forma de entrada não sai;
  - sete recusas sem sessão, com o e-mail confirmado num cookie de uso único, e logs sem dado pessoal;
  - `GET /auth/federated/providers` (login) e `GET /identity/federated-providers` (Admin, sem segredo).
  - com o Google fora do alcance, o início responde `503` com `problem+json` em até 10 s.
  - **Deploy:** um `federated-providers.env` opcional só do `api`, Docker Compose 2.24.0 ou mais novo
    (`docs/deployment.md`, "Provedores federados (#189)").


**Estrutura do monorepo**

- Monorepo com quatro apps isolados — `apps/api`, `apps/workers`,
  `apps/inbox` e `apps/frontend` — sem nenhuma referência de projeto cruzada.
- Central Package Management via `Directory.Packages.props`, com versão do
  SDK fixada em `global.json`.
- `libs/ProviderCatalog`, única biblioteca compartilhada, referenciada por
  `apps/api` e `apps/workers`.

**Catálogo de agentes**

- CRUD completo de agente, com ativação e desativação.
- CQRS via `Mediator` em `apps/api`.
- `Description` e `Skills` por agente.
- Painel web de cadastro, edição e listagem de agentes.

**Protocolo A2A**

- Endpoint A2A por agente (`/agents/{id}/a2a`) com `SendMessage` e `GetTask`.
- Store durável de tasks e eventos em Postgres — sem store em memória.
- `AgentCard` por agente em `GET /agents/{id}/.well-known/agent-card.json`,
  montado a cada requisição, com `SecuritySchemes` declarados.
- Push notification por webhook, disparada por `apps/workers` ao concluir uma
  task.
- Endereços A2A do agente expostos na resposta de `GET /agents/{id}` e da
  listagem, montados no servidor a partir da URL pública configurada.
- Guia de integração para clientes externos em
  [`docs/a2a-integration.md`](docs/a2a-integration.md).

**Provedores de LLM**

- Suporte a OpenAI, Anthropic (Claude) e Google (Gemini), com `Provider` e
  `Model` por agente.
- `GET /providers` listando apenas os provedores com credencial configurada.
- Catálogo de modelos e seleção em cascata no painel.

**Histórico de conversa**

- Sessão persistida por `contextId`.
- Resumo incremental via `CompactionProvider` quando a conversa cresce além
  do limite de histórico nativo.

**Integração MCP**

- Catálogo de servidores MCP, com credencial criptografada em AES-GCM.
- Vínculo agente-servidor com seleção granular de tools por vínculo.
- Execução real de tool call durante o processamento da task.
- Painel de catálogo de servidores, visão inversa de uso (quais agentes usam
  cada servidor, com quais tools) e catálogo de tools no detalhe.
- **Autenticação por token fixo em header customizado** (#160): tipo
  `CustomHeader`, com o nome do header (`authHeaderName`, em claro e devolvido nas
  respostas) e a credencial cifrada como hoje. O token vai cru, sem prefixo e sem
  `Authorization`, em toda requisição ao servidor, no teste de conexão, na
  descoberta de tools e na execução. Entregue no backend (`apps/api` e
  `apps/workers`); o painel passou a oferecer o tipo com a #168.
- O nome do header é validado no cadastro, na atualização e no teste não salvo:
  token HTTP, aceito pelo .NET como header de requisição, e fora dos headers do
  protocolo MCP (`Mcp-*`) e do HTTP (`Accept`, `Host`, `Connection` e afins). O
  valor do token só aceita ASCII visível, sem espaço nas pontas.
- **Painel do tipo "Token em header customizado"** (#168): o tipo de autenticação
  é escolhido em cartões com radio (Nenhuma, Bearer Token e Token em header
  customizado), em criar e editar; com o tipo novo, campo "Nome do header"
  (pré-preenchido na edição), campo "Token" e uma prévia de como a credencial sai
  em cada requisição (`<nome do header>: ••••••••`, sem o valor). Na edição, trocar
  entre dois tipos com credencial avisa que a salva não é reaproveitada, e trocar
  para Nenhuma avisa que ela será apagada. Tabela e detalhe mostram o rótulo, e o
  detalhe ganha a linha "Header". A validação de formato do nome e do token
  continua só na API; o painel mostra a mensagem dela no campo. O cartão com radio
  virou componente do painel (`components/forms/RadioCardOption.tsx`), usado também
  pelo card de origem das bases. Achado no caminho, na fila: a **#170** (campos de
  senha com erro não marcam `aria-invalid`; o de credencial/token do servidor MCP
  já marca).

**Delegação entre agentes**

- Vínculo unidirecional entre agentes, com controle de profundidade.
- Execução real: um agente chama outro como tool interna, no mesmo banco, sem
  HTTP externo.
- Seção de delegações inline no detalhe do agente.
- **A aba de delegações distingue recusa permanente de falha transitória.**
  Quando o servidor recusa o conjunto de agentes-alvo — por fechar ciclo, por
  auto-delegação, por id que não corresponde a agente, ou por conjunto ausente
  —, a tela passa a exibir **a mensagem que o servidor enviou**, num aviso que
  permanece, em vez do texto genérico *"Tente novamente"*. Para a recusa por
  ciclo isso significa mostrar o **caminho** que fecha o ciclo, pelos nomes dos
  agentes, que é a única informação que resolve o problema e que a tela
  descartava. Mandar repetir uma recusa permanente afirmava mais do que o
  sistema sabe: tentar de novo nunca ia funcionar. Falha de rede e erro de
  servidor continuam no aviso genérico, onde a instrução de tentar de novo está
  correta. A tela **não** detecta ciclo por conta própria e **não** sugere qual
  vínculo desfazer — ela conhece o caminho, não a preferência do operador.
- **Diagnóstico de delegação que não conclui.** Quando a tool de delegação
  desiste — por timeout ou porque o alvo terminou em falha —, o registro passa a
  identificar a delegação inteira (task e agente de origem, agente e task do
  alvo) e a carregar o **último estado observado** da task do alvo. É esse
  estado que separa as duas causas que antes produziam a linha idêntica:
  `Submitted` significa task publicada e **nunca consumida** — não havia
  instância livre —, e `Working` significa consumida e ainda em execução. O campo
  se chama "último observado" porque é o que ele é: entre a última leitura e a
  desistência cabe um intervalo de poll. Quando não houve leitura nenhuma, o
  registro diz isso em vez de apresentar um estado.
- **Varredura periódica de tasks que não alcançaram estado terminal**, em
  `apps/workers`, reportando a contagem **por estado** de tasks mais velhas que
  uma janela. A janela não é um valor novo: é o timeout de espera da delegação,
  lido em tempo de execução, então toda task reportada já sobreviveu a uma espera
  inteira. O registro descreve o que foi observado — estado, idade e janela — e
  **não** afirma que a task está travada, porque um turno com várias delegações
  ultrapassa a janela legitimamente e o sistema não distingue os dois casos.
  **Como ler a série**, e sem isto ela é lida errado: a leitura é global, então
  cada instância emite uma linha **idêntica** por ciclo e somá-las superestima
  pelo número de instâncias; e quem responde "quantas conversas delegavam ao
  mesmo tempo" é a contagem de `Submitted`, nunca a de `Working` — esta última
  subestima por construção, porque a janela é exatamente o ponto em que a origem
  desiste, e mostra perto de zero justamente quando há disputa.

**Caixas de entrada e canais**

- `apps/inbox` como quarto app, com banco próprio (`buteco_inbox`) isolado.
- Catálogo de canais de entrada, com `ChannelType` como string aberta
  validada contra os adapters efetivamente registrados.
- CRM próprio de `Contact` e `Session`, com fronteira de sessão por
  inatividade automática.
- Orquestrador de mensagens com debounce persistido, idempotente entre
  instâncias, e round-trip A2A completo com `apps/api`.
- Contrato de plugin de canal: três contratos obrigatórios por `ChannelType`
  mais um opcional de provisionamento de webhook.
- Adapter **WAHA** (WhatsApp HTTP API), com configuração manual de webhook.
- Adapter **Telegram** (Bot API), com `setWebhook` automático e `secret_token`
  por canal.
- Histórico durável de mensagens por sessão, em tabela relacional própria,
  com status de despacho e de entrega.
- `GET /sessions/summary?from=…&to=…` — contagem de sessões **iniciadas** no
  período (`startedCount`), agregada no banco. Conta por instante de início,
  não por atividade nem por sessão aberta durante o intervalo; os dois limites
  são obrigatórios e inclusivos.
- `GET /messages/summary?from=…&to=…` — contagem de mensagens **recebidas** no
  período (`inboundCount`), agregada no banco. Conta **só as de entrada**: as
  respostas enviadas pelo agente ficam de fora, em qualquer estado de entrega.
  A unidade contada é a mensagem distinta, não a entrega de webhook — um evento
  reentregue pelo provedor conta uma vez. Os dois limites são obrigatórios e
  inclusivos.
- Painel de catálogo de canais, e de sessões e histórico de conversa.

**Autenticação**

- Token stateless assinado com HMAC, sem biblioteca JWT e sem sessão em
  banco.
- Login de operador único em `POST /auth/login`, com credencial via variável
  de ambiente e hash PBKDF2.
- Token de serviço escopado para as chamadas de `apps/inbox` a `apps/api`.
- Enforcement por padrão em toda rota HTTP, com allowlist explícita de rotas
  anônimas validada no startup.
- Tela de login e módulo de token no painel.
- **Emissor OpenID Connect no `apps/api`** (#179), com OpenIddict 7.7.2 (só o
  servidor). Discovery em `/.well-known/openid-configuration`, JWKS em
  `/.well-known/jwks` e token em `/connect/token`, anônimos e roteados pelo
  nginx do stack. Só o fluxo `client_credentials` está habilitado, sem nenhum
  cliente cadastrado: em produção o endpoint de token responde
  `invalid_client`. O issuer é a `PublicUrl__BaseUrl`, e todos os endereços do
  discovery saem dele, nunca do host da requisição. Sem url pública, o emissor
  fica desligado, com aviso no boot. O login e o token HMAC não mudam, e um
  token do emissor não é aceito nas rotas do app até a #180.
- **Chaves de assinatura do emissor persistidas e com rotação automática**
  (#179). RSA (RS256) em `identity_keys`, com a parte privada cifrada por
  AES-256-GCM com a variável nova `Identity__SigningKeyEncryptionKey`
  (`IDENTITY_SIGNING_KEY_ENCRYPTION_KEY` no `.env.prod`, obrigatória no stack).
  A cada 90 dias, sem reiniciar: a próxima chave é publicada no JWKS 7 dias
  antes de assinar, e a anterior valida por mais 24 h. Um advisory lock do
  Postgres impede duas rotações simultâneas.
- **Checagem de boot dos endpoints do emissor** (#179): lista esperada com
  motivo, conferida nos dois sentidos contra as URIs configuradas no servidor,
  porque os endpoints do OpenIddict não passam pelo roteamento.
- **O `apps/inbox` e o `apps/connectors` aceitam o access token do emissor**
  (#208), validado pelo JWKS com `Microsoft.AspNetCore.Authentication.JwtBearer`
  10.0.13, ao lado do token HMAC, que não muda. RS256, `typ` `at+jwt`, `iss`
  igual a `Identity__Issuer`, a `aud` de cada app (`buteco-inbox`,
  `buteco-connectors`) e `exp`. A forma do token escolhe o esquema, sem queda de
  um no outro. As chaves vêm do endereço interno do `apps/api`, em segundo
  plano: os dois sobem com o `apps/api` fora do ar, e um token do emissor recebe
  `503` com `Retry-After` até a primeira obtenção. O subject sai do
  `client_id` (`buteco-painel` → `operator`), nunca do `sub`. Variável nova
  `Identity__Issuer`, que o compose de produção preenche com `PUBLIC_DOMAIN`;
  vazia, a validação fica desligada, com aviso no boot.
- **Limpeza das entradas de token do emissor** (#209). O access token de
  `client_credentials` deixa de gerar linha em `openiddict_tokens`, porque
  ninguém a lê: a validação é pelo JWKS. Os outros tipos de token continuam
  gravados, porque a revogação de sessão os usa. Um serviço em segundo plano do
  `apps/api` roda de hora em hora o `PruneAsync` do OpenIddict sobre tokens e
  autorizações, e remove só o que está morto e tem mais de 14 dias. Uma
  instância por ciclo, por advisory lock do Postgres em chave própria. O boot
  falha se a duração do refresh token passar da idade mínima da limpeza. Sem
  variável nova e sem migration.
- **Usuários locais no `apps/api`** (#180), na tabela `users`:
  - id imutável, que é o `sub`, e e-mail normalizado como identificador de login;
  - estado ativo ou desativado, sem exclusão.
  - **Senha em Argon2id**, com `NSec.Cryptography` 26.4.0 sobre a libsodium
    1.0.22, a primeira dependência nativa do `apps/api`: m = 19.456 KiB, t = 2,
    p = 1, em string PHC.
  - **Primeiro Admin pelo bootstrap**: sem nenhum usuário, o `apps/api` cria um com
    `Auth__BootstrapAdminEmail` (variável nova, `AUTH_BOOTSTRAP_ADMIN_EMAIL`,
    opcional) e o hash PBKDF2 de `Auth__OperatorPasswordHash`. O primeiro login
    refaz o hash em Argon2id, e o bootstrap nunca sobrescreve nada.
  - **Bloqueio progressivo por e-mail, exista ou não a conta**: 5 falhas → 5 min,
    depois uma falha dobra até 60 min, e 24 h sem falha voltam ao início.
  - **Limite global de verificações de senha** (`429`), sem IP.
  - Resposta igual para conta inexistente e senha errada.
- **Login pelo emissor, com authorization code + PKCE** (#180).
  - `POST /auth/session` (só JSON, `Origin` conferida) grava o cookie
    `buteco-sessao`: `HttpOnly`, `SameSite=Strict`, 5 min.
  - `GET /connect/authorize` e `GET /connect/logout` são endpoints novos do
    emissor, em passthrough, com blocos exatos no nginx do stack.
  - Refresh token de 14 dias, rotativo e deslizante.
  - **Todo token novo de usuário relê o usuário**: o desativado, o inexistente e
    o de carimbo de segurança diferente recebem `invalid_grant`.
  - O logout revoga a sessão e sempre termina.
  - O único cliente mantido pelo `apps/api` é o público `buteco-painel`, com os
    escopos `buteco-api`, `buteco-inbox` e `buteco-connectors`, sincronizados no
    aquecimento.
  - O painel continua entrando pelo HMAC até a #217.
- **O `apps/api` aceita o próprio token** (#180) nas rotas autenticadas, ao lado
  do HMAC, com o desenho da #208: esquema pela forma, `aud` `buteco-api` e
  subject pela tabela de clientes. A diferença é que as chaves vêm do anel do
  próprio processo, sem HTTP. Sem `libs/`.
- **O painel entra pelo emissor** (#217), com o módulo de sessão
  `apps/frontend/src/auth/`:
  - `/entrar` com e-mail e senha pelo `POST /auth/session` e, no `204`, o
    authorize com PKCE S256 e `state` gerados no navegador. Estados do protótipo
    sem provedor: credencial inválida, desativado, bloqueado por N minutos (do
    `Retry-After`), muitas tentativas, painel iniciando, sessão expirada e falha na
    entrada;
  - `/entrar/retorno` tira o código da URL antes de trocá-lo no `/connect/token`;
  - a sessão fica no `localStorage` (`buteco.sessao`), compartilhada entre as abas,
    e é renovada antes de cada chamada quando faltam menos de 60 s, sem timer. Todo
    escritor do registro escreve sob o Web Lock `buteco.sessao.renovar`, e duas
    abas renovando juntas fazem um pedido só;
  - **o rodapé da navegação** mostra o avatar com as iniciais, o nome e o e-mail do
    id token, e os botões de tema e de "Sair"; o "Sair" encerra a autorização no
    emissor pelo `/connect/logout`;
  - em desenvolvimento, o `vite.config.ts` faz proxy de `/auth`, `/connect` e
    `/.well-known` para o `apps/api`.
- **Verificação em 2 etapas (TOTP)** (#218), para quem a liga:
  - código pelo RFC 6238 (HMAC-SHA1, 6 dígitos, 30 s, um passo de tolerância para
    cada lado), sem pacote, com o último passo aceito gravado: o mesmo código não
    serve duas vezes;
  - segredo cifrado com AES-256-GCM e a chave nova `Identity:TwoFactorEncryptionKey`,
    distinta das outras e conferida no boot;
  - cadastro em dois tempos em `/account/two-factor` (a senha, depois um código
    válido), 10 códigos de recuperação de uso único guardados só em hash, regeneração
    e remoção com um código;
  - login em dois passos: a senha certa responde `200 {"segundoPasso":"totp"}` e
    `POST /auth/session/second-factor` completa a sessão; as falhas de código contam
    no mesmo bloqueio por e-mail da senha;
  - "Redefinir verificação" pelo admin em `POST /users/{id}/two-factor/reset`, que
    troca o carimbo de segurança;
  - **o cadastro fica fechado em produção** até o painel ter a tela do código (#183),
    e a obrigatoriedade é da #220.
- **Minha conta e Usuários** (#219), no `apps/api`, para o usuário real do token (o HMAC
  de operador recebe `403`; na M1, sem papéis, todo usuário chama todas):
  - `/account`: os próprios dados; a troca da senha, com a atual (contada no bloqueio por
    e-mail) e a política de 12 a 128 caracteres para a nova; a lista das sessões vivas,
    com a do token marcada; encerrar uma; encerrar as outras;
  - `/users`: lista e detalhe (com a contagem de sessões e a última atividade); edição de
    nome e e-mail, com `409` na colisão do e-mail normalizado, inclusive em corrida;
    desativar e reativar; encerrar todas as sessões de outro;
  - **toda troca do carimbo de segurança revoga as sessões da pessoa na mesma
    transação**: trocar a senha encerra todas, inclusive a atual, e a redefinição das 2
    etapas (#218) passa a encerrá-las também;
  - ninguém desativa a si mesmo, e a desativação roda sob um lock de transação: duas
    desativações cruzadas nunca deixam a instalação sem usuário ativo;
  - a renovação leva ao id token o nome e o e-mail editados.
- **Convite e redefinição de senha por link** (#181), no `apps/api`, sem envio de e-mail:
  - convidar com nome e e-mail cria o usuário no estado convidado, sem senha, e devolve uma
    vez o link de 72 h para o admin copiar; gerar novo link invalida o anterior; cancelar
    apaga o convite e libera o e-mail. O convite pendente ocupa o e-mail (`409`);
  - o admin gera o link de redefinição de 24 h; a senha atual vale até a nova ser criada;
    concluir troca a senha, encerra todas as sessões e mantém as 2 etapas;
  - criar convite, gerar novo link e gerar redefinição pedem a senha de quem faz, contada
    no bloqueio por e-mail;
  - o token, de 256 bits e guardado só em SHA-256, vai no fragmento do link
    (`/convite#…`), fora dos logs de acesso; uso único atômico; link inválido por qualquer
    motivo recebe a mesma resposta;
  - aceitar e concluir não abrem sessão: o painel faz o login normal com a senha nova;
  - a lista e o detalhe de Usuários mostram o convidado, a validade do convite e quem
    convidou; reativar e desativar recusam o convidado.
- **`GET /identity`, a leitura do emissor e das chaves para a tela Identidade** (#211):
  - devolve o issuer e os endereços de discovery, JWKS e token, iguais aos do discovery;
    a validade do access token e a duração da sessão do painel; o intervalo de troca, a
    pré-publicação, a retenção e a verificação da rotação; e, por chave de assinatura
    ainda no anel, `kid`, estado (`em-uso`, `proxima`, `aposentando`), criada em,
    assina desde, assina até e sai da publicação em;
  - nunca traz material de chave: a consulta nem seleciona a coluna;
  - na M1, aberta a todo usuário ativo; tokens de serviço e o token sem usuário recebem
    `403`. A #184 a restringe ao Admin;
  - as durações dos tokens (access, refresh, id token, código) passam a uma fonte só,
    `IdentityTokenLifetimes`, lida pelo registro do OpenIddict, pelo token de serviço do
    `apps/api` e pela rota. Nenhum valor muda; o id token e o código, que valiam pelo
    padrão do OpenIddict, passam a ser registrados explicitamente com os mesmos 20 e 5 min;
  - o nginx do stack passa a mandar `/identity` ao `apps/api`.
- **Usuários e Identidade no painel** (#250, primeira parte do passo C das telas da M1,
  #183), na seção "Acesso" nova do menu. **A validação visual fica para a homologação da M1.**
  - `/users`: a lista com formas de entrada, verificação em 2 etapas, estado (com o
    vencimento do convite, vindo do servidor) e último acesso;
  - convidar dentro do cartão, e gerar novo link e cancelar convite na linha. As duas
    primeiras pedem a senha de quem chama: vazia não é enviada, e a errada fica no campo
    sem deslogar;
  - o link do convite aparece uma vez, com "Copiar link", e fica só na memória da tela:
    nada em storage, endereço ou cache;
  - `/identity`: o emissor e as chaves de assinatura, com as durações e as datas da rota
    da #211. Se o `apps/api` estiver fora, a tela mostra "Indisponível" e tenta de novo
    sozinha enquanto o erro durar;
  - Editar usuário e o "Editar" na linha chegam com a #183.
- **O painel das aplicações externas** (#188, M2 · 6 de 6). Só o `apps/frontend`; as rotas são
  as da #186 e da #187. **A validação visual fica para a homologação da M2.**
  - "Aplicações externas" na seção Acesso, entre Usuários e Identidade, só para o Admin, com
    `/applications`, `/applications/new`, `/applications/:id` e `/applications/:id/edit` na guarda
    de rota;
  - a lista, com busca por nome ou client ID e filtro de estado no servidor, os agentes liberados,
    o estado e o último uso;
  - criar a aplicação com a senha de quem chama, e o cartão "Aplicação criada", sem modal, com o
    client ID, o segredo e o endpoint de token: o segredo aparece uma vez e fica só na memória da
    tela (nada em cache do TanStack Query, endereço, `sessionStorage` ou `localStorage`), e "Ir
    para a aplicação" só depois de "Guardei o segredo";
  - o detalhe com as abas Agentes e Credencial e conexão: gerar segredo com a senha (no máximo 3
    vivos), revogar com a confirmação na linha, desativar e reativar; liberar um agente dentro do
    cartão, editar as operações na linha e remover com a confirmação na linha;
  - editar nome e descrição, sem senha;
  - no detalhe do agente, o card "Aplicações com acesso": a lista para o Admin, só a contagem para
    Operador e Leitor, e a frase "afeta N aplicações ativas" no modal de desativar.
- **Agentes liberados por aplicação externa** (#187, M2 · 5 de 6). Só o backend; a tela veio
  na #188.
  - o Admin libera agentes para cada aplicação, em `/applications/{id}/agents`, com as operações
    por agente: enviar mensagem, consultar task e notificação push (não há cancelamento: #264). A
    aplicação nasce sem agentes;
  - a aplicação passa a chamar `POST /agents/{id}/a2a`, só nos agentes liberados: agente sem
    vínculo, inexistente ou aplicação desativada respondem `404` vazio, o mesmo nos três casos e na
    hora da desativação; método fora das operações liberadas (inclusive `CancelTask`, `ListTasks` e
    push sem a operação) responde `403` vazio;
  - cada task guarda a aplicação que a criou: a aplicação só vê as próprias tasks, pela rota do
    agente delas, e só reusa o `contextId` de uma conversa dela; o resto responde como inexistente;
  - o detalhe do agente ganha a contagem de aplicações com acesso (todos os papéis) e a lista (só o
    Admin); a lista de aplicações traz os agentes liberados de cada uma.
- **Aplicações externas com credencial do Buteco** (#186, M2 · 4 de 6). Só o backend; a tela
  veio na #188.
  - o Admin cadastra, em `/applications/*` do `apps/api`, um sistema de fora que chama agentes
    pelo A2A: o Buteco gera o client ID (`btc_app_…`) e segredos (`btc_sk_…`), mostrados uma vez e
    guardados como hash; criar a aplicação e gerar segredo pedem a senha de quem chama;
  - cada segredo vale 1 ano; gerar outro deixa os anteriores valendo por 7 dias; no máximo 3
    vivos por aplicação; revogar e desativar recusam o próximo pedido de token na hora; a
    aplicação é desativada e reativada, nunca excluída, e volta sem segredo;
  - a aplicação obtém token em `/connect/token` por `client_credentials` com `scope=buteco-api`,
    e **o token dura 5 minutos**, o prazo que um token já emitido ainda vale depois de revogar;
  - **até a #187, a aplicação não alcança nenhum agente**: o token dela recebe `403` em toda rota
    do `apps/api`, inclusive no A2A;
  - o último uso é gravado na emissão do token, por segredo e por aplicação.
- **O painel com os papéis** (#185, M2 · 3 de 6). Vai para produção junto com a #184.
  - o convite pede o papel (Admin, Operador ou Leitor), com a descrição de cada um; Usuários
    tem a coluna Papel;
  - Editar usuário tem o cartão "Dados e papel": promover a Admin pede a sua senha, o último
    Admin não é rebaixado, e rebaixar a si mesmo pede confirmação e leva a Minha conta;
  - o menu e as telas seguem o papel: a seção "Acesso" (Usuários e Identidade) é só do Admin;
    o Leitor não vê os botões de escrita, o histórico de conversas nem o "Sincronizar agora",
    e abre o canal em Configuração;
  - a página que o papel não abre mostra "Você não tem acesso a esta página.", e a ação que o
    servidor recusa mostra "Você não tem permissão para esta ação.", com o prazo de até 15
    minutos para um papel novo chegar a todo o painel;
  - o rodapé mostra o papel no lugar do e-mail; Minha conta mostra o papel e, para quem não é
    Admin, diz para pedir a um Admin a mudança do nome ou do e-mail.
- **Comando de emergência para o link de redefinição de senha** (#257, M2 · 2 de 6), para o
  último Admin que perdeu a senha:
  - `docker compose -f docker-compose.prod.yml --env-file .env.prod run --rm --no-deps api password-reset-link --email <e-mail>`
    imprime o link de 24 h, o mesmo do botão de Editar usuário, uma vez, na saída padrão; o
    registro vai à saída de erro, sem o link;
  - só para Admin ativo; o Operador e o Leitor pedem a um Admin, e o convidado recebe um
    novo link do convite;
  - com o `two-factor-reset` antes, é o roteiro de quem perdeu a senha e as 2 etapas. **Nesse
    roteiro o link é credencial completa por 24 h**: não cole em chat, ticket nem e-mail
    (`docs/deployment.md`).
- **Papéis Admin, Operador e Leitor** (#184, M2 · 1 de 6). **Não vai para produção sem a
  #185**, que leva as telas (acima).
  - cada usuário tem um papel, gravado e levado no token; os três apps que recebem o token
    do painel (`apps/api`, `apps/inbox`, `apps/connectors`) o conferem por rota, por uma
    tabela fechada em cada um, conferida no boot;
  - **Admin** gere usuários, convites e a identidade; **Operador** gere agentes, MCP,
    conhecimento, canais e conectores, e vê o histórico de conversas; **Leitor** lê
    agentes, MCP, conhecimento, canais e o Insights;
  - `PUT /users/{id}/role`: o último Admin ativo não é rebaixado, promover a Admin pede a
    senha de quem chama, e rebaixar a si mesmo vale enquanto houver outro Admin;
  - o convite leva o papel, obrigatório; Usuários, o detalhe e Minha conta mostram o
    `papel`;
  - todo usuário que já existia vira Admin na migration: ninguém perde acesso no deploy
    (`docs/deployment.md`, com o roteiro para rebaixar depois).
- **Verificação em 2 etapas obrigatória para todo usuário** (#220, última issue da M1).
  **A validação visual fica para a homologação da M1.**
  - quem ainda não tem a verificação cadastra um app autenticador **no próprio login**,
    depois da senha e antes da sessão: o QR (ou o segredo para digitar), o código do app e
    os 10 códigos de recuperação, com "Continuar" para o painel. O convite e a redefinição
    de senha seguem para a mesma etapa. "Voltar" encerra o cadastro em curso no servidor;
  - **o comando de emergência** `two-factor-reset --email <e-mail>`, no binário do
    `apps/api`, para quem perdeu o celular e os códigos, inclusive o último Admin:
    `docker compose … run --rm --no-deps api two-factor-reset --email …`. Faz o mesmo que a
    redefinição pelo admin, sem rota HTTP, com uma linha de log sem segredo e códigos de
    saída próprios (`docs/deployment.md`);
  - Minha conta mostra a situação e gera novos códigos; quem troca de celular pede a outro
    usuário a redefinição.
- **Editar usuário no painel** (#183, segunda parte do passo C das telas da M1). **A
  validação visual fica para a homologação da M1.**
  - `/users/:id`: nome e e-mail editáveis; "Redefinir senha", que pede a senha de quem
    chama e mostra o link de redefinição uma vez, só na memória da tela; "Redefinir
    verificação"; "Encerrar todas as sessões"; desativar (com confirmação) e reativar;
  - o próprio usuário é reconhecido pelo id do token, e as ações dele apontam para Minha
    conta;
  - o "Editar" na linha de Usuários, e "Usuários" de Minha conta como link para o detalhe
    do próprio.
- **Minha conta no painel** (#246, segundo passo das telas da M1, #183), em `/account`,
  aberta pelo nome no rodapé da barra lateral:
  - os dados da conta, só leitura;
  - a troca da própria senha: depois dela a pessoa sai de todos os navegadores e volta
    ao `/entrar` com "Senha alterada. Entre com a nova senha.";
  - a verificação em 2 etapas: ligar com o QR (gerado no navegador pelo `qrcode.react`
    4.2.0, ISC) ou o segredo para digitar, os 10 códigos de recuperação com "Copiar
    todos" e o `.txt` gerado no navegador, gerar novos códigos e remover. O segredo e os
    códigos ficam só na memória da tela;
  - as sessões: "Esta sessão", encerrar uma, encerrar as outras e encerrar a atual;
  - o cadastro das 2 etapas continua fechado por padrão, e passa a abrir pela
    `IDENTITY_TWO_FACTOR_ENROLLMENT_ENABLED` do compose de produção
    (`docs/deployment.md`). A #220 remove a opção.
- **O painel entra com as 2 etapas, e os links de convite e de redefinição abrem tela**
  (#245, primeiro passo das telas da M1, #183):
  - o `/entrar` pede o código depois da senha, para quem tem a verificação ligada: o
    código do app ou um código de recuperação, no mesmo campo. O código errado aparece
    no campo; a entrada expirada volta a e-mail e senha; bloqueio, limite e chave
    trocada têm aviso próprio;
  - "Esqueceu a senha?" orienta a pedir o link a um administrador, e o rodapé orienta a
    pedir um convite;
  - `/convite` e `/redefinir-senha`: a página tira o token do endereço antes de qualquer
    pedido, guarda-o só na aba e o apaga no sucesso, no link inválido e ao sair; mostra
    quem convidou e o e-mail travado; confere a política (12 a 128 caracteres) e a
    repetição; e entra em seguida, passando pelo passo do código quando a conta tem as
    2 etapas. Link vencido, usado ou cancelado mostra "Este link não vale mais".
- **O token antigo e a chave compartilhada saem** (#182), último passo da troca do token de
  serviço (#234, #235, #236). Fecha a #117 e a #122:
  - os três apps aceitam só o access token do emissor do `apps/api`, num esquema só, e o
    token assinado com a `Auth:TokenSigningKey` passa a receber `401`;
  - a `Auth:TokenSigningKey` sai dos três apps, do compose e dos `.env` de exemplo. No
    `.env.prod`, a `AUTH_TOKEN_SIGNING_KEY` fica uma semana, para o rollback
    (`docs/deployment.md`);
  - sem `Identity:Issuer`, o `apps/inbox` e o `apps/connectors` não sobem, e o
    `apps/connectors` também não sobe sem `Api:BaseUrl`;
  - o `401` sem token traz `WWW-Authenticate: Bearer`, também antes de o inbox e o
    connectors obterem as chaves; quem traz token antes delas continua recebendo `503`;
  - o `SECURITY.md` passa a dizer que o `apps/api` emite todos os tokens, e o risco da
    chave compartilhada sai da lista de riscos aceitos.
- **As suítes de integração autenticam pelo token do emissor** (#236), terceiro passo da
  troca do token de serviço (#182), só em testes:
  - as fixtures do `apps/api` anexam um access token do `buteco-painel` gerado no processo
    por um helper de teste, com o comportamento do HMAC `operator` de antes: passa no
    catálogo e recebe `403` nas rotas de usuário;
  - as do `apps/inbox` e do `apps/connectors` sobem com um emissor de teste em memória e
    esperam a primeira obtenção das chaves antes do primeiro pedido;
  - os testes de subject usam o token do cliente que produz aquele subject;
  - só os casos que provam o próprio HMAC continuam com ele, numa lista por nome que a
    #182 remove.
- **Os serviços obtêm o token de serviço no emissor** (#235), segundo passo da troca do
  token de serviço (#182):
  - o `apps/inbox` e o `apps/connectors` pedem o token ao `/connect/token` do `apps/api`,
    pelo endereço interno, com o segredo de cada um, e o guardam em cache até faltar 1 min
    para vencer, com um pedido só sob concorrência;
  - com o emissor fora do ar ou o segredo recusado, as chamadas falham como com o
    `apps/api` fora do ar, e durante 10 s falham sem rede;
  - o `apps/api` gera o seu, para o `apps/connectors`, no próprio processo, com a mesma
    credencial e o mesmo formato do `/connect/token`;
  - nenhum serviço assina mais HMAC, que continua aceito até a #182;
  - `ServiceClient__Secret` no `inbox` e no `connectors`, dos `SERVICE_CLIENT_SECRET_*`
    que a #234 criou; o do inbox precisa ser distinto da `Inbox__CredentialEncryptionKey`.
- **Clientes de serviço no emissor** (#234), primeiro passo da troca do token de serviço
  (#182):
  - o `apps/api` cadastra e mantém os clientes confidenciais `buteco-servico-inbox` e
    `buteco-servico-connectors`, só com `client_credentials` e o escopo `buteco-api`;
  - o segredo de cada um vem da configuração; o boot o exige distinto do outro e das três
    chaves de cifra, e o banco guarda só o hash;
  - o `apps/api` aceita o token deles nas rotas de `service:inbox` e `service:connectors`, e
    o `apps/connectors` aceita o do `buteco-servico-api` na rota de descrever pasta;
  - os serviços ainda não pedem esse token: continuam com o HMAC, que continua aceito.
  Segredos novos no `.env.prod`: `SERVICE_CLIENT_SECRET_INBOX` e
  `SERVICE_CLIENT_SECRET_CONNECTORS` (ver `docs/deployment.md`).

**Contexto temporal e de canal**

- Bloco de contexto temporal concatenado às instruções do agente: instante de
  processamento, instante da mensagem e regra de precedência para expressões
  de tempo relativas.
- Bloco de contexto de canal: tipo do canal e identificador do contato.
- Fuso horário do sistema em `apps/workers` via `TZ`, com checagem de
  integridade no startup que compara o fuso resolvido com o declarado.

**Bases de conhecimento**

- Catálogo de bases de conhecimento e de documentos em `apps/api`, com
  espelho em `apps/workers`.
- Extração de markdown com preservação de marcação, resolvida por
  `SourceType` via DI keyed com checagem bidirecional no startup.
- Primeira entidade do repositório com exclusão real, sob o critério
  "catálogo referenciado usa `IsActive`; conteúdo sem referência usa exclusão
  real".
- Pipeline de indexação em `apps/workers`: fragmentação do conteúdo, geração de
  embedding e gravação dos vetores em `knowledge_fragments` (`pgvector`), por
  fila própria `knowledge-indexing`, com máquina de estados
  `Pending → Indexing → Indexed | Failed` e política de três tentativas.
- Reindexação de documento sob pedido do operador, por
  `POST /knowledge-bases/{id}/documents/{documentId}/reindex`. É a única entrada
  que reenfileira sem o conteúdo ter mudado — existe para o documento cujo
  conteúdo está correto e cuja indexação falhou por causa transitória. Abre uma
  rodada nova: limpa o motivo da falha e os contadores de tentativa, e preserva
  o conteúdo indexado anterior, que continua respondendo.
- **Consulta ao índice em tempo de execução**: cada base de conhecimento
  vinculada a um agente **e ativa** vira uma tool que o agente pode chamar. A
  descrição da tool é montada: um prefixo que nomeia a base, a descrição
  cadastrada, e um bloco fixo — igual para toda base — que ensina a ler o
  resultado. A parte cadastrada é o critério de escolha: é por ela que o modelo
  decide se aquela base é relevante. A busca é por proximidade vetorial dentro
  daquela base, devolve os cinco trechos mais próximos e traz **a distância de
  cada um**, sem nenhum limiar: a tool não filtra por relevância e não afirma
  que algum trecho responde à pergunta, porque o sistema não sabe isso — quem
  decide é o agente, lendo o trecho. Base vinculada **sem conteúdo indexado** é
  relatada como tal, e nunca como "a busca não encontrou nada": não havia onde
  procurar. Com isso, o conjunto de tools entregue ao LLM passa a ser a união de
  **três** conjuntos (MCP, delegação e conhecimento), com precedência declarada
  nessa ordem na resolução de colisões de nome.

- Resumo de indexação agregado por base, por
  `GET /knowledge-bases/indexing-summary`, com contagem de documentos,
  indexados e em falha. Uma requisição para o conjunto inteiro, com custo
  independente do número de bases. A resposta de base **não** carrega essas
  contagens, de propósito.
- Proveniência do índice de conhecimento, por
  `GET /knowledge-index/diagnostics`: as combinações de provedor, modelo e
  dimensão de embedding **gravadas nos fragmentos**, cada uma com a contagem de
  fragmentos que a usa. A rota é **global**, fora do grupo de bases, porque a
  proveniência é propriedade do sistema e não da base — a dimensão é fixada pelo
  tipo da coluna e a checagem de boot exige combinação única no índice inteiro.
  Devolve o que está **gravado**, nunca o que a configuração declara, e índice
  vazio responde lista vazia em vez de insinuar o modelo que seria usado. Mais de
  uma combinação é resposta válida, não erro: é o estado em que `apps/workers` se
  recusa a subir, e é nele que o operador abre o painel — a contagem por
  combinação é o que torna a reindexação decidível.
- Gestão de documentos no painel, dentro do detalhe da base: listagem com o
  estado de indexação de cada documento, adição por arquivo
  (`.md`/`.markdown`/`.txt`, vários por vez, com título sugerido a partir do nome
  e editável) ou escrevendo à mão, atualização, exclusão com confirmação, e
  reindexação a partir da faixa de falha.
- A listagem de documentos **acompanha a transição** sozinha: enquanto houver
  documento pendente ou indexando, ela se refaz periodicamente e para quando
  todos chegam a um estado terminal. Sem barra de progresso percentual — o
  sistema conhece o estado do documento, não o percentual.
- O motivo da falha de indexação é exibido **completo, sem truncar**, com a ação
  de reindexar ao lado. É a única cópia da falha que a tela tem.
- A contagem de fragmentos é exibida quando o documento já foi indexado alguma
  vez e **omitida** quando nunca foi — nunca zerada. Documento que falhou depois
  de indexado, ou que está sendo reindexado, continua mostrando a contagem
  anterior, porque os fragmentos antigos continuam respondendo.
- Envio de vários arquivos é tratado como N operações independentes, com estado
  por linha: se uma falhar, as que já entraram continuam criadas, o modal
  permanece aberto com o motivo, e um novo envio não recria o que já entrou.
- O catálogo de bases passa a exibir, por linha, **a contagem de documentos** e
  **o resumo de indexação** — indexados, em andamento e em falha —, e ganha a
  quarta opção de filtro, `Com falha`. Tudo a partir de **uma** requisição para o
  conjunto das bases, e não uma por base: era esse custo que mantinha as colunas
  de fora.
- A coluna de indexação **não distingue documento pendente de documento em
  indexação**: o resumo agrega os dois, e a tela não afirma uma separação que o
  dado não carrega. Só a parcela de falha recebe tom de alerta — documento em
  andamento é o funcionamento normal do pipeline.
- Base **sem documento nenhum** é exibida como tal, porque o zero do resumo é uma
  contagem medida. Base para a qual o resumo não respondeu fica com o dado
  marcado como desconhecido, e **nunca** zerado. Se o resumo não carregar, a
  listagem continua servindo e a opção `Com falha` aparece desabilitada, em vez
  de filtrar para o vazio e afirmar que nenhuma base tem falha.
- O detalhe da base passa a ter **duas abas**, `Documentos` e
  `Diagnóstico do índice`, com a aba ativa no endereço. A barra nasce agora, e não
  antes: com uma aba só ela afirmaria uma estrutura que a tela não tinha.
- A aba de diagnóstico exibe a **proveniência gravada do índice** — provedor,
  modelo, dimensão e fragmentos de cada combinação —, lida de
  `GET /knowledge-index/diagnostics`. Ela é apresentada como propriedade **do
  sistema**, em grupo próprio e rotulado como tal, separada do **volume desta
  base**, que é derivado da listagem de documentos que a tela já carrega — sem
  requisição adicional.
- Índice vazio é **explicado**, não preenchido: a tela diz que provedor, modelo e
  dimensão passam a existir quando o primeiro documento terminar de indexar, em
  qualquer base, e não insinua qual modelo seria usado. O gate é a vacuidade do
  índice **inteiro**, nunca a contagem da base — a proveniência é global, e negá-la
  numa base sem documento esconderia um fato que o sistema conhece.
- **Mais de uma combinação é nomeada como corrupção**, com a contagem de
  fragmentos de cada uma, que é o número que torna a reindexação decidível. A tela
  não elege nenhuma como a correta: `apps/api` não conhece a configuração
  declarada de embedding.
- Falha ao ler a proveniência é dita como falha, e **nunca** como índice vazio —
  uma requisição que não respondeu não é evidência de ausência.
- A contagem de fragmentos da base soma os documentos cujo `indexedAt` não é nulo,
  **qualquer que seja o estado**: documento que indexou e falhou ao reindexar
  continua com os fragmentos anteriores respondendo, e somar só os indexados
  informaria menos fragmentos do que o índice tem.
- A aba **não repete** a lista de documentos em falha: informa quantos são e leva à
  aba de documentos, onde o motivo completo e a ação de reindexar já vivem.
- A orientação da descrição no formulário de base passa a pedir **delimitação** —
  dizer também do que a base **não** trata — e a informar que, quando o agente tem
  mais de uma base, ele escolhe comparando as descrições, e a mais genérica atrai
  as perguntas que eram das outras. Não há aviso automático de generalidade:
  nenhuma regra do sistema distingue descrição específica de genérica, e a tela
  não afirma critério que o sistema não tem. O aviso de descrição curta continua,
  agora dito como **piso** de campo mal preenchido, e não como aferição de
  qualidade — comprimento não é a dimensão que decide roteamento entre bases.
- O preview do formulário e a seção de descrição do detalhe param de afirmar que
  a descrição cadastrada **é** a descrição da ferramenta: ela é a parte que o
  operador escreve dentro de um texto que o sistema monta. As duas telas passam a
  dizer que o sistema envolve esse texto em instruções fixas, **sem reproduzi-las**
  — elas vivem em `apps/workers` e são iguais para toda base.
- O formulário continua **não exibindo nome de ferramenta**, e agora por três
  razões verificadas: nenhuma spec fixa o formato; o painel não tem fonte para
  calculá-lo sem reimplementar regra que vive em `apps/workers`; e o nome
  calculável seria o **pretendido**, não o efetivo, porque a deduplicação global
  renomeia a tool de conhecimento na execução.
- Vínculo N:N entre agente e base de conhecimento em `apps/api`, definido por
  `PUT /agents/{id}/knowledge-bases` com substituição integral do conjunto.
  Base inativa continua vinculável, e agente inativo continua configurável.
- As respostas de agente passam a incluir `knowledgeBases`, com id e nome de
  cada base vinculada, ordenados por nome e desempatados por identificador.
- Histórico de mudanças nos documentos de uma base, em `apps/api`
  (`GET /knowledge-bases/{id}/document-events`). Cadastro, atualização e
  exclusão de documento gravam um evento na mesma transação da escrita, com o
  autor, que é o subject do token. Os eventos vêm do mais recente para o mais
  antigo, em páginas de 50 por cursor. "Atualizado" só existe quando o texto ou
  o título mudou de fato, e o evento diz qual dos dois. Reindexar não gera
  evento, e escrita recusada também não. O evento de exclusão sobrevive ao
  documento. O histórico começa vazio na implantação: documentos que já
  existiam não ganham evento retroativo (#98).

- Catálogo de base sincronizada, em `apps/api` (#102). A base ganha tipo de
  conteúdo (`Manual` ou `Synced`, imutável, `Manual` para as bases que já
  existiam), origem (provedor e pasta, imutáveis, e o nome e a URL da pasta na
  última sincronização concluída) e estado da sincronização (última concluída,
  último ciclo terminado, último erro como código, desde quando está falhando e os
  arquivos ignorados com o motivo). A resposta da base traz `contentMode`,
  `syncSource` e `syncState`, nulos em base manual. Uma pasta só pode estar em uma
  base, inclusive inativa. O documento ganha `ExternalRef`, único por base e
  presente se e somente se a base é sincronizada, garantido pelo banco, e
  `ExternalVersion`, o marcador do provedor. Rotas de serviço sob
  `/sync/knowledge-bases` para o app que sincroniza, com o subject
  `service:connectors`: listar as bases sincronizadas (inclusive inativas) e as
  referências dos documentos, upsert e exclusão por referência, e gravação do
  resultado de um ciclo. As escritas entram no histórico com autor
  `service:connectors`; upsert com o mesmo texto e título não gera evento nem
  reindexa. Nenhuma rota do operador cria base sincronizada ainda.

- App `apps/connectors`, sem banco, com o conector Google Drive (#103). Navega as
  pastas que a service account enxerga (Drives Compartilhados e pastas
  compartilhadas com ela), descreve uma pasta, lista a raiz separando suportados de
  ignorados com o motivo (atalho, subpasta, tipo não suportado, download bloqueado)
  e entrega o markdown de cada arquivo: Google Doc exportado sem as imagens
  embutidas, `.md` baixado sem transformação. O tipo é decidido pelo `mimeType`, e
  os erros do Google pelo `reason`; pasta sem acesso responde erro, nunca lista
  vazia. Rotas sob `/connectors`: provedores configurados com o e-mail da conta e
  navegação, para o operador; descrição de pasta, para o `apps/api` (#104).
  Qualquer outro subject recebe `403`, e a tabela de subjects é conferida no boot.
  A chave da service account entra em base64 por variável de ambiente e só o
  e-mail da conta sai do processo. Ainda não está no stack de servidor (#119).

- Criação de base sincronizada pela rota do operador, em `apps/api` (#104).
  `POST /knowledge-bases` aceita `contentMode: "Synced"` com `provider` e
  `folderId`, valida a pasta na rota de descrição do `apps/connectors` assinando o
  subject `service:api`, e grava o nome e a URL da pasta que vêm da validação,
  nunca os do corpo. Pasta já usada por outra base, ativa ou inativa, responde
  `409` com o código `folder-in-use` e a base que a usa, inclusive na corrida entre
  dois cadastros. A falha do `apps/connectors` chega ao cliente como código, com o
  detalhe (o e-mail da conta no `access-denied`) e o status por natureza; sem
  resposta é `503` `connectors-unavailable`, e resposta fora do contrato é `502`
  `connectors-error`. Configuração nova e opcional, `Connectors__BaseUrl`: sem ela o
  `apps/api` sobe e só o cadastro sincronizado responde `503`
  `connectors-not-configured`. Teste de ida e volta entre os dois apps reais em
  `tests/ApiConnectorsRoundTrip.Tests`.

- Código estável na recusa de conteúdo de documento, em `apps/api` (#120). As
  quatro recusas de conteúdo — texto acima de 1 MiB, `sourceType` sem extrator,
  caractere nulo e conteúdo vazio — passam a responder `400` com a extensão `code`
  (`too-large`, `unsupported-source-type`, `null-character`, `empty-content`) no
  `ValidationProblemDetails`, no upsert de `/sync` e no cadastro e na atualização
  de documento pelo operador. O `too-large` traz o tamanho medido e o teto como
  números (`contentBytes`, `maxContentBytes`). O `title` e o `errors` de antes
  continuam; a recusa de forma (campo ausente) segue sem `code`, e é a presença
  dele que distingue as duas.

- Exclusão de base de conhecimento, em `apps/api` (#108).
  `DELETE /knowledge-bases/{id}` exclui base `Manual` ou `Synced` **inativa**, com os
  documentos, os fragmentos, os eventos de histórico e os vínculos com agentes, numa
  transação, e responde `204`; base ativa responde `409` com o código
  `knowledge-base-active`, sem apagar nada. A pasta de uma base sincronizada excluída
  fica livre para outra base. As métricas de indexação e de embedding ficam. Só o
  operador: o subject `service:connectors` recebe `403`. Sem migração. A tela é da
  #136.

- Ciclo de sincronização de base sincronizada, em `apps/connectors` (#105). Logo depois
  do boot e a cada 5 minutos, toda base `Synced`, inclusive inativa, é comparada com a
  raiz da pasta: só o que mudou de marcador é baixado e enviado ao `apps/api`, o que
  sumiu da pasta é excluído — só com a pasta lida e a listagem completa —, e o desfecho
  é gravado com a lista de arquivos ignorados e o código de cada um. Falha de um arquivo
  não derruba a base; pasta sem acesso grava `access-denied` sem excluir nada; cota
  estourada grava `rate-limited` e espera a próxima rodada. "Sincronizar agora":
  `POST /connectors/knowledge-bases/{id}/sync`, só do operador, `202`. Configuração nova
  e opcional no `apps/connectors`, `Api__BaseUrl`: sem ela o ciclo não roda e o resto do
  app não muda. O `apps/connectors` passa a assinar `service:connectors` para chamar o
  `apps/api`.
- Cadastro de base sincronizada no painel, em `apps/frontend` (#106). O formulário de
  nova base ganha o card "Origem dos documentos": Manual, que continua enviando o mesmo
  corpo de antes, ou Sincronizada, com o provedor, o e-mail da conta de serviço para
  compartilhar a pasta como Leitor e um seletor de pasta em modal (Drives
  Compartilhados, pastas compartilhadas com a conta, descida por subpastas). A pasta já
  usada por outra base aparece desabilitada com o nome dela, e cada código de erro do
  cadastro e da navegação tem texto próprio. Variável de build nova e **opcional**,
  `VITE_CONNECTORS_BASE_URL`: sem ela, a origem Sincronizada aparece indisponível e o
  painel não chama o `apps/connectors`.
- Detalhe, listagem e filtro de base sincronizada no painel, em `apps/frontend` (#107).
  O detalhe mostra a origem (pasta, link para o Drive, provedor, última sincronização
  concluída), o motivo da falha com texto por código e a garantia de que nenhum
  documento saiu da base, os documentos somente leitura e os arquivos da pasta que não
  entraram na base. "Sincronizar agora" acompanha o ciclo até o `apps/api` gravar o
  resultado, com limite de 5 minutos, e fica indisponível sem
  `VITE_CONNECTORS_BASE_URL`. Na listagem, a origem de cada base e a falha de
  sincronização; o filtro "Com falha" passa a incluir sincronização falhando.

- Exclusão de base de conhecimento no painel, em `apps/frontend` (#136). O detalhe da
  base ganha `Excluir`: com a base ativa o botão fica indisponível e explica que é
  preciso desativar antes; com a base inativa, a confirmação nomeia os agentes que
  perdem o vínculo e a quantidade de documentos que vão junto, e, em base
  sincronizada, diz que a pasta fica livre e que os arquivos no Drive não são tocados.
  Excluída, a tela volta à listagem com notificação; base reativada em outra aba, já
  excluída ou exclusão impedida por outra operação têm cada uma o seu texto.

- Aba Histórico no detalhe da base de conhecimento, em `apps/frontend` (#101). Lista
  as mudanças nos documentos da base, do histórico gravado pela #98, agrupadas por
  dia: horário, tipo (incluído, atualizado, excluído), título do documento como foi
  gravado, o que mudou numa atualização, e quem fez (operador ou sincronização).
  "Carregar mais" para os eventos mais antigos e `Atualizar` para os mais novos;
  funciona igual em base manual e sincronizada, sem depender da sincronização.

**Entrega containerizada**

- `Dockerfile` multi-stage por app, com build context na raiz do monorepo.
- Migration bundle como serviço one-shot, executado antes de `apps/api` e
  `apps/inbox` subirem — nunca para `apps/workers`.
- `docker-compose.prod.yml` com Postgres e RabbitMQ próprios e nginx interno
  servindo o SPA e fazendo proxy.
- Runbook de deploy em [`docs/deployment.md`](docs/deployment.md).
- `apps/connectors` no stack de servidor (#119): serviço no
  `docker-compose.prod.yml` em réplica única, depois do `apps/api` saudável, com
  a chave do Google **opcional** e os endereços internos `Connectors__BaseUrl` e
  `Api__BaseUrl` fixos; prefixo `/connectors` no nginx do stack; o frontend
  construído com `VITE_CONNECTORS_BASE_URL=""` e **sem** depender da saúde do
  `apps/connectors`, para que uma chave inválida derrube só a sincronização. O
  runbook ganha o passo da migração da #138, os pré-requisitos do Google e a
  verificação depois de implantar. A chave de assinatura passa a três processos,
  com o risco aceito registrado (#117).

**Painel — identidade visual e navegação**

- Tema próprio com paleta, tipografia, raios e sombras declarados, seguindo o
  esquema de cor do sistema operacional.
- Casca unificada com barra lateral, marca, navegação com ícones e controle
  de tema.
- Detalhe do agente em abas, com a aba ativa na URL e modelo de rascunho
  bloqueando navegação com pendência.
- Busca com normalização de acentos e filtro por estado nas listagens.
- Padrões visuais compartilhados: card seccionado, rótulo de seção e
  cabeçalho de detalhe.
- Marca do produto no painel: símbolo Robô-garçom na barra lateral e na tela
  de login, favicon e ícone de aplicativo próprios, e título de documento com
  o nome do produto — no lugar do quadrado com a letra "B", do favicon do
  scaffold e do título `frontend`. A marca é servida por um componente único,
  troca de cor junto com o esquema do painel e degrada para a peça legível
  quando o tamanho pedido fica abaixo do mínimo do manual.
- Tela de inventário dos catálogos em `/inventory`, que passa a ser a entrada
  do painel e ganha o quinto item da barra lateral: um item por catálogo —
  agentes, servidores MCP, bases de conhecimento e canais — com a contagem, o
  estado da consulta que a produziu e o atalho para a listagem correspondente.
  Cada item **consulta, falha e recarrega por conta própria**: um catálogo
  indisponível não impede os outros de exibir contagem, e oferece nova
  tentativa que refaz só a consulta dele. Nenhuma rota nova de backend — a
  contagem sai da mesma consulta que alimenta a listagem daquele catálogo, de
  modo que as duas telas não têm como divergir. Contagem apurada que deu zero
  é dita por extenso; consulta que não respondeu aparece como desconhecida,
  **com a razão** — nunca como zero, que afirmaria uma contagem que ninguém
  fez. O item não repete o texto explicativo da listagem: a explicação de cada
  catálogo continua tendo um lugar só.
- Atividade na tela de inventário: dois itens novos, **Sessões iniciadas** e
  **Mensagens recebidas**, cada um com a contagem dos **últimos 7 dias**,
  consumindo `GET /sessions/summary` e `GET /messages/summary`. A janela é
  rolante (as 168h que terminam no instante da consulta) e é apresentada **em
  todos os estados do item**, inclusive carregando e sem resposta: um número de
  atividade sem período é ambíguo, e um "não sei" sem período não diz sobre o
  quê. Os dois itens herdam o que os de catálogo já tinham (zero dito por
  extenso, falha com razão, nova tentativa que refaz só a própria consulta), mas
  **não têm atalho**, porque nenhuma listagem do painel conta o mesmo conjunto. A
  contagem é a que a rota agregada devolve, nunca recontada no painel. Sem
  seletor de período.

**Métricas de operação — coleta de execução (etapa 1)**

- `apps/workers` passa a gravar, a cada task executada, uma linha em
  `task_executions` (agente, provedor e modelo **no momento da execução**,
  origem — externa ou por delegação, com agente e task de origem —,
  profundidade, instante do `submitted`, de início, de lock e de término, estado
  terminal e a **fase** em que uma falha aconteceu), uma linha por requisição ao
  provedor de LLM em `provider_calls` (duração, tokens de entrada, saída e cache
  lido, finalidade `Turn` ou `Compaction`, falha e status HTTP quando tipado) e
  uma linha por delegação disparada em `delegation_outcomes` (desfecho e último
  estado observado do alvo). As tabelas nascem na migração de `apps/api`.
- **Token que o provedor não reportou é gravado nulo, nunca zero.** Provedor e
  modelo são gravados na linha, sem chave estrangeira para `agents`: trocar o
  modelo de um agente não reescreve o consumo anterior.
- **Falha ao gravar métrica nunca muda o estado final da task** — é registrada em
  log de aviso e a execução segue.
- A task criada por delegação passa a carregar `delegationSourceAgentId` e
  `delegationSourceTaskId` no `Metadata`, ao lado de `delegationDepth`.
- **Sem rota nem tela ainda**: isto é só a coleta. A série começa no deploy e não
  é retroativa.

**Métricas de operação — coleta de embedding (etapa 2)**

- `apps/workers` passa a gravar uma linha em `embedding_calls` por **chamada ao
  gateway de embedding**, com provedor, modelo e dimensão no momento da chamada,
  duração, número de entradas, tokens reportados, falha e status HTTP quando
  tipado. Como a indexação é **loteada**, um documento grande produz **uma linha
  por lote** — é esse grão que torna consultável o `502` de um lote específico.
- **A finalidade separa indexação de busca.** São dois consumidores do mesmo
  gateway com perguntas diferentes: indexação é custo de cadastro, busca é custo
  por conversa. A busca roda dentro do turno do agente, então a linha dela
  carrega o `TaskId` da execução.
- Uma linha em `knowledge_indexing_attempts` por **tentativa** de indexação que
  contou tentativa, com documento, base, revisão, número da tentativa e o
  máximo, desfecho e a **fase** em que parou. É o histórico que
  `knowledge_documents` não guarda — lá o estado é corrente e sobrescrito a cada
  tentativa, então uma tentativa que falhou e depois deu certo não deixava
  rastro.
- **Token que o gateway não reportou é gravado nulo, nunca zero.** Não há coluna
  de tokens de saída: embedding não produz saída, e uma coluna sempre nula
  convida a somá-la.
- **Falha ao gravar métrica nunca muda o resultado da indexação nem da busca** —
  é registrada em log de aviso, e a escrita acontece depois do estado do
  documento.
- Tabelas próprias, e não `provider_calls`: tokens de conversa e de embedding são
  visões separadas, e só se somam no nível do provedor.
- **Sem rota nem tela ainda.** A série de embedding começa no próprio deploy, e
  é um **segundo regime** — não a mesma data da etapa 1.

**Métricas de operação — rotas de agregação, escopo do sistema (etapa 3)**

- `GET /insights/system`, com `from` e `to`, devolvendo o **agregado inteiro** da
  página de Insights do sistema. **Uma rota, e não uma por métrica:** janela,
  fuso, tratamento de nulo e "medindo desde" são um contrato só, e reparti-los
  criaria N lugares onde o balde pode discordar.
- **`apps/api` passa a ter fuso.** A mesma variável `TZ` já entregue a
  `apps/workers` passa a ser entregue também ao serviço `api`, com `:?` no
  compose, e é lida **como configuração** do balde diário — nunca via
  `TimeZoneInfo.Local`. Os dois processos passam a concordar **por construção**.
  - **Mudança que se nota no deploy:** o serviço `api` **não sobe mais sem `TZ`**,
    onde antes subia. O boot reprova também com nome inválido, vazio ou com o
    prefixo POSIX `:`.
  - O motivo tem número: **27,7%** das tasks caem em outro dia — e em outro dia da
    semana — se o balde sair em UTC.
- **O balde sai em SQL**, com `AT TIME ZONE` sobre o nome configurado, aplicado às
  linhas já restritas pela janela. **Sem índice de expressão**, que congelaria o
  fuso no schema.
- **Nulo é preservado ponta a ponta.** Token que o provedor não reportou chega
  ausente; `0` fica reservado a contagem **medida**.
- **"Medindo desde" é um mapa de regimes**, não um texto único: a coleta de
  execução e a de embedding começaram em datas diferentes, e um texto só mentiria
  sobre uma delas. A série **omite** os dias anteriores ao início do regime, em
  vez de emitir `0` — é o que torna "não medido" distinguível de "sem uso".
- **Métrica de fonte parcial declara a parcialidade**, em códigos estáveis. As
  recusas feitas por `apps/api` não produzem linha de execução, e o **motivo delas
  não é coletado por nada** — a contagem não é apresentada como se fosse completa.
- **A métrica de tasks sem estado terminal cobre as duas populações** — execução
  aberta e task nunca consumida —, e é explicitamente uma leitura **do instante**,
  não uma série.
- **Nenhuma migração, nenhum índice, nenhuma coluna.** A etapa é somente leitura.

**Métricas de operação — rotas de agregação, escopo do agente (etapa 3, change B)**

- `GET /insights/agents/{id}`, com `from` e `to`, devolvendo o agregado da aba de
  Insights de **um** agente. Herda da rota do sistema a janela, o balde local, a
  preservação de nulo e o mapa de regimes, **sem reabrir nada** — e a rota do
  sistema não é alterada.
- **Não é a rota do sistema filtrada por agente.** Das 27 métricas do catálogo,
  **nove não transferem**: duas não existem neste escopo (por agente, e falhas de
  indexação), quatro são outra consulta, e quatro mudam de **significado** com a
  mesma consulta — "por modelo" passa a ser o histórico daquele agente, e a
  profundidade de delegação passa a ser a **posição** dele na cadeia, não o
  tamanho dela.
- **Os dois lados da delegação leem fontes diferentes, e podem divergir.** "Delega
  para" conta o que o agente **tentou**; "Acionado por" conta o que de fato
  **rodou** nele. Com uma delegação que não virou execução, os dois lados da mesma
  relação mostram números diferentes — **e isso é resultado correto**, declarado na
  resposta em vez de implícito. Duas causas independentes, e a segunda é que os
  dois lados são situados por **relógios diferentes**: a origem pela execução dela,
  o destino pela execução dele.
- **Agente inexistente responde `404`**, nunca `200` com agregado vazio. Agente que
  **existe e não tem dado** responde `200` com contagens `0`, e agente **inativo**
  responde `200` — inatividade é estado de cadastro, não ausência de sujeito.
- **Os tokens de embedding do agente cobrem só a busca**, e dizem isso: a
  indexação é trabalho da base, não de um agente, e atribuí-la pelo vínculo de
  conhecimento contaria a mesma indexação em cada agente vinculado.
- **Nenhuma migração, nenhum índice, nenhuma alteração no `nginx.conf`** — o
  prefixo `insights` já roteia as rotas de escopo abaixo dele.

**Métricas de operação — página de Insights do sistema (etapa 4)**

- Página `/insights` em `apps/frontend`, escopo do sistema, servida por **uma
  única** requisição a `GET /insights/system`. Nenhum agregado é recalculado no
  cliente: janela, fuso, tratamento de nulo e regime de medição são um contrato
  só, e dois cards derivados de contratos diferentes divergiriam sem que a tela
  tivesse como dizer qual está certo.
- **A gramática dos quatro estados de valor virou código com guarda**: número
  medido, **célula vazia** (não há o que dizer), **travessão** (dado
  desconhecido, sempre com a razão ao lado) e **zero** escrito (contagem feita
  que deu zero). Nenhum `?? 0`, `|| 0` ou `Number(x)` no caminho de
  apresentação, e **as asserções que protegem isso são negativas** — afirmam a
  ausência do zero onde a origem é nula, não a presença do vazio.
- **Dia não medido é distinguível de dia medido sem uso, e a tela LÊ em vez de
  reconstruir.** A ausência de um dia na série diária significa uma coisa só: não
  foi medido. O mapa de regimes serve ao texto "medindo desde" e **não** decide
  célula — rederivar no cliente o que o servidor já resolveu criaria duas regras
  divergindo em silêncio.
- **O "medindo desde" sai por regime**, junto do grupo de métricas que cada um
  mede. São dois hoje (`execution` e `embedding`), com início em dias
  diferentes; um texto único no cabeçalho mentiria sobre pelo menos um deles. Um
  regime novo é absorvido sem mudança de estrutura.
- **A escala de intensidade do mapa de calor é contrato do tema**, declarada nos
  **dois** esquemas: no escuro cresce clareando, no claro cresce escurecendo. O
  papel troca de ponta da escala, então sai de variável (`--buteco-heat-0` a
  `--buteco-heat-5`) e nunca de tom cravado no componente. Nenhuma cor nova.
- **Os cinco códigos de parcialidade são renderizados junto do número que
  limitam**, não numa lista solta. Código desconhecido aparece cru, como aviso
  visível, em vez de sumir.
- **Cinco lacunas entre o protótipo aprovado e o que a rota serve entram
  DECLARADAS, não escondidas** — motivo das recusas (#51), separação turno ×
  compactação e cache lido por modelo (#66), três colunas por agente (#67) e a
  mediana da duração da task, que vira **média** porque é o que a rota calcula.
  Card ausente é invisível; lacuna declarada é item aberto que se vê.
- **Nenhuma biblioteca de gráficos, nenhuma dependência nova** — os gráficos
  saem em SVG inline e CSS.

**Métricas de operação — coleta do motivo da recusa (etapa 5)**

- **O motivo de toda recusa feita por `apps/api` passa a ser gravado** em
  `task_rejections` (task, agente, motivo e instante) — é a **M29**, a única das 27
  métricas servidas pelas rotas que não tinha fonte nenhuma. Até aqui as causas
  colapsavam num único estado `rejected`, sem coluna de motivo em lugar algum.
- **Tabela própria, e não coluna em `a2a_tasks` nem linha em `task_executions`.**
  Medido: 22 consultas por rota leem `task_executions` filtrando só pela janela, e
  uma linha de recusa ali entraria em nove métricas devolvendo número **plausível**
  — contagem de tasks executadas, série diária, duração média, tempo de fila,
  chamadas por task, resíduo, profundidade e execuções abertas. É o mesmo
  raciocínio que já tinha decidido `embedding_calls` como tabela própria.
- **Vocabulário fechado, gravado como texto e determinado pela causa no código** —
  `AgentInactive`, `ProviderOrModelMissing`, `ProviderNotConfigured` e
  `AgentNotFound` —, nunca derivado de texto de mensagem. **O quarto valor é um
  achado da change**: o caminho de agente inativo recebia também o agente
  inexistente, porque a leitura de estado projetava para um `record struct` e a
  ausência de linha chegava como `IsActive = false`. Ausência de leitura não é
  inatividade.
- **As duas rotas passam a servir a recusa de entrada em campos próprios** —
  `rejectedAtEntryCount` e `rejectionsByReason` (valor e contagem, mesma forma das
  fases de falha) —, nos **dois escopos ao mesmo tempo. `rejectedCount` não muda de
  fonte nem de significado**: ele conta a recusa **com** linha de execução, que
  hoje é só a de profundidade de delegação, feita por `apps/workers`.
- **Terceiro regime de medição (`rejection`)**, que o mapa de regimes absorveu sem
  mudar de forma — era para isso que ele era um mapa.
- **Falha ao gravar a métrica não altera a recusa**: a gravação acontece depois do
  estado terminal e nunca lança. Métrica que muda o resultado do que ela mede não é
  métrica.
- **A linha de recusa não tem chave estrangeira**, e sobrevive à exclusão do agente
  — ao contrário de `a2a_tasks`, que cascateia. A métrica registra o que aconteceu, e
  isso não muda porque o catálogo mudou depois.

**Métricas de operação — aba Insights no detalhe do agente (etapa 5, última)**

- **Aba `Insights` no detalhe do agente** (`/agents/{id}?tab=insights`), em
  `apps/frontend`, servida por **uma única** requisição a
  `GET /insights/agents/{id}`. A quinta aba é a única sem contador: ela não
  representa um vínculo, e um número ao lado do rótulo afirmaria uma quantidade
  que ela não tem. A consulta só dispara com a aba ativa.
- **Os dois lados da delegação são apresentados como conjuntos SEPARADOS, e a
  tela afirma a divergência em vez de escondê-la.** "Delega para" conta o que o
  agente **tentou**; "Acionado por" conta o que de fato **rodou** nele. Fontes
  diferentes, e os dois lados da mesma relação **podem mostrar números
  diferentes** — por resultado que não produz execução, e porque as duas janelas
  são situadas por **relógios diferentes**. Nenhum total soma os dois, nenhum
  lado é derivado do outro, e a diferença **não** é sinalizada como erro. O
  guarda **afirma a divergência**: um que afirmasse igualdade reprovaria o
  comportamento correto.
- **O resultado de cada delegação é discriminado na linha** — `Concluída`,
  `Destino não concluiu`, `Expirou`, `Não iniciada` —, e é isso que dá causa
  visível à divergência entre os dois lados. Resultado desconhecido aparece cru.
- **Cadastro e uso são fatos diferentes nas duas seções.** Vínculo cadastrado e
  não usado no período aparece como linha com **`0`** — contagem feita sobre um
  vínculo que existe; ausência de cadastro aparece como quadro tracejado, **sem
  número**. Ocorrência medida cujo vínculo saiu do cadastro continua visível.
- **Os quatro cenários de delegação têm a MESMA estrutura** — só delega, só é
  delegado, os dois, nenhum dos dois. As duas seções existem sempre; o lado sem
  vínculo recebe o quadro tracejado em vez de sumir.
- **`404`, `200` zerado e agente inativo são três respostas distintas, e nenhuma
  colapsa no travessão.** O `404` tem estado próprio, sem número na tela e **sem
  nova tentativa** — é resposta, não falha de comunicação. Agente sem dado mostra
  os `0` como contagem feita. Agente **inativo** abre a aba normalmente:
  inatividade é estado de cadastro, não ausência de sujeito.
- **Os rótulos das métricas que mudam de significado neste escopo foram
  reescritos**, nunca copiados da página do sistema: mais de um modelo na
  distribuição é **o agente que mudou de configuração** dentro da janela, jamais
  comparação entre agentes.
- **O que este escopo não sustenta não aparece, nem como lista vazia** — falhas
  de indexação e tokens de embedding de indexação não têm agente em fonte
  alguma, e distribuí-los pelo vínculo de base contaria a mesma medição em cada
  agente vinculado. Também não há agrupamento "por agente": o recorte já é o
  agente.
- **A posição dos códigos de parcialidade passou a ser por superfície.** O mesmo
  código limita elementos diferentes nas duas telas, nos dois sentidos: o resíduo
  não é desenhado na página do sistema e é desenhado na aba; o instantâneo é
  desenhado lá e não é aqui. O **texto** de cada código continua único.
- **As divergências com o protótipo entram REGISTRADAS, com causa e gatilho**
  (convenções 9 e 17), e **duas foram revertidas pelo dono na conferência
  manual**, com a medição na mesa. O que ficou:
  "mediana" é **média**, porque a rota calcula `avg` e a palavra é o contrato; a
  tabela única de falhas vira **dois grupos**, porque nenhum campo junta fase a
  provedor/modelo; e o **total da composição de tempo se chama "total das
  três"** — ele soma médias medidas sobre populações diferentes, e chamá-lo de
  média ou mediana da task afirmaria o que a soma não produz. A barra empilhada
  **é desenhada**, mas só com as três parcelas conhecidas: compor área a partir
  de parcela nula afirmaria que aquela etapa não levou tempo nenhum.
- **Métrica que a rota serve e o protótipo não desenha não ganha elemento** — e
  a regra pegou uma contradição dentro da própria change: a recusa de entrada
  tinha ganhado um grupo próprio no card de falhas, contra a regra escrita três
  seções antes no mesmo documento. O grupo saiu; a contagem de recusa continua
  onde o protótipo a desenha, no subtítulo do KPI de taxa de falha.
- **Código de parcialidade cujo número está na tela é apresentado por um recurso
  visível**, e nunca descartado em silêncio: onde o protótipo não tem espaço
  para o texto, ele vive num ícone de informação no cabeçalho do card, com o
  texto inteiro acessível também a leitor de tela.
- **Nenhuma mudança de backend e nenhuma dependência nova.** A rota já servia
  tudo deste escopo desde a etapa 3.

**Documentação e governança**

- Licenciamento sob Apache-2.0, com `LICENSE` e `NOTICE`.
- `README.md` como porta de entrada, e documentação técnica em
  [`docs/`](docs/README.md).
- `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md` e `SECURITY.md`.
- Script de verificação de integridade da documentação em
  `scripts/check-docs.py`.

### Changed

- **A confirmação de quem chama aceita o código do app autenticador de quem não tem senha** (#189), no
  campo `codigo` das rotas que pedem a senha (convite, novo link, redefinição, promover a Admin, criar
  aplicação externa, gerar segredo e conectar provedor). Quem tem senha continua só com a senha; o código
  de recuperação não vale ali.
- **`formasDeEntrada`** em `/users` passa a trazer `"google"`, no mesmo formato de strings; o detalhe e
  `/account` ganham `contasConectadas` (#189).


- **O AgentCard declara o esquema OAuth2 do Buteco** (#186). `securitySchemes` troca o `bearer`
  por `oauth2`, com o fluxo `clientCredentials`, o endpoint de token público e o escopo
  `buteco-api`, igual em todo agente; o card continua anônimo.
- **O token de aplicação externa alcança a rota A2A** (#187). Até a #186 ele recebia `403` em toda
  rota; agora `POST /agents/{id}/a2a` responde conforme os agentes e as operações liberados, e a
  checagem de boot recusa lista vazia de subject sem papel sem nenhuma exceção.
- **O guia A2A descreve o cancelamento como ele é** (#187): o `CancelTask` grava `canceled`, mas o
  worker sobrescreve a task que já está em `working`; o cancelamento real é a #264.
- **A checagem de boot da retenção das chaves conta o token de aplicação** (#186), e a das rotas
  recusa lista vazia de subject sem papel, com a exceção temporária da aplicação externa até a #187.
- **O token do painel deixa de dar acesso a toda rota** (#184). Ele passa só nas rotas do papel
  da pessoa e recebe `403` nas outras; sem papel (os tokens de antes do deploy), recebe `401`
  sem corpo, e o painel renova sozinho. As rotas de serviço (`POST /agents/{id}/a2a`,
  `/sync/knowledge-bases/*`) ficam só dos serviços: o token do painel recebe `403` nelas. O
  rebaixamento vale na requisição seguinte em Usuários, convites, redefinições e Identidade, e
  em até 15 min 30 s no resto; a promoção, na renovação seguinte. `POST /users/invitations`
  exige `papel`. A verificação em 2 etapas continua obrigatória para todos os papéis.
- **O painel trata o `403`** (#185). Numa recusa do servidor, o painel renova a sessão uma vez,
  sem repetir o pedido, para o menu e as telas refletirem o papel novo; a consulta não repete o
  `403`. O `403` do serviço de conectores deixou de ser descrito como configuração da
  instalação: é o papel. O cartão "Senha e recuperação" de Usuários deixou de dizer que a
  verificação em 2 etapas é ligada por cada pessoa (obrigatória desde a #220).
- **O login exige a verificação em 2 etapas** (#220). O `POST /auth/session` não responde
  mais `204`: a senha certa responde `200` com `{"segundoPasso":"totp"}` ou
  `{"segundoPasso":"cadastro"}`. O authorize só emite código com a sessão completa de quem
  tem a verificação, e a renovação de quem não a tem recebe `invalid_grant`: as sessões
  abertas antes do deploy, de quem não tinha a verificação, acabam em até 15 minutos.
  A redefinição de si mesmo responde "Você não pode redefinir a própria verificação. Peça a
  outro usuário, ou use o comando de emergência no servidor.".
- **O healthcheck do RabbitMQ deixa de ocupar um núcleo e passa a esperar o broker aceitar
  conexão** (#251), nos dois composes. Ele trocou o `rabbitmq-diagnostics -q ping` a cada 5 s,
  que subia o runtime Erlang do CLI em cada execução (2 a 6 s de CPU), por uma conexão TCP
  na porta AMQP, de dentro do contêiner (`interval` 10s, `timeout` 5s, `retries` 6,
  `start_period` 30s). Medido no compose de desenvolvimento: o contêiner ocioso foi de 34% de
  um núcleo para 1,4%. O `healthy`, que chegava antes de o listener AMQP abrir, agora chega
  depois, e o `api` e os `workers` de produção (`depends_on: … service_healthy`) só sobem com
  o broker aceitando conexão. O deploy recria o broker com `up -d rabbitmq` explícito
  (`docs/deployment.md`).

- **A sincronização do catálogo do emissor isola cada cliente e cada escopo** (#234). Um
  item que o OpenIddict recusa, ou que falha no banco, gera log de erro com o item, e os
  outros seguem no mesmo ciclo. Antes, a falha de um voltava a transação inteira, e o
  `buteco-painel` deixava de ser corrigido junto. O ciclo com algum item falho termina com
  falha, para o aquecimento tentar de novo.

- **O `401` renova a sessão uma vez antes de encerrá-la** (#217). O segundo `401`
  do `apps/api` ou do `apps/inbox`, ou o `invalid_grant` na renovação, apaga a
  sessão e leva a `/entrar?motivo=sessao-expirada`, guardando a rota atual. O
  `apps/connectors` continua sem encerrar no segundo `401`. O `503`, ou o emissor
  fora do ar ao renovar, nunca desloga.
- **O painel repete consulta que recebe `503` esperando o `Retry-After`** (#217),
  limitado a 1–30 s, até 3 vezes. Mutação não repete, e os outros erros mantêm a
  repetição de antes.
- **O nginx do `frontend` manda `Content-Security-Policy` e
  `Referrer-Policy: no-referrer`** (#217), no `server` e no
  `location = /index.html`. A CSP libera só os scripts da própria origem e o
  script inline do `index.html`, pelo hash. O beacon do Web Analytics que o
  Cloudflare injeta é bloqueado, e a injeção deve ser desligada na zona
  ([`docs/deployment.md`](docs/deployment.md)).
- **`AUTH_OPERATOR_PASSWORD_HASH` deixa de ser obrigatória no compose de
  produção** (#217): só o bootstrap do primeiro Admin a lê, e ela pode sair do
  `.env.prod` depois do primeiro login dele, junto com o
  `AUTH_BOOTSTRAP_ADMIN_EMAIL`.
- **A rota `/login` do painel redireciona para `/entrar`** (#217), para links e
  favoritos.
- **`PublicUrl__BaseUrl` passa a ser obrigatória no `apps/api`** (#180): sem ela,
  o boot falha. Até aqui, a url ausente subia o app com o emissor desligado e os
  endereços A2A ausentes. O compose de produção já a exigia.
- **A chave de assinatura aposentada do emissor valida por 15 dias, e não por
  24 h** (#180). O refresh token de 14 dias é validado pelas mesmas chaves, e o
  boot passa a exigir retenção ≥ a maior duração mais o intervalo da verificação.
  A migration de dados `ExtendIdentityKeyRetention` estende as chaves já
  gravadas.
- **Todo access token do emissor dura 15 min** (#180), inclusive o de
  `client_credentials`, que durava 1 h (o padrão do OpenIddict).
- **Nenhum access token, de nenhum fluxo, e nenhum id token gera linha em
  `openiddict_tokens`** (#180, estendendo a #209). O handler passa a se chamar
  `TokenEntryStorageHandler`.
- **O aquecimento do `apps/api` tem três passos independentes** (#180): as chaves
  do emissor, o catálogo de clientes e o bootstrap do primeiro Admin. A falha de
  um não impede os outros, e o que falhou tenta de novo a cada 5 s.

- **O `apps/api` responde `503` em toda rota até carregar as chaves do emissor
  do banco** (#179), inclusive `/health`, com `Retry-After: 5`. O carregamento
  roda em segundo plano logo depois do start e repete a cada 5 s. Com o banco
  inalcançável, o `api` fica `unhealthy` em cerca de 40 s, e o `connectors` e o
  `frontend` não sobem (ver [`docs/deployment.md`](docs/deployment.md)).
- **EF Core 10.0.10 → 10.0.13 em todo o repositório** (#179), exigida pelo
  `OpenIddict.EntityFrameworkCore`. As suítes do `apps/workers` e do
  `apps/inbox` ficaram iguais à baseline, por nome.
- **Revogada a convenção "token sem biblioteca JWT"** (#179). O HMAC continua
  sem biblioteca até sair (#182); o emissor e a validação de token de terceiro
  usam biblioteca mantida.
- **Reescrito o princípio de autenticação do `01`** (#208): "nenhuma chamada de
  rede entre os processos para validar token" passa a "nenhuma requisição espera
  o `apps/api` para ser autenticada". A obtenção das chaves do emissor é a única
  chamada, fora do caminho da requisição, e não afeta o HMAC.
- **Cada instância de `apps/workers` executa até 4 tasks ao mesmo tempo** (#163), em
  vez de uma. O número vem de `TaskConsumer__MaxConcurrentExecutions`
  (`TASK_CONSUMER_MAX_CONCURRENT_EXECUTIONS` no `.env.prod`), que fixa ao mesmo tempo
  quantas mensagens o broker entrega à instância e quantas ela executa. O default 4
  **não foi medido**; a calibração fica na #48. Fora de `[1, 32]` o boot reprova, e o
  log de inicialização registra o valor em vigor. **Uma instância só passa a concluir
  delegação entre agentes**, que antes sempre expirava pelos 120 s sem uma segunda
  instância. Rollback: `1`, que é o comportamento anterior, só reiniciando o
  `workers`. Antes do deploy, conferir o `max_connections` do Postgres (ver
  [`docs/configuration.md`](docs/configuration.md)). O compose e o runbook deixam de
  dizer que o lock de `apps/workers`/`apps/inbox` não é distribuído; `replicas`
  continua 1, cada serviço com o próprio motivo.
- **Trocar o tipo de autenticação de um servidor MCP entre `BearerToken` e
  `CustomHeader` exige credencial nova** (#160). Antes, a credencial em branco
  mantinha o segredo do tipo anterior; agora o `PUT` responde `400` em `credential`
  e o registro não muda. Mesmo tipo com credencial em branco continua mantendo.
- **`authType` só aceita o nome de um tipo** (#160): `"2"`, `"99"` e
  `"None,BearerToken"` eram aceitos e passam a responder `400`. A mensagem de
  valores aceitos lista os três tipos.
- **No formulário de servidor MCP, o 400 do "Testar conexão" vai para os campos**
  (#168), como no envio, com o aviso de que nenhuma conexão foi tentada. Antes
  aparecia como "Falha na conexão", afirmando uma tentativa que não aconteceu.
- **Na edição de um servidor MCP sem autenticação, "Testar conexão" testa a URL
  digitada** (#168), e não mais a salva, que era testada sem nenhum aviso na tela.
  Nos tipos com credencial, credencial em branco e tipo mantido continuam testando
  a configuração salva, e a nota agora diz "configuração", incluindo a URL e o
  nome do header salvos.
- **`apps/workers` deixa de derrubar a resolução de tools de um agente por um
  `AuthType` que não conhece** (#160): só aquele servidor sai da execução, com um
  aviso no log. Ver a ordem de deploy e de rollback em `docs/deployment.md`.
- **O operador recebe `409` ao criar, editar ou excluir documento numa base
  sincronizada** (#102). Reindexar, editar nome e descrição da base e ativar ou
  desativar continuam liberados. O cadastro de base com
  `contentMode: "Synced"` respondia `400` até a #104, que passou a criá-la.
- **O cadastro de base manual recusa `provider` e `folderId`** (#104): qualquer
  valor não nulo, inclusive vazio, responde `400`; `null` conta como ausente.
- **Conteúdo de documento vazio ou só de espaços deixa de ser recusa de forma**
  (#120). Passa a ser recusado pelo extrator, com a mesma mensagem e o código
  `empty-content`, **depois** de procurar a base: numa base inexistente a resposta
  passa de `400` a `404`, e numa base sincronizada, pelas rotas do operador, de
  `400` a `409`. O `content` ausente do corpo continua recusa de forma, sem código.
- **`DELETE /knowledge-bases/{id}` deixa de responder `405`** (#108): a rota existe,
  com `204`, `404` e `409`.
- **A mensagem do `409` de pasta em uso orienta a liberar a pasta** (#136): o
  `detail` do `apps/api` e o texto do cadastro no painel oferecem escolher outra pasta
  ou desativar e excluir a base que a usa, e avisam que a exclusão não pode ser
  desfeita. Até aqui a mensagem era proibida de falar em excluir, porque o painel não
  oferecia a ação. O `code`, o status e as extensões não mudam.
- **Escrita de `/sync` em base excluída no meio da requisição responde `404`**
  (#108). O upsert, a exclusão por referência e a gravação do resultado de ciclo
  respondiam `500` (e o upsert sem mudança de documento, `503`) quando a base sumia
  entre a leitura e a gravação.
- **Token com subject desconhecido passa a receber `403` em `apps/api`** (#102).
  Antes, qualquer subject diferente de `service:inbox`, assinado com a chave
  compartilhada, tinha o acesso do operador. Agora `operator` passa em tudo, cada
  subject de serviço só nas rotas da sua lista, conferida no boot, e o resto é
  recusado. Os chamadores que existiam (`operator` e `service:inbox`) não mudam.

- **No detalhe da base de conhecimento, a Descrição e os agentes que consultam a
  base ficam acima das abas, e aparecem em qualquer uma** (#99). Antes os dois
  cards ficavam dentro da aba Documentos e sumiam ao abrir o Diagnóstico do
  índice. O que é da base fica acima da barra; o que é de cada aba, no painel
  dela. Nenhum comportamento da barra de abas mudou.
- **O card de agentes passa a mostrar cada agente como um chip que quebra na
  horizontal**, em largura cheia: muitos agentes viram mais linhas de chips, não
  um card alto. O cabeçalho mostra a contagem (`7 agentes`) só com a lista
  carregada e não vazia. O agente **inativo** continua identificado **por
  texto** no chip — o protótipo mostrava só o nome, e agente inativo não
  consulta a base.
- **O período escolhido pelo operador passa a viajar entre as duas telas de
  Insights, e a sobreviver a recarregamento e a link colado** (#85). Ele mora no
  endereço — `/insights?period=90d` e
  `/agents/{id}?tab=insights&period=90d` —, nas duas superfícies, e o nome do
  agente no ranking o leva junto. Antes as duas guardavam o período em estado
  local semeado com o mesmo padrão: quem comparava agentes em 90 dias e clicava
  num nome **abria a aba na janela de 30 — sem nada na tela dizendo que a janela
  mudou**. O clique único que a #67 comprou ficava pela metade, e o modo de falha
  era o mais silencioso desta linha: os dois números existem, os dois estão
  certos, e não falam do mesmo período. Era limitação declarada da
  `fechamento-da-l4`, e deixa de ser.
- **O que o endereço carrega é o NOME da janela, não os seus limites**, e isso
  decide qual pergunta o link responde: compartilhado amanhã, ele mostra os
  últimos 90 dias **de amanhã**, porque a janela é rolante por requisito. O
  intervalo concreto continua na tela, ecoado pela resposta. Um endereço com
  instantes absolutos congelaria a janela, contra o requisito vivo de ela ser
  recalculada no instante da consulta — e a interface, que oferece três opções
  num seletor, não tem como produzir nem ler de volta um limite arbitrário.
- **Endereço sem período, ou com período não reconhecido, abre no padrão sem ser
  reescrito** — o mesmo contrato que a identificação da aba já declara, pelo
  mesmo motivo de não poluir o histórico. Todo link já compartilhado continua
  valendo com o significado que tinha.
- **Trocar de aba no detalhe do agente deixa de apagar o resto do endereço.** O
  escritor substituía a busca inteira; passa a alterar só a chave que lhe
  pertence. Não havia sintoma enquanto a aba era o único parâmetro daquele
  endereço — e com o período lá, ir para outra aba e voltar perderia a janela em
  silêncio, que é o mesmo defeito por outro caminho. A mesma forma em
  `KnowledgeBaseDetailPage` ficou registrada como **#96**, com gatilho
  observável: ela não é defeito enquanto aquele endereço tiver uma chave só.
- **O nome do agente no ranking "Consumo por agente" passa a abrir direto a aba
  de Insights do agente** (`?tab=insights`), e não o detalhe dele. Eram dois
  cliques — sem o parâmetro a página cai em "Visão geral" por contrato — e o que
  sustenta a decisão da **#67** é a profundidade estar a um.
- **As três colunas que o protótipo desenha no ranking do sistema — Tasks,
  Tokens por task e Duração p95 — deixam de ser lacuna e passam a ser ausência
  decidida** (#67, fechada pelo caminho "só na aba"). Elas têm fonte, são
  servidas por `GET /insights/agents/{id}` e aparecem na aba do agente. **A razão
  de não entrarem é aritmética**, não custo: as três têm denominadores
  diferentes, e numa linha de seis colunas as contas que o operador faz entre
  elas não fecham — medido, 50% de diferença sobre o mesmo agente. A spec deixou
  de exigir a declaração das colunas junto da tabela, que o requisito vizinho já
  proibia; e a régua de lacunas passou a distinguir **lacuna** (sem fonte, a
  explicação mora na issue aberta) de **ausência decidida** (com fonte em outra
  superfície, a explicação mora no registro e na issue fechada).
- **A página de Insights do sistema passa a consumir o motivo da recusa, e o bloco
  "Recusadas na entrada" deixa de apresentar a população errada.** Ele lia
  `errors.rejectedCount` — a recusa **com** linha de execução, hoje só a de
  profundidade de delegação — sob um rótulo que é da recusa **de entrada**. Enquanto
  era o único número de recusa da tela, o rótulo era impreciso; com os dois medidos e
  servidos desde a etapa 5, ele nomeava um como se fosse o outro. Passa a apresentar
  `rejectedAtEntryCount`, com **o regime de medição próprio dela declarado junto do
  número** — é o terceiro regime da resposta, e o primeiro que a tela rotula.
- **Os motivos da recusa aparecem no card de Motivos, em grupo separado das fases de
  falha.** São duas populações de medição, e o card do protótipo as desenha numa
  lista rasa única — ele é anterior à separação, e uma lista em que a linha 1 é fase
  de execução e a linha 2 é motivo de recusa convida à soma que o card vizinho proíbe
  em texto. **Divergência do protótipo registrada, com gatilho de volta.** Motivo
  desconhecido aparece **cru**, nunca omitido: a soma dos motivos fecha com a
  contagem de recusa de entrada, e omitir um a quebraria sem sintoma na tela.
- **O card de Motivos deixa de declarar regime de medição.** Ele exibia *"embedding
  medido desde…"* na barra de título, e passou a mostrar **três populações de três
  regimes** — fase de falha de execução, falha de indexação e, agora, motivo de
  recusa de entrada. Nomear um deles afirma que tudo ali é daquele, quando dois
  terços não são. **Nota ausente é melhor que nota errada**, e a informação não se
  perde: o card de Falhas declara o regime da recusa no quadro dela, e a página
  declara o de execução no cabeçalho. A nota por grupo fica como saída registrada,
  com issue e gatilho.
- **A contagem de recusa com linha de execução deixa de ser apresentada na página do
  sistema.** O protótipo não tem elemento para ela — não há KPI de taxa de falha
  nesta tela —, e criar um seria anunciar na tela o que se escolheu não mostrar.
  *Servido e não desenhado*, com issue e gatilho (#88).
- **O texto que distingue falha de recusa deixa de enumerar duas das quatro causas.**
  O literal do protótipo cita agente inativo e provedor ou modelo ausentes, e o
  vocabulário coletado tem quatro — faltam provedor sem chave no ambiente e agente
  não encontrado. Era verdade quando foi escrito, e a coleta do motivo tornou falso:
  com os quatro motivos listados ao lado, a frase enumeraria um subconjunto do que a
  tela mostra.
- **O código de parcialidade `rejection-reason-not-collected` sai das duas rotas de
  Insights.** A lacuna que ele descrevia deixou de existir com a coleta do motivo
  (etapa 5), e código de parcialidade que sobrevive à lacuna afirma uma limitação
  que já não há — e ensina o cliente a ignorar os outros.
  `rejections-missing-from-executions` **fica, com o texto intacto**: a recusa de
  entrada continua sem linha de execução, continua fora do percentual de falha, e o
  agrupamento de falha por provedor e modelo continua parcial **por construção**,
  porque duas das causas de recusa são justamente a ausência de provedor ou modelo.
- **Regime de medição declarado e sem instante em configuração passa a reprovar o
  boot de `apps/api`.** Antes a ausência não falhava: ela desligava o recorte
  daquele grupo de métricas, e o período anterior à coleta respondia `0` em vez de
  ausência — número plausível, em silêncio, na rota cujo propósito é preservar essa
  distinção. O aviso existia em comentário, e comentário não reprova nada.

- **Nível de log de produção passa a viver no repositório.** Cada app ganha
  `appsettings.Production.json` com o log de comando de banco do EF Core em
  `Warning` — antes isso era ajustado no ambiente do servidor, fora do
  repositório, e duas fontes do mesmo valor divergem. O `Default` **não** sobe:
  subir esconderia a linha de início da varredura de tasks não-terminais, que é
  a única prova de que ela está registrada. **No deploy, a configuração
  equivalente do ambiente precisa ser removida** — variável de ambiente vence
  `appsettings`.
- **As duas checagens de boot de embedding passam a registrar uma linha ao
  passar.** A de consistência do índice só se manifestava pela consulta que o EF
  imprimia, que a mudança acima silencia; sem linha própria, ela passaria a
  rodar invisível. São duas linhas distintas: "índice vazio, nada a conferir" e
  "índice conferido".

- Enums de `Message` passaram a atravessar a API como **string**, nunca como
  inteiro ordinal — formato de fio agora faz parte do contrato entre
  `apps/inbox` e `apps/frontend`.
- Roteamento do painel migrado para `createBrowserRouter` com
  `RouterProvider`, sem mudança visível, para viabilizar a interceptação de
  navegação.
- A página separada de vínculo MCP deixou de existir, absorvida como aba do
  detalhe do agente; a rota antiga sobrevive como redirect.
- **A rota raiz do painel passou a levar ao inventário**, e não mais à
  listagem de agentes — muda a tela de entrada de todo operador. Junto, o
  login passou a navegar para a raiz em vez de `/agents`, para que o destino
  da entrada tenha uma definição só, na árvore de rotas. A segunda troca não é
  cosmética: a rota tentada não é preservada no redirect para o login e toda
  resposta `401` força aquela tela, então o login é o caminho de entrada
  dominante — sem ela, a maior parte das entradas continuaria caindo na
  listagem de agentes.
- A grade da tela de inventário passou a ter **no máximo quatro colunas**. Com
  seis itens, a grade sem teto quebrava em 5 + 1 justamente na faixa de 1600 a
  1871px de janela; com o teto, fica em 4 + 2 (catálogos em cima, atividade
  embaixo). A regra vale para os seis itens, inclusive os quatro de catálogo. Os
  pontos de quebra abaixo disso não mudaram: 1328, 1056 e 784px.
- Explicação de falha no painel passou a usar `failureReason` em vez da
  mensagem crua da API.
- Imagens Docker passaram a usar a variante default de
  `mcr.microsoft.com/dotnet/*` em vez de `-alpine`, que não traz tz database
  nem ICU.
- Teste de conexão de servidor MCP no formulário passou a escolher o endpoint
  pelo estado da credencial — credencial em branco na edição significa
  "manter a atual".

### Removed

- **A opção do cadastro das 2 etapas** (#220): `Identity__TwoFactor__EnrollmentEnabled`
  (`IDENTITY_TWO_FACTOR_ENROLLMENT_ENABLED` no `.env.prod`) e o `cadastroDisponivel` do
  `GET /account/two-factor`. Se a variável ficar no `.env.prod`, nada a lê.
- **O cadastro e a remoção da verificação por access token** (#220):
  `POST /account/two-factor/setup`, `/confirm` e `/remove`. O cadastro é o do login, e a
  própria pessoa não remove a verificação; em Minha conta saem "Ligar verificação",
  "Remover verificação" e o estado "cadastro indisponível".
- **`POST /auth/login` e o operador único** (#217). Nenhuma rota emite mais o
  token HMAC de operador; os já emitidos valem até o próprio prazo (no máximo
  30 min depois do deploy). Saem `Auth__OperatorUsername`
  (`AUTH_OPERATOR_USERNAME` no `.env.prod`) e `Auth__OperatorTokenLifetime`. Sem
  token, o `apps/api` responde `401` a `/auth/login`, como a toda rota que não
  existe. O HMAC continua validado até a #184 e a #182.
- **O módulo de token do painel sobre `sessionStorage`** (#217), substituído pelo
  módulo de sessão do emissor.

### Fixed

- **A falha do conectar sem provedor volta a Minha conta, e não ao login** (#281): quando o provedor saía da
  configuração, com reinício do `api`, entre o início e a volta do Google, a falha do conectar ia a
  `/entrar?recusa=falha`, com o aviso do login para quem estava logada no painel. Agora ela volta aonde o fluxo
  começou: o conectar a `/account?recusa=falha&provedor=<chave>`, o aceite a `/convite?…` e o login a
  `/entrar?…`, os três com o provedor. O cliente OIDC do `api` passa a ficar registrado também sem provedor, sem
  registração: ele lê o state do fluxo anterior ao reinício e recusa por falta do provedor, como na chave trocada
  (#276). Sem provedor, nada muda para quem não usa o Google: sem pedido de rede, sem rota nova, a checagem de boot
  conferindo o cliente também. A volta com o state que o `api` não reconhece (ausente, forjado, vencido ou já usado)
  continua no `/entrar?recusa=falha`, agora como regra escrita (decisão do dono, 17/11/2026). O guarda do nginx da
  #285 roda nos dois hosts, com e sem provedor.
  - convenção 18, contra o design (~+23 / −19 de produção, ~+270 de casos, ~+65 de duplo, 12 casos): produção
    **+35 / −23** (5 de lógica e 30 de comentário), casos **+459 / −4** (103 linhas são a lista dos endpoints gravada
    da baseline), duplos **+200 / −3** (dois a mais que o previsto: a lista dos endpoints e o gancho de banco
    compartilhado no fixture), **13** casos novos;
  - **Deploy:** só a imagem do `api` (`docs/deployment.md`, "A falha do conectar sem provedor volta a Minha conta
    (#281)").

- **A lista de agentes não perde mais as colunas com descrição longa** (#287): em `/agents`, um agente com
  descrição de ~330 caracteres fazia a tabela passar da largura do card, e só a coluna "Agente" ficava visível,
  sem rolagem. A tabela passa a ter largura fixa por coluna, como a das bases de conhecimento, e a descrição fica
  numa linha, cortada com reticências, com o texto inteiro ao passar o mouse e na página do agente. Abaixo de
  ~1200 px de área útil, os selos da coluna "Estado" também ganham reticências. **Deploy:** só a imagem do
  `frontend`.

- **O retorno do Google chega ao `api` atrás do nginx do stack** (#285): o Google devolve o navegador a
  `/auth/federated/callback` numa navegação de topo, e o bloco de `/auth` do `nginx.conf` do painel desviava essa
  navegação para o shell do SPA, que mostrava "404 Not Found". O login, o aceite de convite e o conectar pelo
  Google não voltavam. O retorno ganha um `location =` próprio, sem o desvio de navegação. Um teste do `api` tira
  do código os caminhos abertos por navegação de topo (o retorno do cliente OIDC, o authorize e o logout do
  emissor) e reprova o que não tiver o próprio bloco exato. **Deploy:** só a imagem do `frontend`
  (`docs/deployment.md`, "O retorno do Google chega ao `api` pelo nginx (#285)").

- **O log do `api` não leva mais o `sub` e o e-mail do Google nem o `code_verifier`** (#277): a biblioteca
  OIDC (OpenIddict) gravava o userinfo do Google e o pedido de token em `Information`, também em produção,
  desde a #189. O `appsettings.json` fixa o `OpenIddict` em `Warning` em todo ambiente; baixar esse nível
  expõe esses dados de novo. Os testes passam a capturar também as categorias da biblioteca.

- **A chave do provedor trocada no meio do login não dá mais `500`** (#276): com a chave renomeada e o
  `api` reiniciado, o retorno de um fluxo em andamento respondia `500`; agora recusa com `falha`, no login,
  no conectar e no aceite de convite.

- **A busca e o filtro das Aplicações externas não piscam mais na primeira carga** (#272): a
  linha da busca e do filtro só aparece depois da primeira resposta com dados, como nas listas de
  agentes e de bases. Numa instalação sem aplicação, ela aparecia durante a carga e sumia com a
  lista vazia. Nas buscas seguintes, ela continua na tela durante a carga e no erro.

- **O filtro de estado das Aplicações externas no padrão das outras listas** (#270): a lista
  suspensa com o rótulo "Estado" vira o controle segmentado "Todas | Ativas | Desativadas", na
  linha da busca e sem rótulo visível ("Estado" fica como nome acessível), como nas listas de
  agentes e de bases e no quadro `AplicacoesLista` corrigido (versão 69). A linha da busca e do
  filtro some na lista vazia e continua na busca sem resultado. A busca no servidor não muda.

- **A lista de Aplicações externas carrega atrás do nginx do stack** (#268): o bloco do `api` no
  `nginx.conf` do painel não tinha `applications`, e o `GET /applications/` recebia o `index.html`
  com `200` no lugar do JSON. A regex ganha o prefixo, e um teste em cada app (`api`, `inbox`,
  `connectors`) compara as rotas do host construído com os blocos do nginx, nos dois sentidos, com
  as exceções nomeadas (`/health`, `/sync` e os blocos exatos do emissor). Rota nova sem prefixo
  reprova na suíte de quem a criou.

- **Senha ou código errado não desloga mais** (#246): as rotas que conferem a senha ou o
  código de quem chama respondem `401`, como o token recusado, e o painel renovava,
  repetia o pedido com a mesma senha (duas falhas no bloqueio) e, no segundo `401`,
  encerrava a sessão. O `401` com corpo `application/problem+json` passa a voltar à tela
  sem renovar; o `401` de token, sem corpo, continua renovando. Um teste em cada app fixa
  que o `401` de token não traz esse corpo. A #247 troca o critério por um campo de tipo.
- **O "Sair" não mostra mais o `/entrar` por um instante** (#246): a aba que sai mostra só
  "Saindo…" até o navegador ir ao logout do emissor. As outras abas seguem ao `/entrar`
  como antes.

- **Campo de senha com erro anunciado como inválido** (#170, na #245): o `PasswordInput`
  do Mantine não põe `aria-invalid` no campo com erro, e o leitor de tela não o anunciava.
  Todo campo de senha do painel passa a ser o `PasswordField`, que marca o atributo,
  inclusive os tokens do WAHA e do Telegram; um teste da suíte e o ESLint barram o
  `PasswordInput` direto.

- **Login do usuário sem senha gravada** (#181): passa pela verificação contra o hash
  fictício, como o e-mail sem conta. Antes respondia sem derivar nada, e o tempo de
  resposta revelaria um convite pendente.
- **A segunda mensagem de uma conversa ocupada falhava no lock de contexto** (#162).
  Com o agente ainda respondendo a primeira mensagem, o inbox despachava a segunda,
  ela esperava a primeira terminar por no máximo 30 s e, se a primeira demorasse
  mais, terminava em falha, e o contato recebia *«Não consegui responder agora»*.
  Com duas réplicas de `apps/workers`, como o piloto roda, isso já acontecia. Agora
  o inbox segura a mensagem seguinte da conversa até a anterior terminar, e o que
  chegar nesse meio-tempo sai junto, num disparo só, na ordem em que chegou. No
  painel, essas mensagens ficam "pendentes" até a primeira resposta, em vez de irem
  para "em processamento" e falharem. A espera tem teto de 10 min
  (`Debounce__SessionSerializationMaxWait`), para uma execução que nunca termina não
  prender a conversa; valor menor ou igual a zero ou à janela de debounce impede o
  boot. Cliente A2A externo que manda duas mensagens ao mesmo tempo no mesmo
  `contextId` continua sujeito aos 30 s, por contrato
  ([`docs/a2a-integration.md`](docs/a2a-integration.md)). O deploy é só do
  `apps/inbox`, sem migration.

- **"Testar conexão" na edição de servidor MCP testava o tipo antigo** (#168):
  trocar o tipo de autenticação e deixar a credencial em branco testava o servidor
  salvo, com o tipo anterior, e mostrava o resultado como se fosse o da tela. Agora
  o botão fica desabilitado, com a nota "Para testar o tipo novo, informe a
  credencial nova".

- **Conversa ficava sem resposta e sem aviso quando o push da task não chegava ao
  inbox** (#47). A `PendingDispatch` em `Dispatching` só saía desse estado pelo push de
  `apps/workers`; quando ele falhava, chegava antes de o inbox gravar o `TaskId`, ou
  nunca era enviado (parada do worker logo depois do estado terminal), a conversa
  ficava parada para sempre, e uma parada do inbox com mensagem em voo perdia a
  resposta do agente. Agora:
  - uma varredura de `apps/inbox` consulta pelo `GetTask` a task de cada disparo em
    `Dispatching` e, quando ela terminou há mais de 2 min sem push, resolve o disparo
    exatamente como o push resolveria;
  - disparo sem `TaskId` há mais de 10 min é encerrado como perda;
  - a parada do inbox espera o envio em voo (até 8 s) e não reivindica trabalho novo;
  - todo desfecho em que nenhuma resposta virá — task em falha, rejeição, esgotamento
    de tentativas, perda — manda ao contato o aviso *«Não consegui responder agora.
    Pode tentar de novo em instantes?»*, e as mensagens de entrada de task em falha
    passam a `Failed` no painel, em vez de "Concluído".

  O deploy tem uma migration (`AddReconciliationClaimedAt`) e segue o runbook de
  redeploy com migration. As linhas que já estão em `Dispatching` precisam ser lidas
  e limpas antes do primeiro boot, ou a primeira varredura entrega o acúmulo.

- **Com o RabbitMQ fora do ar, documento gravado ficava sem indexação, e na base
  sincronizada para sempre** (#138). Cadastro, atualização, reindexação e upsert de
  `/sync` gravavam o documento, respondiam `500` e não enfileiravam nada; no upsert,
  o ciclo seguinte respondia `Unchanged` e o documento nunca era indexado. Agora a
  escrita grava um pedido de indexação junto com o documento e responde o sucesso de
  sempre, e o pedido é publicado com confirmação do broker no fim da escrita ou por
  uma varredura de 30 s, quando a fila volta. Os documentos que já estavam em
  `Pending` ganham pedido na migração, e os que tinham mensagem na fila são
  indexados uma segunda vez, na mesma revisão, sem dado errado.

- **Uma chamada de saída do worker presa na conexão segurava a conversa e
  derrubava a mensagem seguinte** (#46). Nenhuma chamada HTTP de `apps/workers`
  tinha timeout de conexão: se o SYN ficava sem resposta ou o TLS não completava, a
  chamada esperava o timeout total, vezes as retentativas do SDK (300 s no chat e
  no embedding OpenAI, 100 s no Gemini, 60 s no MCP), com o lock de contexto em
  posse, e a próxima mensagem da conversa desistia em 30 s. Agora LLM dos três
  provedores, embedding e MCP desistem de conectar em 5 s por tentativa: ~20 s no
  OpenAI (4 tentativas), ~15 s no MCP, ~5 s no Anthropic e no Gemini, por chamada.
  O servidor MCP inalcançável continua saindo do conjunto de tools em vez de
  derrubar a task. A chamada que não conecta continua falhando, só que no prazo:
  com IPv6 com rota e sem conectividade, o contorno
  `DOTNET_SYSTEM_NET_DISABLEIPV6=1` segue necessário onde já é usado.

- **Parar o worker com uma execução em voo levava 60 s e terminava com o processo
  morto no meio** (#49). `TaskJobConsumer.StopAsync` fechava canal e conexão do
  RabbitMQ antes de cancelar a execução; o fechamento do canal esperava o callback,
  que esperava um cancelamento que ainda não tinha vindo. Agora a parada cancela o
  consumidor no broker, cancela a execução e só então fecha, e retorna sem esperar os
  prazos de fechamento. A execução interrompida pela parada deixa a task em
  `working` e devolve o job à fila explicitamente, para outro worker, em vez de
  depender de um `nack` que lançava; a reentrega executa a task normalmente. Não há
  mais log de erro **na parada**; a reentrega ainda gera duas linhas `fail:` do EF
  Core (`Database.Command` e `Update`) ao reabrir a métrica da execução,
  registradas na #126.

- **Duas atualizações simultâneas do mesmo documento de conhecimento não gravam mais
  a mesma revisão** (#102). Antes, as duas liam a revisão N e gravavam N+1, e a
  indexação de um texto podia terminar por último e deixar no índice os fragmentos
  do texto que perdeu, com o documento marcado como indexado. Valia para a edição
  pelo operador desde a etapa de catálogo, e para o upsert da sincronização. Agora a
  revisão é token de concorrência: a escrita que perde é reaplicada sobre a outra e
  fica com a revisão seguinte. Duas perdas seguidas respondem `503` com
  `Retry-After`, sem gravar nada.

- **O card "Agentes que consultam esta base" dizia que não tinha conseguido
  carregar os agentes enquanto eles ainda estavam carregando** (#99). A página
  repassava o mesmo valor vazio no carregamento e na falha, e o card afirmava uma
  falha que não tinha acontecido. Agora ele recebe o estado da consulta e mostra
  "Carregando agentes..." até a resposta, sem texto de falha, sem estado vazio e
  sem contagem. O mesmo defeito no detalhe do servidor MCP está na #112.
- **A lacuna declarada tinha uma forma que a própria spec proíbe, e ela era o
  PADRÃO.** O componente de lacuna declarada — o texto que nomeia uma métrica sem
  fonte — oferecia duas formas: uma linha no peso de subtítulo e um quadro de moldura
  tracejada. A segunda ficou **sem nenhum consumidor** quando os três rodapés de
  lacuna da página do sistema foram removidos, e continuou sendo a forma que saía por
  padrão — de modo que uma lacuna nova, escrita sem escolher nada, renderizava
  exatamente o quadro que o requisito *"coluna sem fonte sai sem deixar quadro no
  lugar"* proíbe. Era defeito latente, não preferência de estilo: o caso proibido era
  o barato e o permitido é que precisava ser pedido. **A forma foi removida inteira**,
  em vez de só deixar de ser o padrão — assim a escolha errada deixa de existir, e não
  depende de cada tela nova lembrar de recusá-la. **Nenhuma mudança no que o operador
  vê:** as duas lacunas em tela já usavam a forma que ficou, e a árvore renderizada
  delas é idêntica à anterior. O caso de teste que cobria a forma removida saiu junto
  com ela — ele era o motivo de a orfandade nunca ter aparecido numa varredura de
  cobertura.

- **Falha de agente sumia da coluna "Falhas" do ranking "Consumo por agente", por
  dois caminhos independentes.** *(1)* As linhas da tabela nasciam só da agregação
  de **tokens**, que depende de chamada ao provedor — então **agente que falhou
  antes de chamar o provedor não tinha linha nenhuma**, e as falhas dele não
  apareciam em lugar nenhum da página. Era a ausência pura: ninguém repara numa
  linha que não existe, e a população escondida é justamente a da falha de
  **configuração**. No dado de dev um agente com 2 falhas em 2 tasks, com provedor
  e modelo nulos, estava invisível. *(2)* As contagens de falha eram colapsadas
  num mapa por agente, e **a entrada que sobrevivia era a de MENOR contagem** —
  a resposta agrupa a falha por agente, provedor e modelo e ordena por contagem
  decrescente, então um agente que trocou de provedor dentro do período aparecia
  com um pedaço do total, com cara de total. Não era erro aleatório: era viés para
  baixo, sempre, e com número que continua plausível. A população da tabela passa a
  ser a **união** de quem consumiu com quem falhou, e a contagem passa a ser a
  **soma** das linhas do agente. Agente que falhou sem consumo medido entra com a
  célula de Tokens **vazia** — nunca `0`, que afirmaria que o provedor foi chamado
  e reportou zero. O destaque em vermelho passa a ser calculado sobre a população
  inteira, sem o que a linha recuperada poderia ser a maior da coluna e não sair
  destacada.

- **A série diária de Insights não distinguia "dia não medido" de "dia medido e
  sem uso" — as duas metades da distinção que a linha de métricas existe para
  preservar.** A spec exigia omitir o dia anterior ao início do regime **e**
  emitir `0` para o dia medido e vazio; só a primeira estava implementada,
  porque a consulta era um `group by` sobre as linhas existentes. Os dois casos
  sumiam idênticos, e o cliente não tinha como separá-los. Medido contra a rota
  real: uma janela de 31 dias devolvia série **vazia**, com 29 dias não medidos
  e 2 medidos e vazios colapsados. A série passa a ser **densa** — um ponto para
  todo dia medido —, e a ausência de um dia passa a significar uma coisa só. Os
  dias posteriores ao instante da consulta também são omitidos: emitir `0` para
  dia que ainda não aconteceu afirmaria medição sobre o futuro. O mapa por
  **dia da semana** recebeu o mesmo tratamento, e o **dia de pico** deixou de ser
  eleito quando nada foi medido — sem isso, sete contagens zeradas fariam domingo
  virar "pico" de um período em que nada aconteceu. Corrigido nos **dois**
  escopos, sistema e agente, que têm consultas distintas. `TokenCount` continua
  nulo no dia vazio: "foram zero tasks" e "não há token a relatar" são
  afirmações diferentes.

- **A página de Insights do sistema não recebia dado nenhum: a rota existia,
  respondia, e não era alcançada.** `GET /insights/system` devolvia **`200` com
  HTML** — o shell do SPA — em vez do agregado, com ou sem token, porque o
  prefixo `insights` não estava na lista de prefixos que o nginx do stack
  encaminha para `apps/api`. A requisição caía no fallback de SPA, e a
  autenticação nem chegava a ser exercida. Chamada **de dentro** do container,
  a mesma rota respondia `401`, o que isolou a causa no roteamento e não no app.
  É a **quinta** vez que um prefixo servido fica fora da lista do nginx. A rota
  **não mudou** — só passou a ser alcançável —, e a entrada cobre também as
  rotas sob `/insights/`, sem precisar de uma entrada por rota. e o piloto é Gemini:
  toda conversa acima de dez turnos crescia sem parar.** A requisição de resumo
  terminava sempre em turno de modelo — por construção do pacote de compactação,
  que só derruba a contagem de turnos ao excluir também o grupo de assistente —
  e o Gemini recusa essa forma com `400 "Requests ending with a model turn are
  not supported."`. Sem resumo, a entrada crescia ~300 a 500 tokens por turno,
  sem teto: as duas conversas do piloto chegaram a 5.405 e 14.520 tokens.
  **A falha era invisível por construção**, não por nível de log: a estratégia
  do pacote captura a exceção, restaura os grupos e avisa num logger nulo,
  porque o provider era construído sem `loggerFactory`. Seis chamadas de
  compactação no piloto, seis falhas, nenhuma linha em log nenhum. Corrigido no
  ponto que já era nosso: a requisição de resumo passa a terminar em mensagem de
  usuário quando a porção resumida termina em assistente, sem alterar o
  histórico. Verificado contra o Gemini real (22/09/2026, `gemini-3.6-flash`,
  chave de dev): a compactação passa a devolver resumo, e a entrada do turno
  seguinte para em ~1.490 tokens em vez de subir.
- **Falha de resumo deixa de ser silenciosa.** O provider de compactação passa a
  receber o `loggerFactory` do host, então a próxima falha — de qualquer
  natureza — aparece como aviso no primeiro dia, e não depois de um diagnóstico
  de dois dias.
- **`HttpStatus` das chamadas ao Gemini era sempre nulo em `provider_calls`.** As
  exceções do SDK do Gemini derivam de `HttpRequestException` mas declaram o
  status numa propriedade própria, deixando nula a da classe base — e a
  correspondência por tipo lia a da base. Todo erro HTTP daquele provedor
  gravava nulo, inclusive `400` e `429` legítimos. O `400` deste defeito estava
  gravado e foi descartado assim.
- **Log da requisição ao provedor de LLM não distinguia sucesso de falha.** A
  linha era escrita num `finally`, sem campo de resultado: "Chamada ao LLM
  concluída" saía igual para as duas. Agora são linhas distintas, com `TaskId` e
  finalidade (turno × resumo) nas duas, e tipo da exceção e status HTTP na de
  falha — casar log com tabela deixa de depender de as durações serem únicas.

- **Mensagem reentregue pelo RabbitMQ reexecutava uma task já concluída.** Se o
  worker parasse entre gravar o estado final da task e confirmar a mensagem, a
  mensagem voltava à fila e a task era executada de novo a partir de
  `completed` — o LLM era chamado outra vez e o estado reescrito. Task lida em
  estado final (`completed`, `failed`, `rejected`, `canceled`) passa a ser
  ignorada, com log de aviso, e a mensagem é confirmada. Task em `working`
  continua sendo retomada. A continuação de uma conversa não é afetada: ela
  sempre chega como task nova, porque o protocolo A2A recusa mensagem para task
  em estado final.
- **`tests/InboxOrchestratorRoundTrip.Tests` não compilava** desde a mudança de
  assinatura do resolvedor de delegação (`sourceTaskId`), por um duplo de teste
  que não acompanhou a interface.

- **Documento grande não indexava: a chamada de embedding ia inteira, sem
  teto**. `apps/workers` mandava **todos** os fragmentos do documento numa
  chamada só ao gerador de embedding. Medido no piloto de 20/09/2026 (gateway
  do `.env.prod`, modelo de 4.096 dimensões): um documento de ~442 fragmentos
  falhou com `502 upstream_error` nas **três** tentativas — inclusive isolado,
  sem outra indexação concorrendo —, enquanto as duas metades dele (267 e 175
  fragmentos) indexaram normalmente. A chamada passa a ser **loteada, em lotes
  sequenciais**, com o tamanho em `Embedding__BatchSize` (nova variável de
  ambiente `EMBEDDING_BATCH_SIZE`, **opcional**, padrão **250**). A persistência
  não mudou: os fragmentos continuam sendo substituídos integralmente numa
  transação única, e a retentativa continua sendo do documento inteiro, três
  execuções — uma execução continua sendo uma tentativa, que é o que faz a tela
  de documentos poder dizer "três tentativas" sem mentir.
  **O padrão 250 é provisório e está escrito como tal**: 267 fragmentos passaram
  e 442 falharam, e o *formato* do teto do gateway (por número de entradas, por
  bytes do corpo, ou por tempo de resposta) **não foi estabelecido**. Se a
  indexação de um documento grande falhar com `502`, baixe
  `EMBEDDING_BATCH_SIZE` e reindexe — variá-lo é como o teto é descoberto.
  Valor menor ou igual a zero **reprova o boot** de `apps/workers`, com o valor
  encontrado na mensagem, e **não** é corrigido em silêncio: um valor trocado
  automaticamente invalidaria a medição que o parâmetro existe para permitir.

- **Um ciclo de delegação `A→B→…→A` travava a conversa, e o cadastro o
  aceitava**: a task do agente de origem segura o lock que serializa a conversa
  (`pg_advisory_lock`) enquanto espera o alvo, e a task do **mesmo** agente mais
  adiante na cadeia bloqueia nesse mesmo lock. Medido com quatro instâncias de
  `apps/workers`: **acrescentar réplica não resolve**, porque o recurso disputado
  é o lock e não o consumidor — e o teto de profundidade da cadeia não cobre,
  porque a checagem roda antes da aquisição do lock e um ciclo de dois saltos
  trava bem abaixo do teto. `apps/api` recusava só a auto-delegação de um salto;
  o resto era requisito explícito de que ciclo era permitido.
  `PUT /agents/{id}/delegations` passa a responder **400** para qualquer conjunto
  que feche ciclo de qualquer comprimento, com o **caminho nomeado** na mensagem
  — porque o vínculo a desfazer pode estar em outro agente. A avaliação considera
  o grafo **como ele ficaria depois da substituição**, então desfazer um ciclo já
  cadastrado continua sendo aceito, e caminhos múltiplos sem ciclo continuam
  permitidos. A correção é só de cadastro: `apps/workers` não mudou, porque o
  cadastro é o único ponto que escreve os vínculos.
- **Uma task podia ficar presa em `working` para sempre, e a mensagem do
  usuário sumia sem erro nenhum**: `apps/workers` adquiria o lock que serializa
  a conversa (`pg_advisory_lock`) **fora** do `try` que trata falhas. O
  `pg_advisory_lock` não tem timeout, mas o `CommandTimeout` do Npgsql (30 s)
  tem — ao estourar, a exceção escapava do método inteiro, a mensagem do
  RabbitMQ era descartada e a task nunca alcançava estado terminal. Em cadeia, a
  `PendingDispatch` de `apps/inbox` ficava em `Dispatching` para sempre e o
  contato nunca recebia resposta. O caminho é o de um contato que manda a
  segunda mensagem enquanto o agente ainda responde a primeira, e **só existe a
  partir de duas instâncias** de `apps/workers` — que é o que a delegação entre
  agentes exige. A falha na aquisição passa a terminar a task em `failed`, o que
  dispara a push notification e resolve a `PendingDispatch` pelo caminho que já
  existia. Falhas que antes eram silenciosas passam a ser visíveis; elas não são
  novas.
- **Cada falha ao adquirir esse lock pendurava uma conexão Postgres**: o escopo
  de serviço criado para o lock não era descartado quando a aquisição falhava, e
  a conexão já aberta nunca voltava ao pool. Enquanto a falha era exceção não
  tratada isso era raro; ao virar caminho de operação, passaria a ser um
  vazamento por ocorrência, e o pool esgotado deixaria o worker sem conseguir
  nem gravar as próprias falhas.
- **A contagem de mensagens recebidas da tela de entrada nunca chegava ao
  `apps/inbox`**: o prefixo `messages`, que ganhou rota de nível superior com
  `GET /messages/summary`, não foi acrescentado ao nginx do stack de servidor. A
  chamada caía no fallback de SPA e respondia `200` com HTML, para todo mundo,
  em todo carregamento. É a quarta vez que um prefixo servido fica fora da lista
  do nginx. A nota de conferência do arquivo passa a listar também os quatro
  falsos positivos que os greps devolvem.
- **O browser podia servir o shell do SPA no lugar da resposta da API**: o nginx
  devolve, para a mesma URL (ex. `/agents`), o shell numa navegação e JSON num
  `fetch()`. O `index.html` saía sem `Cache-Control`, e o browser o guardava por
  heurística. Depois de um refresh em `/agents`, a lista de agentes deixava de
  carregar, com a requisição servida do cache de disco sem chegar ao servidor.
  O defeito só aparecia com o deploy já envelhecido. O shell passa a sair com
  `Cache-Control: no-store`, e os assets com hash de conteúdo continuam
  cacheáveis.
- **Três prefixos de API não eram roteados pelo nginx do stack de servidor, e
  caíam no fallback de SPA**: `internal`, `knowledge-bases` e `knowledge-index`
  respondiam `200` com HTML onde o consumidor esperava JSON — a resposta errada
  com o status certo. O mais caro era `internal`: `apps/workers` entrega a push
  notification em `/internal/push-notifications`, então a task completava, o
  agente respondia, e **nada saía no canal**, sem erro em lugar nenhum.
  `knowledge-bases` e `knowledge-index` quebravam o painel de bases e a aba de
  diagnóstico do índice. A lista de prefixos do nginx passa a ser derivada dos
  prefixos que `apps/api` e `apps/inbox` de fato servem, com o comando de
  conferência escrito no próprio arquivo, em vez de mantida de memória — foi por
  enumerar, e não por lembrar, que o terceiro apareceu.
- **O compose de produção não entregava a seção `Embedding` a `apps/workers`**:
  o boot passava, porque a checagem de consistência do índice não diverge de um
  índice vazio, e a **primeira indexação** falhava com modelo vazio e dimensão 0
  — erro longe da causa. `Embedding__Provider`, `__Model` e `__Dimensions`
  passam a ser interpoladas, e as duas últimas são obrigatórias.
- **`ANTHROPIC_API_KEY` e `GEMINI_API_KEY` não chegavam a processo nenhum no
  stack de servidor**: `.env.prod.example` as oferecia e `docs/configuration.md`
  prometia o mapeamento, mas nenhum serviço do compose as consumia — só OpenAI
  funcionava. Passam a ser interpoladas em `apps/api` e `apps/workers`.
- **Variável de ambiente ausente produzia configuração insegura em silêncio**:
  sem `--env-file .env.prod`, o Compose lia `.env` ou nada, e todo `${VAR}`
  virava string vazia — o Postgres subia **sem senha configurada**. As variáveis
  cuja ausência tem esse efeito passam a ser obrigatórias na interpolação, com
  mensagem que diz o que fazer, e o Compose falha ao processar o arquivo em vez
  de criar serviço nenhum.
- **Credencial funcional de serviço externo commitada em arquivo versionado**:
  `apps/workers/.../appsettings.Development.json` trazia endpoint de gateway
  interno e chave de API, entregues a todo clone do repositório. A chave foi
  rotacionada e os campos passam a `changeme`. O worker agora exige
  `OpenAI__BaseUrl`/`OpenAI__ApiKey` no ambiente para o ambiente híbrido de
  desenvolvimento, e `docs/development.md` registra que sem elas toda task
  termina `failed`.
- **`.env.example` publicava Postgres e RabbitMQ em portas que os
  `appsettings.Development.json` versionados não usavam**: copiar o exemplo como
  a documentação manda fazia os três apps falharem a conexão, com sintoma de
  banco fora do ar. O exemplo passa a trazer `15532`/`15772`/`15872`, que é o
  que os `appsettings` esperam.

- **Documentação do custo da busca vetorial citava um volume de disco como se
  fosse orçamento de latência**: `docs/architecture.md` registrava 7.500
  fragmentos como referência de armazenamento, e o gatilho do índice ANN falava
  em "p95 acima de 200 ms" sem volume nenhum — dois números sobre a mesma
  grandeza aparente, respondendo a perguntas diferentes. Medido agora, os mesmos
  7.500 fragmentos **numa única base** custam ~333 ms de busca exata, já acima do
  teto. A documentação passa a separar os dois: 7.500 é volume de **disco**; o
  volume de **latência** é ~4.300 fragmentos **na maior base** — e é a maior base
  que conta, porque a consulta filtra por `KnowledgeBaseId`. Junto, fica
  registrado que a primeira consulta após ociosidade custa ~265 ms mesmo com
  poucos fragmentos, por leitura de TOAST.

- **Vazamento de pool de conexões HTTP por mensagem em `apps/workers`**: o
  `IChatClient` era construído a cada mensagem e nunca descartado, e os SDKs de
  Gemini e de Anthropic instanciam um `HttpClient` próprio por client — então
  cada mensagem processada deixava para trás um pool de conexões inteiro.
  Medido: **~44 descritores de arquivo por mensagem, sem retorno**, em duas
  instâncias (322→366 e 323→367). O processo degradava com o tempo de execução
  e parava de responder depois de horas, com as chamadas estourando em 100 s
  esperando **conexão do pool**, não resposta do servidor. O SDK da OpenAI usa
  um `HttpClient` estático compartilhado e por isso não vazava — foi essa
  assimetria que manteve o defeito invisível, já que a indexação de bases de
  conhecimento só usa OpenAI e rodava sem sintoma enquanto o chat degradava. O
  client passa a ser resolvido uma vez por par `(provider, model)` e reutilizado
  pelo resto da vida do processo, que é o que a documentação do próprio
  `IChatClient` sempre pediu. Junto, entra o instrumento que faltava: a
  **duração de cada requisição ao provedor de LLM** passa a ser registrada em
  log, medindo a requisição em si e não o turno inteiro do agente — o
  diagnóstico deste defeito custou caro exatamente por não existir essa
  separação. **Rotação de chave de provedor exige reiniciar o processo**, agora
  registrado em `docs/configuration.md`.

- **Colisão silenciosa de nome de tool no conjunto entregue ao LLM**: as tools
  MCP e as de delegação eram concatenadas sem que nenhum dos dois lados
  soubesse que dividia espaço de nome com o outro, e o lado MCP não
  deduplicava nem contra si mesmo. Quando dois nomes coincidiam, o primeiro
  vencia sem erro e sem log — o operador cadastrava uma tool e o agente
  chamava outra, sem rastro. O caminho alcançável era entre servidores MCP:
  dois nomes que diferem só em pontuação sanitizam para a mesma cadeia, e dois
  nomes longos com o mesmo prefixo colidem na truncagem de 64 caracteres.
  Colisões passam a ser resolvidas renomeando (nunca descartando), com
  precedência declarada, aviso no log e conjunto de nomes estável entre
  execuções.
- **Sufixo de dedupe ultrapassando o limite de 64 caracteres** na resolução de
  tools de delegação, quando a base já estava no limite.
- **Ordem não determinística na resolução de tools MCP**: a consulta de
  vínculos não tinha ordenação, então a ordem vinha do plano do Postgres e com
  ela mudava qual tool ganhava o nome-base num desempate.
- **Perda silenciosa de dados na edição de agente pelo painel**: o `PUT` era
  enviado sem `description` e `skills`, e o endpoint trata ausência como
  "limpar", de modo que toda edição pelo painel apagava o que havia sido
  cadastrado via API. Os campos passaram a ser obrigatórios no tipo de
  entrada, para o compilador impedir a regressão.
- **Perda de mensagem sob concorrência no orquestrador de debounce**, causada
  por aliasing de change tracker do EF Core após releitura na mesma instância
  de `DbContext`.
- **Ausência de índice único protegendo `Session` contra concorrência**:
  índice único parcial (`sessions."ContactId" WHERE "ClosedAt" IS NULL`)
  passou a garantir no banco no máximo uma sessão aberta por contato.
- **Divergência de encoding entre apps** em dois codecs que serializavam
  payload A2A sem as opções usadas pelo resto do pipeline, produzindo
  payloads estruturalmente diferentes com os campos corretos.
- **Exceção escapando da degradação graciosa** em três pontos da mesma
  família, em que o `try/catch` existia mas a chamada que mais realisticamente
  falha estava posicionada fora dele — em um `BackgroundService` de varredura,
  na recepção de push notification e na decifragem de credencial.
- **Nome de propriedade com sigla saindo errado no fio**: a política camelCase
  minúscula apenas a primeira letra, então `A2A` ia como `a2A` e o consumidor
  que lia `a2a` recebia campo ausente.
- **Instabilidade da suíte do frontend** causada pelo prazo padrão de um
  segundo das consultas assíncronas, curto para dropdowns em portal sob
  paralelismo.
- **Tons fixos de superfície quebrando em um dos esquemas de cor**, em três
  pontos do painel — fundo da página, faixa de cabeçalho e linha selecionada
  — por usar valor que não troca de ponta da escala entre temas.
- **O `apps/inbox` aceitava qualquer token validamente assinado como se fosse o
  operador** (#116). A política padrão só exigia autenticação, e um token de
  serviço (`service:inbox`, que o próprio app assina, ou `service:connectors`)
  tinha acesso a canais, contatos, sessões e mensagens; medido antes da correção,
  um `service:connectors` criava canal. Agora só o subject `operator` é autorizado
  nas rotas autenticadas, e qualquer outro recebe `403`. As rotas anônimas
  (`/health`, webhooks de canal, push notification) não mudam.

[Unreleased]: https://github.com/aldovrando-oliveira/buteco-agentes/compare/v1.2.0...HEAD
[1.2.0]: https://github.com/aldovrando-oliveira/buteco-agentes/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/aldovrando-oliveira/buteco-agentes/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/aldovrando-oliveira/buteco-agentes/releases/tag/v1.0.0
