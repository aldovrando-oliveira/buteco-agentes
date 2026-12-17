**Issue:** #384 (F4b da #357, seção 1 da #381, na trilha da #352). É a segunda change da F4, depois da F4-0 (#383), e
usa os roteiros de `scripts/medicao/`, não os do cache.

## Why

O critério do dono para a trilha (14/12/2026) é que todo teste do repositório passe, sem erro e sem ignorado. O
levantamento na `main` do dia (`72e0e08`, 16/12/2026, `scripts/medicao/ignorados.sh`, código 1) acha exatamente os dois
ignorados da #381:

```
dotnet	apps/api/tests/Buteco.Api.Tests/Identity/IdentityTokenPruneQueryPlanTests.cs:20	Skip = "Medição: defina BUTECO_MEDICAO=1.";
dotnet	apps/connectors/tests/Buteco.Connectors.Tests/ManualGoogleDriveTests.cs:23	Skip = "Manual: defina GoogleDrive__ServiceAccountKeyBase64 e CONNECTORS_MANUAL_FOLDER_ID.";
```

Os dois existem para medir ou conferir algo que a suíte padrão não afirma: o tempo das consultas do prune (D6 da #209)
e o Drive real. Esta change tira os dois da suíte. O que pode ser afirmado sempre vira caso sempre ligado. O resto vira
roteiro em `docs/`.

## Dois desvios do texto da #384, decididos pelo dono (16/12/2026)

Os dois saíram de medida e leitura feitas antes desta proposta. O detalhe está no design (D1 e D6).

1. **O plano medido não cumpre "sem `Seq Scan` em `openiddict_tokens` nem em `openiddict_authorizations`".** Na `main`
   (`72e0e08`, 150.000 tokens, `ANALYZE`, CPU 100), duas das quatro consultas têm `Seq Scan`:
   - o lote do prune de tokens varre `openiddict_tokens` no lado de fora do `Hash Semi Join`. É a forma do `DELETE …
     WHERE "Id" IN (… LIMIT 1000)` do OpenIddict, já registrada na D6 da #209;
   - o lote do prune de autorizações varre `openiddict_authorizations` (1.500 linhas).

   A asserção literal da #384 reprovaria hoje. Ela só passaria com mudança de produção (índice ou outra forma do
   prune), que fica fora da F4b. **Proposta (D1):** o plano de cada consulta tem os índices esperados, e o único
   `Seq Scan` aceito é o de cada uma dessas duas consultas, nomeado. Qualquer outro `Seq Scan` reprova. Nas duas
   revogações, a regra é a da #384: nenhum `Seq Scan`.
   **Aceito pelo dono.** O `Seq Scan` do prune de tokens foi aceito na D6 da #209. O do prune de autorizações é aceito
   agora, pelo mesmo motivo (sem índice em `"CreationDate"`) e pela medida (3,6–4,4 ms com 1.500 autorizações).
2. **O `RawHttpServer` não cobre nada a mais do código do repositório, mas o caminho do manual também não tem caso
   automatizado inteiro.**
   - O que é do repositório (parâmetros, o `Bearer` por chamada, os prazos, o mapeamento de erro, o markdown) já é
     visto pelo `GoogleDriveFakeHandler`.
   - O que o socket acrescentaria é só o `SocketsHttpHandler` do .NET. Os endereços do Google são constantes `https`,
     e o teste teria de reescrevê-los para o loopback com um handler próprio.
   - O defeito do exemplo da #384, "o `HttpClient` nomeado sem o handler de autenticação", não existe nesse desenho: o
     `GoogleDriveClient` põe o `Authorization` em cada requisição.
   - Pelo texto da #384, fica "só o roteiro, com o caso existente que cobre o caminho". **Nenhum caso existente resolve
     o `IFolderContentSource` do `AddGoogleDriveConnector` e chama `ListRootAsync` e `GetMarkdownAsync`.** A
     `GoogleDriveFolderContentSourceTests` monta o cliente à mão, e a `ComposicaoReal_ComCredencial_…` confere só os
     registros.
   - **Proposta (D6):** um caso novo pelo host de teste (`ConnectorsFactory`, `GoogleDriveFakeHandler`), **sem**
     `RawHttpServer`, sem vínculo novo e sem mudança no seletor. Ele cobre essa composição, e tem guarda.
   **Aprovado pelo dono, com o g3.**

