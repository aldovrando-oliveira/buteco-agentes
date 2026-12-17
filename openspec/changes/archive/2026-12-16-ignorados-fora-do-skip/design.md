## Context

- **Issue:** #384, a F4b da #357 e a seção 1 da #381.
- **Base:** `main` em `72e0e08` (merge do PR #390, a F4-0).
- **Branch:** `test/384-ignorados-fora-do-skip`, no worktree `.claude/worktrees/ignorados-fora-do-skip`.
- **Baseline:** `.claude/worktrees/384-baseline`, destacado em `72e0e08` e limpo.
- **Saídas:** `~/.cache/buteco-agents/ignorados-fora-do-skip/`.
- **Roteiros:** os de `scripts/medicao/` do repositório (F4-0), nunca os do cache.

### O levantamento na `main` do dia

`scripts/medicao/ignorados.sh .claude/worktrees/384-baseline`, em 16/12/2026, saiu com código 1. Saída em
`ignorados-main-72e0e08.txt`:

```
dotnet	apps/api/tests/Buteco.Api.Tests/Identity/IdentityTokenPruneQueryPlanTests.cs:20	Skip = "Medição: defina BUTECO_MEDICAO=1.";
dotnet	apps/connectors/tests/Buteco.Connectors.Tests/ManualGoogleDriveTests.cs:23	Skip = "Manual: defina GoogleDrive__ServiceAccountKeyBase64 e CONNECTORS_MANUAL_FOLDER_ID.";
```

São as duas linhas da #381. Não há outra.

### O plano de hoje, medido antes da proposta

**Como:** `BUTECO_MEDICAO=1 FILTRO='FullyQualifiedName~IdentityTokenPruneQueryPlanTests' scripts/medicao/suite.sh
<baseline> … build-api filt-api`, em `72e0e08`, em 16/12/2026 às 00:27. Saída em `plano-main-72e0e08/` (o `.trx` tem o
SQL e o plano completos).

**Condições:** CPU 100 em todas as amostras, `APROVADA`, 1 contêiner `pgvector:pg18`, 150.000 tokens e 1.500
autorizações, com `ANALYZE`. A duração do caso foi de 9 s, com a subida do contêiner próprio.

| Consulta | Execution Time | Nós de acesso a `openiddict_tokens` / `openiddict_authorizations` |
|---|---|---|
| lote do `PruneAsync` de tokens | 47,0 ms | **`Seq Scan on openiddict_tokens o`** (lado de fora do `Hash Semi Join`); `Index Scan using PK_openiddict_tokens` (subconsulta); `Index Scan using PK_openiddict_authorizations` |
| lote do `PruneAsync` de autorizações | 4,4 ms | **`Seq Scan on openiddict_authorizations o0`**; `Index Only Scan using IX_openiddict_tokens_AuthorizationId` (anti join); `Index Scan using PK_openiddict_authorizations` |
| revogação por autorização | 2,8 ms | `Index Scan using PK_openiddict_authorizations`; `Bitmap Index Scan on IX_openiddict_tokens_AuthorizationId`; `Index Scan using PK_openiddict_tokens` |
| revogação por subject | 51,7 ms | `Bitmap Index Scan on IX_openiddict_tokens_ApplicationId_Status_Subject_Type` (skip scan, `Index Searches: 7`) |

**O que isso confirma da D6 da #209** (`openspec/changes/archive/2026-10-27-limpeza-tokens-openiddict/design.md`):

- nenhum índice foi criado para essas consultas. Os quatro índices usados vêm da migração `AddIdentityIssuer`
  (`20261024060713_AddIdentityIssuer.cs`, linhas 144–169) ou são PK;
- o `Seq Scan` do prune de tokens é a forma do `DELETE … WHERE "Id" IN (… LIMIT 1000)` do OpenIddict, e não índice
  faltando. Um índice em `"CreationDate"` não mudou o plano, como a D6 registrou.

### O Drive: o que existe hoje

- **`GoogleDriveFolderContentSourceTests`** (21 casos): usa o `GoogleDriveTestKit`, que monta à mão o
  `GoogleServiceAccountTokenSource`, o `GoogleDriveClient` e o `GoogleDriveFolderContentSource` sobre o
  `GoogleDriveFakeHandler`, sem o `AddGoogleDriveConnector`. Cobre a listagem (parâmetros, lixeira, Drive
  compartilhado, paginação), os ignorados, a exportação e o download, os erros e os dois prazos por chamada.
- **`GoogleServiceAccountTokenSourceTests`:** cobre a troca de JWT por token, pelo handler falso.
- **`ConnectorsFactory`:** o host de teste. Usa o `Program` real, portanto o `AddGoogleDriveConnector` real, e troca o
  handler primário dos dois `HttpClient` nomeados pelo `GoogleDriveFakeHandler`.
  - A `ConnectorEndpointsTests` passa por ele, mas só pelo navegador: rotas de pasta, descrição e erros.
  - A `ConnectorRegistrationTests.ComposicaoReal_ComCredencial_TemOsTresRegistrosDoGoogle` confere que os três
    registros keyed existem, sem resolver nenhum.
- **`ManualGoogleDriveTests`:** monta o `AddGoogleDriveConnector` sobre `ServiceCollection` própria, resolve o
  `IFolderContentSource` keyed `google-drive`, lista a raiz e entrega o markdown de cada arquivo, contra o Drive real.
  É o único caso que resolve o content source composto pelo registro.

## Goals / Non-Goals

**Goals:**

- zero ignorados no repositório: o `ignorados.sh` vazio e a contagem de ignorados zero no `.trx`;
- o que o caso de medição afirmava e pode ser afirmado sempre (os índices de que as quatro consultas dependem) fica
  sempre ligado, com guarda;
- a medição de tempo e a conferência no Drive real continuam reproduzíveis, como roteiros em `docs/`.

**Non-Goals:**

- **Mudar o plano do prune.** Índice novo ou outra forma do `DELETE` é mudança de produção, fora da F4b. Se o dono
  quiser "sem `Seq Scan`" literal, vira issue própria.
- **Os outros itens da #381:** as intermitentes, os guardas fracos e a rodada completa ficam nas F4a1 a F4d.
- **O `RawHttpServer` no `apps/connectors`** (D5).
- **Testes de frontend:** a change não toca o frontend. Do backend, só testes mudam. Não há código de produção a cobrir
  com teste unitário novo.

## Decisions

### D1. A forma do plano: índices esperados e dois `Seq Scan` aceitos, nomeados e exatos

A #384 pede: "em cada uma das 4 consultas, o índice esperado aparece no `EXPLAIN` e não há `Seq Scan` em
`openiddict_tokens` nem em `openiddict_authorizations`". A medida acima mostra que a segunda parte reprova hoje em duas
consultas. **Proposta**, por consulta:

| Consulta | Tem de aparecer | `Seq Scan` aceito |
|---|---|---|
| lote do prune de tokens | `PK_openiddict_tokens` e `PK_openiddict_authorizations` | **um**, em `openiddict_tokens`, filho do `Hash Semi Join` |
| lote do prune de autorizações | `IX_openiddict_tokens_AuthorizationId` | **um**, em `openiddict_authorizations` |
| revogação por autorização | `IX_openiddict_tokens_AuthorizationId` e `PK_openiddict_authorizations` | nenhum |
| revogação por subject | `IX_openiddict_tokens_ApplicationId_Status_Subject_Type` | nenhum |

- **Como se lê o plano:** `EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON)`, no lugar do texto de hoje. Os nós (`Node Type`,
  `Relation Name`, `Index Name` e o pai) são lidos por campo, e não por regex de texto.
  - O `ANALYZE` continua, porque o `DELETE` e o `UPDATE` rodam dentro da transação desfeita, como hoje, e o tempo vai
    para a saída (D4).
  - Nenhuma asserção lê tempo.
- **"Seq Scan aceito" é exato.** Na consulta, há no máximo aquele nó, na relação e na posição nomeadas. Um segundo
  `Seq Scan`, ou um em outra relação, reprova. Se o planner passar a usar índice no lugar do aceito, o caso aprova, e o
  desvio fica no log.
- **A mensagem de falha** traz a consulta, o nó esperado e o plano inteiro.
- **Alternativa recusada:** a asserção literal da #384. Ela reprova na `main`, e passar exigiria produção (Non-Goals).
- **Alternativa recusada:** afirmar só os índices, sem olhar `Seq Scan`. Assim, uma revogação que passasse a varrer a
  tabela inteira e ainda tocasse o índice em outro nó não seria vista.
- **Por que cada `Seq Scan` é aceito:**
  - **o do prune de tokens** foi aceito explicitamente pela D6 da #209: um índice em `"CreationDate"` custaria uma
    escrita a mais por token emitido, para economizar numa consulta que roda de hora em hora;
  - **o do prune de autorizações** é aceito nesta change, por decisão do dono (16/12/2026). O motivo é o mesmo, sem
    índice em `"CreationDate"`, e a medida confirma: 3,6 a 4,4 ms com 1.500 autorizações.
- **Decisão do dono (16/12/2026):** desvio 1 aceito, com os dois `Seq Scan` nomeados e exatos.

### D2. Menos linhas, com a prova de que a forma não muda

- **Protocolo**, no apply, antes de fixar a quantidade:
  - rodar o caso com `BUTECO_PLANO_TOKENS` (D4) em 150.000, 50.000, 15.000 e 5.000, com autorizações em 1% dos tokens,
    como hoje (1.500 para 150.000);
  - pela regra assimétrica, uma rodada de cada, com CPU 100 em todas as amostras;
  - em cada rodada, a **forma normalizada** das quatro consultas: a árvore de `Node Type`, `Relation Name`,
    `Index Name` e `Parent Relationship`, sem custo, linhas, buffers nem tempo;
  - comparar cada quantidade com a de 150.000.
- **Escolha:** a menor quantidade em que as quatro formas são **iguais** às de 150.000.
  - Se nenhuma menor for igual, ficam 150.000, e o custo é medido assim mesmo.
  - Não basta a D1 aprovar. A forma inteira tem de ser igual, para a quantidade menor não esconder uma troca de
    estratégia que a D1 aceitaria.
- **O registro:** a tabela de formas por quantidade vai para "O que o apply mudou", aqui, com o diff de forma de cada
  quantidade recusada. A quantidade escolhida e o motivo ficam como constante na classe, com comentário.
- **Custo:** a duração do caso na quantidade escolhida, pelo `filt-api` do `suite.sh`, como **leitura isolada** e não
  como série. Uma rodada com CPU 100, com o servidor compartilhado (D3), registrada no `02` ao lado dos 9 s medidos
  hoje com o contêiner próprio.
- **Risco conhecido:** com poucas linhas, o planner tende a trocar índice por `Seq Scan`. É exatamente o que a
  comparação pega. Com 1.500 autorizações, a de hoje já é varrida.

### D3. A classe vai ao servidor compartilhado do `apps/api`

- **Com a asserção de tempo fora,** a condição (e) da convenção 5 deixa de valer para a classe. A forma do plano
  depende do custo estimado, e não do tempo. O custo sai das estatísticas do próprio banco (`ANALYZE`) e da
  configuração do servidor. O servidor compartilhado mantém a configuração do contêiner que substituiu (convenção 5
  (d)): a mesma imagem, `pgvector/pgvector:pg18`, e o mesmo `max_connections` padrão.
- **Banco:** um banco próprio, copiado do template migrado (`ApiSharedPostgres`). Não é migração do zero, porque a
  classe não é teste de migration (convenção 5 (b)). O seed e o `ANALYZE` rodam nesse banco, e ele é apagado no fim
  da classe, como nas outras.
- **Sai:** a `QueryPlanPostgresFixture`. **Ganho:** um contêiner a menos por rodada.
- **Prova:** a forma medida no servidor compartilhado é igual à medida no contêiner próprio, na quantidade escolhida.
  É a mesma comparação da D2, um lado em cada fixture.
- **Alternativa:** manter o contêiner próprio, sempre ligado. Custaria um contêiner por rodada sem razão de asserção.
  Fica como recuo, se a prova acima não fechar.
- **Inventário:** a linha da classe no `docs/inventario-testes.md` muda, com a decisão. O exemplo da convenção 5 (e) no
  `01` deixa de citar a classe.

### D4. A medição de tempo vira roteiro; o caso continua imprimindo o plano

- **O caso sempre imprime,** pelo `ITestOutputHelper`, o SQL, o plano e o `Execution Time` de cada consulta, como hoje.
  O `.trx` guarda isso.
- **`BUTECO_PLANO_TOKENS`** (opcional) troca a quantidade de tokens; as autorizações ficam em 1% dela. Sem a variável,
  vale a quantidade da D2. **Não liga nem desliga caso, e não muda asserção.** É o mesmo `[Fact]` com outra carga.
- **O roteiro**, numa seção nova do `docs/development.md`, ao lado da "Medição de suítes" da F4-0:
  - o comando é `BUTECO_PLANO_TOKENS=150000 FILTRO='FullyQualifiedName~IdentityTokenPruneQueryPlanTests'
    scripts/medicao/suite.sh <wt> <saida> build-api filt-api`;
  - os tempos se leem no `StdOut` do `.trx`;
  - a referência de 100 ms e a rodada válida da #209 (36 / 3,6 / 3,5 / 43 ms), com o que fazer acima dela: a decisão
    de índice volta ao dono, como na D6;
  - a medição só vale com CPU 100 do início ao fim e com a máquina sem outra suíte (o lock garante).
  - **No servidor compartilhado** a leitura é de um caso isolado, e o servidor só tem esse banco durante o `filt-api`.
- **Alternativa recusada:** um script SQL avulso com o seed e o `EXPLAIN`. Mediria um SQL escrito à mão, e não o que
  os managers do OpenIddict emitem, que é o objeto da D6.
- **Alternativa recusada:** a variável ligar o caso de tempo. Seria o `Skip` de volta com outro nome.

### D5. O `RawHttpServer` não cobre nada a mais do código do repositório

**O que ele acrescentaria** sobre o `GoogleDriveFakeHandler`: o handler primário real do `IHttpClientFactory` (o
`SocketsHttpHandler`), com um socket de verdade. Para chegar a ele, o teste precisaria:

- reescrever `https://www.googleapis.com/` e `https://oauth2.googleapis.com/token` para `http://127.0.0.1:<porta>`.
  São constantes de `GoogleDriveHttp`, não configuráveis (convenção 2), e o `GoogleDriveClient` monta URI absoluta;
- fazer isso com um `DelegatingHandler` do teste (`AddHttpMessageHandler`), sem porta de produção.

**O que sobra no fio,** depois disso, é comportamento do .NET:

- a serialização da linha de requisição a partir do `Uri`;
- o `Authorization` e o corpo `application/x-www-form-urlencoded` do token;
- a leitura de `Content-Length` ou `chunked`.

O registro não configura o handler primário: sem descompressão, proxy nem certificado. Então o comportamento do .NET
seria o mesmo em qualquer cliente, e nenhum desses pontos é decisão do repositório.

**O que é do repositório já é visto pelo handler falso:**

- os parâmetros da listagem e da exportação;
- o `Bearer` posto **por chamada** no `GoogleDriveClient.GetStringAsync`;
- os dois prazos, incluindo a leitura do corpo, porque o `SendAsync` com `ResponseContentRead` lê o corpo sob o mesmo
  token, e o handler falso atrasa por caminho;
- o mapeamento de erro e o markdown.

**O defeito do exemplo da #384** ("o `HttpClient` nomeado sem o handler de autenticação") não existe neste desenho:
não há handler de autenticação.

**Conclusão:** o `RawHttpServer` não entra no `Buteco.Connectors.Tests`, sem vínculo e sem regra nova no seletor.

### D6. O caminho do manual: um caso pelo host, sem `RawHttpServer` (desvio 2)

A #384 diz: se o `RawHttpServer` não cobrir nada a mais, fica só o roteiro, "com o caso existente que cobre o
caminho". **O caminho do manual não tem caso existente inteiro.** Ele é:

1. o `AddGoogleDriveConnector`;
2. o `IFolderContentSource` keyed `google-drive`;
3. o `GoogleDriveFolderContentSource` que o registro compõe, com o `GoogleDriveClient` e o e-mail da conta;
4. o `ListRootAsync` e o `GetMarkdownAsync`.

**Cobertura por parte:**

| Parte | Coberta por |
|---|---|
| (1) e os registros | `ComposicaoReal_ComCredencial_…`, só a existência dos descritores |
| (1) com o navegador | `ConnectorEndpointsTests`, pelo host |
| (3) e (4), montados à mão | `GoogleDriveFolderContentSourceTests` |
| (2) e (3) **pelo registro** | ninguém, além do manual |

**Proposta:**

- **um caso novo** em `apps/connectors/tests/Buteco.Connectors.Tests/`, pelo `ConnectorsFactory` com a chave de teste
  (`googleKeyBase64`), que resolve o `IFolderContentSource` keyed `google-drive` dos serviços do host;
- sobre o `GoogleDriveFakeHandler` com a raiz da P3 (`WithMainFolder`, as mesmas fixtures da
  `GoogleDriveFolderContentSourceTests`), ele afirma:
  - os suportados e os ignorados da listagem;
  - o markdown de um arquivo exportado e de um baixado;
  - numa pasta sem acesso, o `access-denied` com o e-mail da conta do registro;
- **sem `RawHttpServer`,** sem vínculo novo e sem linha nova no seletor. O arquivo novo cai na regra do
  `apps/connectors`, que já existe.

**Alternativa recusada:** só o roteiro, registrando as três classes acima como a cobertura em partes. Ficaria o buraco
em (2) e (3). **Decisão do dono (16/12/2026):** desvio 2 aprovado, com o g3.

### D7. O manual sai e vira roteiro em `docs/`

- **Sai:** a `ManualGoogleDriveTests`, com o `ManualDriveFactAttribute` e o `Category=Manual`.
- **Roteiro**, numa seção nova do `docs/development.md` ("Conferência no Drive real"), que substitui o parágrafo de
  hoje sobre o `Category=Manual`:
  - **as mesmas variáveis:** `GoogleDrive__ServiceAccountKeyBase64` e `CONNECTORS_MANUAL_FOLDER_ID`;
  - **a mesma saída**, uma linha por item:
    - `suportado: nome | mimeType | versão`;
    - `ignorado: nome | código | detalhe`;
    - `markdown: nome | bytes | md5 | data:image presente | segundos`, ou `falhou com <código>`;
  - **sem conteúdo de arquivo e sem chave:** só nomes, códigos, tamanhos e MD5;
  - **como roda:** pelo `apps/connectors` real.
    - Sobe com a chave no ambiente. O apply confere o que o `docs/development.md` já diz sobre a configuração
      local do connectors e aponta para lá, sem repetir.
    - O roteiro chama as rotas que existem: a navegação (`/connectors/providers/google-drive/folders`) e a de
      descrição.
    - A listagem da raiz e a entrega do markdown não têm rota (D11 da change do conector). Por isso o roteiro usa um
      programa de console descartável, cujo código fica no próprio roteiro, como bloco a copiar, e não no
      repositório.
- **Alternativa a decidir no apply,** pela leitura do `apps/connectors`: se o ciclo de sincronização puder ser
  disparado contra uma base de teste local, o roteiro usa a sincronização real e lê o resultado pela API, sem
  programa de console. Vale o que exigir menos código fora do repositório. O critério fica registrado.
- **A credencial nunca vai ao repositório nem ao log.** O roteiro diz onde ela fica nesta máquina, por referência
  (`~/.config/buteco-agents/`), sem o valor.

### D8. Guardas (convenção 15), pelo `guarda.py`

A tabela JSON fica em `rascunhos/guardas.json` da change, fora do git, e o resultado de cada guarda vai para o
design.

| Id | Defeito | Arquivo | Casos que têm de reprovar |
|---|---|---|---|
| g1 | tirar o `CreateIndex` do `IX_openiddict_tokens_AuthorizationId` | `20261024060713_AddIdentityIssuer.cs` | o caso do plano (prune de autorizações e revogação por autorização) |
| g2 | tirar o `CreateIndex` do `IX_openiddict_tokens_ApplicationId_Status_Subject_Type` | idem | o caso do plano (revogação por subject) |
| g3 | trocar, no `AddGoogleDriveConnector`, o e-mail passado ao `GoogleDriveFolderContentSource` por outro | `GoogleDriveRegistrationExtensions.cs` | o caso da D6 |

- **Executor `rodada`, suítes `api` e `connectors`,** com o filtro só da classe.
- **Por que a migração, e não `DROP INDEX` no teste:** o defeito tem de estar fora do caso que o pega. Como o template
  é migrado pelo assembly, o defeito no `Up` chega ao banco da classe. É a "migração revertida no banco do teste" da
  #384.
- **Os três dependem da escolha da D2.** Se a quantidade escolhida mudar o caminho, o guarda pega. Por isso os
  guardas rodam depois da D2.
- **Se um guarda não reprovar 3/3,** a discriminação roda no worktree de baseline, onde houver o mesmo caso. Para o g1
  e o g2, a baseline tem o caso antigo, que só olha tempo: se ele não pegar, a falta de guarda era da asserção de
  tempo, e isso fica registrado.

### D9. O "Pronto quando", pelos roteiros da F4-0

- **`scripts/medicao/ignorados.sh`** no worktree da change: código 0, saída vazia.
- **`scripts/medicao/suite.sh --ignorado-reprova <wt> <saida> build-api api build-connectors connectors scripts`:**
  código 0, com `contagem:` de zero reprovados e zero ignorados em cada passo.
  - Pela regra assimétrica da F4-0, uma reprovação sem CPU 100 é inconclusiva, e a rodada se repete.
  - Uma reprovação que esta change causou não é inconclusiva: é registrada como reprovada, com a correção.
- **Comparação por nome** contra a baseline (`compare-trx.py`): os únicos casos sem par são o ignorado que sai e o
  caso que entra, em cada suíte.

### Árvore de pastas (o que muda)

```
apps/api/tests/Buteco.Api.Tests/
├── Identity/IdentityTokenPruneQueryPlanTests.cs   MUDA: [Fact] sempre ligado, forma do plano (D1), servidor
│                                                  compartilhado (D3), quantidade da D2, BUTECO_PLANO_TOKENS (D4)
└── Support/QueryPlanPostgresFixture.cs            SAI
apps/connectors/tests/Buteco.Connectors.Tests/
├── ManualGoogleDriveTests.cs                      SAI
└── GoogleDriveContentSourceCompositionTests.cs    NOVO (D6)
docs/
├── development.md                                 MUDA: roteiro da medição do prune (D4) e da conferência no Drive real (D7)
└── inventario-testes.md                           MUDA: a linha da classe do plano (D3) e a do manual
01-ARQUITETURA_E_CONVENCOES.md                     MUDA: o exemplo da convenção 5 (e)
02-HISTORICO_E_STATUS.md, CHANGELOG.md             entrada da change
openspec/changes/archive/2026-12-16-ignorados-fora-do-skip/   (arquivada) proposal, design, tasks, specs/test-infrastructure
```

Nada em `libs/`, em `tests/Shared/`, em código de produção nem em `scripts/`.

## Risks / Trade-offs

- **[A forma do plano depende da versão do Postgres]** Uma imagem nova pode mudar a escolha, como o skip scan do PG18
  mudou a revogação por subject na #209. → A mensagem de falha traz o plano inteiro, e a troca de imagem já passa
  pela convenção 5 (d). Mudança de forma com imagem nova é achado, e não intermitência.
- **[Quantidade pequena demais esconde troca de estratégia]** → A D2 exige a forma inteira igual à de 150.000, e não
  só a D1.
- **[Estatística instável]** O `ANALYZE` amostra 30.000 linhas por padrão. Acima disso, a forma poderia variar entre
  rodadas. → Na quantidade escolhida, três rodadas do caso com a mesma forma antes de fixar. Se variar, a quantidade
  sobe.
- **[Custo novo na suíte padrão]** O caso hoje é ignorado e passa a rodar sempre. → O custo é medido (D2) e
  registrado, e a quantidade é a menor que a prova aceita.
- **[O roteiro do Drive usa código fora do repositório]** → Fica no próprio roteiro, curto e copiável. Ou é trocado
  pela sincronização real, se a leitura do apply mostrar que dá (D7).

## Migration Plan

Não há deploy: só testes e docs. Para reverter, basta o revert do merge.

## Open Questions

Nenhuma. Os dois desvios foram decididos pelo dono em 16/12/2026: o desvio 1 aceito (D1), e o desvio 2 aprovado, com o
caso novo pelo `ConnectorsFactory` e o g3 (D6, D8).

## O que o apply mudou

Apply em 16/12/2026, sobre `0a4c911` (a `main` continuava em `72e0e08`). Saídas em
`~/.cache/buteco-agents/ignorados-fora-do-skip/`. Todas as rodadas passaram pelo `scripts/medicao/suite.sh`, uma de
cada vez pelo lock, com a VM vazia na largada.

### Baseline (1.1), em `72e0e08`, pelo `suite.sh` sem `--ignorado-reprova`

| Suíte | Contagem | Veredito | Duração | CPU mínima |
|---|---|---|---|---|
| `api` | 2644: 2643 aprovados, 0 reprovados, 1 ignorado | `APROVADA (1 ignorado)` | 358,1 s | 60 |
| `connectors` | 340: 339 aprovados, 0 reprovados, 1 ignorado | `APROVADA (1 ignorado)` | 20,3 s | 100 |
| `scripts` | 60: 60 aprovados | `APROVADA` | 10,3 s | 100 |

Os dois ignorados são os da #381.

### A forma do plano no contêiner próprio (2.2)

O caso novo aprovou com 150.000 tokens, CPU 100. A forma normalizada, em `forma-150k.json`, é a do plano em texto
medido antes da proposta (Context), nó a nó.

**Limite conhecido da normalização:** a forma guarda tipo, join, relação, índice e relação com o pai. Ela não guarda a
estratégia do `Aggregate` (`Hashed` ou `Sorted`), nem a condição de índice ou de filtro. Uma troca só nesses campos
não aparece na comparação da D2.

### A prova da D2: forma por quantidade, contra 150.000

Uma rodada de cada quantidade, pelo `filt-api` com `BUTECO_PLANO_TOKENS`, todas com CPU 100 em todas as amostras.
Autorizações em 1% dos tokens.

| Tokens | Prune de tokens | Prune de autorizações | Revogação por autorização | Revogação por subject | Caso | Decisão |
|---|---|---|---|---|---|---|
| 150.000 | referência (36,6 ms) | referência (3,6 ms) | referência (3,4 ms) | referência (43,5 ms) | aprovado | referência |
| **50.000** | igual (14,8 ms) | igual (1,3 ms) | igual (2,0 ms) | igual (14,1 ms) | aprovado | **escolhida** |
| 15.000 | igual | **muda** | **muda** | igual | reprovado | recusada |
| 5.000 | **muda** | **muda** | **muda** | **muda** | reprovado | recusada |

**Diff das recusadas** (`-` é 150.000, `+` é a quantidade):

- **15.000, prune de autorizações:** o `Nested Loop` sobre o `Aggregate` vira `Hash Join (Semi)` com
  `Seq Scan` em `openiddict_authorizations` no lado de fora, e o `Index Scan using PK_openiddict_authorizations` sai.

  ```
  -  Nested Loop (Inner) | pai=Outer
  -    Aggregate | pai=Outer
  +  Hash Join (Semi) | pai=Outer
  +    Seq Scan | rel=openiddict_authorizations | pai=Outer
  +    Hash | pai=Inner
  -    Index Scan | rel=openiddict_authorizations | idx=PK_openiddict_authorizations | pai=Inner
  ```
- **15.000, revogação por autorização:** o `Index Scan` em `PK_openiddict_authorizations` e o `Index Scan` em
  `PK_openiddict_tokens` viram `Seq Scan` nas duas tabelas, com `Hash Join`.

  ```
  -    Index Scan | rel=openiddict_authorizations | idx=PK_openiddict_authorizations | pai=Outer
  -    Nested Loop (Inner) | pai=Inner
  -      Bitmap Heap Scan | rel=openiddict_tokens | pai=Outer
  -        Bitmap Index Scan | idx=IX_openiddict_tokens_AuthorizationId | pai=Outer
  -      Index Scan | rel=openiddict_tokens | idx=PK_openiddict_tokens | pai=Inner
  +    Seq Scan | rel=openiddict_authorizations | pai=Outer
  +    Hash Join (Inner) | pai=Inner
  +      Seq Scan | rel=openiddict_tokens | pai=Outer
  +      Hash | pai=Inner
  +        Bitmap Heap Scan | rel=openiddict_tokens | pai=Outer
  +          Bitmap Index Scan | idx=IX_openiddict_tokens_AuthorizationId | pai=Outer
  ```
- **5.000:** as duas mudanças de 15.000, e mais duas:
  - **o prune de tokens:** a subconsulta troca o `Nested Loop (Left)` sobre os dois `PK` por `Sort` sobre
    `Hash Join (Left)` com `Seq Scan` nas duas tabelas;

    ```
    -          Nested Loop (Left) | pai=Outer
    -            Index Scan | rel=openiddict_tokens | idx=PK_openiddict_tokens | pai=Outer
    -            Index Scan | rel=openiddict_authorizations | idx=PK_openiddict_authorizations | pai=Inner
    +          Sort | pai=Outer
    +            Hash Join (Left) | pai=Outer
    +              Seq Scan | rel=openiddict_tokens | pai=Outer
    +              Hash | pai=Inner
    +                Seq Scan | rel=openiddict_authorizations | pai=Outer
    ```
  - **a revogação por subject:** troca o `Bitmap Index Scan` no índice composto por `Seq Scan` em
    `openiddict_tokens`.

    ```
    -  Bitmap Heap Scan | rel=openiddict_tokens | pai=Outer
    -    Bitmap Index Scan | idx=IX_openiddict_tokens_ApplicationId_Status_Subject_Type | pai=Outer
    +  Seq Scan | rel=openiddict_tokens | pai=Outer
    ```

**A quantidade escolhida é 50.000 tokens e 500 autorizações.** Ela fica na constante `DefaultTokens`, com comentário.

- **A estabilidade (2.4):** três rodadas com 50.000, CPU 100, aprovadas e com as quatro formas iguais às de 150.000.
- **15.000 é a quantidade em que a forma já muda,** e o caso reprova nela. Isso confirma que a D1 pega a troca de
  estratégia.

### O servidor compartilhado (2.5)

- **A classe** cria o banco do template do `ApiSharedPostgres` dentro do próprio caso (`await using`). Com um caso
  só, não é preciso fixture de classe. A `QueryPlanPostgresFixture` saiu.
- **A forma com 50.000 no servidor compartilhado** é igual à do contêiner próprio, nas quatro consultas: CPU 100,
  aprovado, 1 contêiner (o servidor compartilhado).
- **Decisão registrada:** a classe fica no servidor compartilhado.
  - Ela afirma a forma, e não o tempo, e a forma não mudou entre as fixtures.
  - A condição (e) da convenção 5 deixa de citá-la.
  - O `docs/inventario-testes.md` a passa para o grupo do template: 146 classes. O `[vazio]` fica com 27.
- **Contêineres por rodada:** não mudam. Sem `BUTECO_MEDICAO=1`, o contêiner próprio nunca subia na suíte padrão.

### O custo (2.6)

| Leitura | Onde | Duração do caso | CPU |
|---|---|---|---|
| antes, `main` (`72e0e08`) | contêiner próprio, 150.000, com `BUTECO_MEDICAO=1` | 9,1 s, com a subida do contêiner | 100 |
| `filt-api` isolado | servidor compartilhado, 50.000 | 12,5 s, com a subida do servidor e a migração do template | 100 |
| **na suíte padrão** (fechamento, 6.2) | servidor compartilhado já de pé, 50.000 | **3,3 s** | mínima 58, mediana 67 |

**O custo do caso na suíte padrão é de 3,3 s**, numa leitura isolada, e não numa série. O caso roda em paralelo com
as outras coleções. A suíte do fechamento durou 390,1 s, contra 358,1 s na baseline, mas as duas rodadas não são
comparáveis: CPU mínima 58 contra 60, sem alternância.

### Guardas (5.2), pelo `scripts/medicao/guarda.py`, executor `rodada`

| Id | Defeito | Resultado | O que o caso disse |
|---|---|---|---|
| g1 | sem o `CreateIndex` do `IX_openiddict_tokens_AuthorizationId` (linhas 161–164 da migração) | **PROVADO**: 3/3 com o defeito, 3/3 revertido | prune de autorizações e revogação por autorização: "o índice `IX_openiddict_tokens_AuthorizationId` não aparece no plano", mais os `Seq Scan` não aceitos |
| g2 | sem o `CreateIndex` do `IX_openiddict_tokens_ApplicationId_Status_Subject_Type` (156–159) | **PROVADO**, 3/3 e 3/3 | revogação por subject: o índice não aparece, e há `Seq Scan` não aceito em `openiddict_tokens` (pai `ModifyTable`) |
| g3 | `string.Empty` no lugar do `key.ClientEmail` do `GoogleDriveFolderContentSource`, no `AddGoogleDriveConnector` | **PROVADO**, 3/3 e 3/3 | `ContentSourceDoRegistro_PastaSemAcesso_…`: esperado o e-mail da conta, veio `""` |

- **Restauração:** sha256 conferido em cada um, e o `git diff` da árvore igual antes e depois dos três.
- **Discriminação:** não foi preciso, porque nenhum deixou de pegar.

### O roteiro do Drive (4.2)

- **Escolha:** o programa de console no próprio roteiro, e não a sincronização real. A sincronização exigiria o
  `apps/api`, uma base cadastrada e a leitura pela API, e não daria a saída por arquivo.
- **Conferência:** o programa, extraído do `docs/development.md`, compila com `dotnet build` de arquivo único (`#:project`)
  fora do repositório. Só os avisos NU1903 que o projeto já tinha.
- **Não foi executado contra o Drive real.** Isso pediria a credencial e uma pasta, e fica para quem for conferir.

### O "Pronto quando" (6.x)

- **`ignorados.sh`** na branch: código 0, saída vazia (`ignorados-branch.txt`).
- **`suite.sh --ignorado-reprova <wt> … build-api api build-connectors connectors scripts`:** código 0.

  | Suíte | Contagem | Veredito | Duração | CPU mínima / mediana |
  |---|---|---|---|---|
  | `api` | 2644: 2644 aprovados, 0 reprovados, 0 ignorados | `APROVADA` | 390,1 s | 58 / 67 |
  | `connectors` | 341: 341 aprovados, 0 reprovados, 0 ignorados | `APROVADA` | 17,8 s | 100 / 100 |
  | `scripts` | 60: 60 aprovados | `APROVADA` | 10,5 s | 100 / 100 |
- **`compare-trx.py` contra a baseline:**
  - no `api`, o único sem par é o `FourQueries_With150kTokens_StayUnder100Ms [NotExecuted]`, e o único novo é o
    `FourQueries_UseTheExpectedIndexes_AndNoSeqScanBeyondTheTwoNamed`, aprovado;
  - no `connectors`, o único sem par é o `ListarARaizEEntregarOMarkdown_NoDriveReal [NotExecuted]`, e os novos são os
    dois casos da `GoogleDriveContentSourceCompositionTests`, aprovados.
- **O seletor (3.3)** escolhe, para o diff, `Buteco.Api.Tests` e `Buteco.Connectors.Tests`, como esperado.
  - Também escolhe `ApiConnectorsRoundTrip`, `CrossAppTaskStoreCompatibility` e `InboxOrchestratorRoundTrip`, pela
    regra que já existia para mudança em `apps/<app>/`. Nenhuma regra nova entrou.
  - Nenhum arquivo tocado é compilado por esses projetos: os únicos vínculos de testes de app neles são o
    `FakeConnector.cs` e o `TestIssuer.cs` do connectors, que não mudaram.
  - **Rodados antes do archive, por decisão do dono:** a regra do fechamento é o seletor decidir, sem exceção por
    argumento. Por isso os três rodaram pelo `suite.sh --ignorado-reprova` sobre `5e76d27`, com código 0, em
    16/12/2026. Durante a rodada, a árvore tinha só o sync da spec `test-infrastructure`, um markdown fora da
    compilação.

  | Suíte | Contagem (`.trx`) | Veredito | Duração | CPU mín. / mediana |
  |---|---|---|---|---|
  | `rt-connectors` | 15: 15 aprovados, 0 reprovados, 0 ignorados | `APROVADA` | 44,3 s | 100 / 100 |
  | `rt-crossapp` | 27: 27 aprovados, 0 reprovados, 0 ignorados | `APROVADA` | 22,7 s | 100 / 100 |
  | `rt-inbox` | 16: 16 aprovados, 0 reprovados, 0 ignorados | `APROVADA` | 59,7 s | 100 / 100 |

### Premissas falsas e desvios no apply

- **Nenhuma premissa falsa nova.** As duas da proposta (os dois `Seq Scan` e o caminho do manual sem caso
  automatizado) foram decididas pelo dono antes do apply.
- **A suíte `scripts` tem 60 casos,** e não os 55 do registro da F4-0 no `02`. O número desta change é o medido na
  baseline, igual nos dois lados.