## What Changes

**Nenhum arquivo de produção muda.** Só testes do `apps/api` e do `apps/connectors`, docs e os registros.

- **`apps/api`, `IdentityTokenPruneQueryPlanTests`:**
  - sai o `MeasurementFact`, o `Skip` e o `[Trait("Category", "Medicao")]`. O caso passa a ser um `[Fact]` sempre
    ligado, com outro nome, porque não afirma mais tempo;
  - a asserção de tempo (< 100 ms) dá lugar à forma do plano, pela D1;
  - a quantidade de linhas cai de 150.000 para a menor que **mantém a mesma forma** nas quatro consultas, com
    `ANALYZE`. A prova, que compara a forma normalizada em cada quantidade medida, fica no design (D2);
  - a classe vai ao servidor compartilhado do `apps/api`, com banco próprio copiado do template (D3). Sem asserção de
    tempo, a condição (e) da convenção 5 deixa de valer para ela;
  - a `QueryPlanPostgresFixture` sai;
  - o caso continua imprimindo o SQL e o plano com tempos. Uma variável opcional, `BUTECO_PLANO_TOKENS`, troca a
    quantidade de linhas e não liga nem desliga nada (D4).
- **`apps/connectors`:**
  - sai a `ManualGoogleDriveTests`, com o `ManualDriveFactAttribute` e o `[Trait("Category", "Manual")]`;
  - entra o caso da D6 (desvio 2 aprovado).
- **`docs/`:**
  - dois roteiros novos: a medição de tempo do prune, a 150.000 linhas pelo `suite.sh` (D4), e a conferência no
    Drive real, com as mesmas variáveis e a mesma saída, sem conteúdo nem chave (D7);
  - o parágrafo do `docs/development.md` sobre o `Category=Manual` aponta para o roteiro;
  - o `docs/inventario-testes.md` e o exemplo da convenção 5 (e) no `01-ARQUITETURA_E_CONVENCOES.md` são atualizados.
- **Guardas (convenção 15), pelo `scripts/medicao/guarda.py`:**
  - sem o `IX_openiddict_tokens_AuthorizationId` na migração, o caso do plano reprova;
  - sem o `IX_openiddict_tokens_ApplicationId_Status_Subject_Type`, também reprova;
  - o defeito na composição do content source do Google faz o caso novo reprovar (D8).
- **Pronto quando:**
  - o `ignorados.sh` volta vazio (código 0);
  - `apps/api`, `apps/connectors` e `scripts/` aprovam pelo `suite.sh --ignorado-reprova`, com código 0 (zero
    reprovados e zero ignorados);
  - os guardas estão registrados;
  - o custo do caso do plano na suíte padrão está medido como leitura isolada e registrado no `02`;
  - a decisão sobre o servidor compartilhado está registrada.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`:
  - o cenário "O teste de plano do prune roda em contêiner próprio" sai. Ele dependia da asserção de tempo, e a classe
    vai ao servidor compartilhado;
  - entra o requisito de que a suíte padrão não tem caso ignorado: medição e conferência contra serviço externo são
    roteiros em `docs/`, fora da suíte.

## Impact

- **`apps/api` (só testes):** `Identity/IdentityTokenPruneQueryPlanTests.cs` e `Support/QueryPlanPostgresFixture.cs`
  (removida). O `IdentityTokenSeed` não muda.
- **`apps/connectors` (só testes):** `ManualGoogleDriveTests.cs` (removido) e, com o desvio 2, um caso novo na pasta de
  testes do host.
- **Seletor:** nenhuma regra nova. O `RawHttpServer` continua vinculado só no api, no workers e no CrossApp.
- **Docs:** `docs/development.md`, `docs/inventario-testes.md`, `01-ARQUITETURA_E_CONVENCOES.md` (convenção 5 (e)), os
  dois roteiros novos, `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`.
- **Suíte do `apps/api`:** o caso do plano passa a rodar sempre. O custo dele é medido e registrado (D2).
- **Nenhuma referência entre apps, dependência nova ou migração.**
