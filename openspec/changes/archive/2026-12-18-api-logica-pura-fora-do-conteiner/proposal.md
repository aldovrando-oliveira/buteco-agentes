**Issue:** #385 (F4a1 da #357, na trilha da #352). É a terceira change da F4, depois da F4-0 (#383) e da F4b (#384), e
usa os roteiros de `scripts/medicao/`.

## Why

Oito classes do `apps/api` testam lógica pura (constantes do OpenIddict, o conversor de `users.status`, o esquema do
card, o header CORS, o `/health`, a lista do nginx, o cache do token de serviço, o mapeamento do card) e mesmo assim
sobem host e banco próprio do template, e uma delas um RabbitMQ que nenhum caso usa. O teste esconde o que afirma: a
asserção parece depender de banco ou de broker, e não depende.

**O ganho de tempo não é promessa** (decisão do dono, comentário de 15/12/2026 na #357). Depois da F2 (#354) essas
classes já estão no servidor compartilhado. Uma classe D custa só a cópia do banco do template e a montagem do host, e o
que a extração tira deve ficar no ruído de uma série. Por isso esta change não tem série de duração, e o "Pronto quando"
não fala de tempo.

## What Changes

**Nenhum arquivo de produção muda.** Só testes do `apps/api`, o inventário e os registros.

O que acontece com cada uma das 8 classes da #385 (o porquê de cada uma no design, D1 a D3):

| Classe | Hoje | Vai para | Por quê, em uma linha |
|---|---|---|---|
| `IdentityTokenLifetimesTests` | `ApiFactoryFixture` própria | **sem host** | as quatro durações saem do registro real (`AddIdentityIssuer`) composto sem o configurer do anel, como a `TokenEntryStorageHandlerTests` já faz |
| `UserStatusConversionTests` | `LocalUsersFixture` própria | **sem host** | o conversor é o do modelo do `AppDbContext`, lido sem conexão; quem decide é o `UserStatusText.Read` |
| `AgentCardSecuritySchemeTests` | `ApiFactoryFixture` própria | **fica como está** (decisão do dono, abaixo) | o card é montado dentro do handler privado; sem host exigiria extrair um montador (produção), e no AHC ela continuaria com host e banco |
| `CorsTests` | `ApiFactoryFixture` própria | **AHC** | o header sai do pipeline do host; nenhum estado de banco |
| `HealthCheckTests` | `ApiFactoryFixture` própria | **AHC** | o `/health` não tem check de banco |
| `NginxNavigationEndpointsWithoutProviderTests` | `LocalUsersFixture` própria | **AHC** | lê só as `OpenIddictClientOptions` compostas e o `nginx.conf`; o que a `LocalUsersFixture` acrescenta (relógio, limite de login) não entra na asserção |
| `ServiceTokenDelegatingHandlerTests` | `ApiFactoryFixture` própria | **AHC** | o handler e o emissor são novos por caso; do host só vem o anel. O unitário pediria interface no emissor (D9 da #357) |
| `AgentCardEndpointTests` | `A2ATaskLifecycleFixture` (Postgres + RabbitMQ) | **`ApiFactoryFixture` própria, sem RabbitMQ** | nenhum caso toca o broker; os casos gravam agentes, então a classe não entra no AHC |

**As que ficam como estão** (motivo da D7 da #357, conferido na `main` do dia, design D4):

- `FederatedClientWithoutProviderTests`, `FederatedProviderHangingTests`, `FederatedNoProviderTests`: o gate exige o anel
  do Postgres; tirar o host pediria porta de produção (D9 da #357).
- `NginxRouteCoverageTests` e `RouteDeclarationValidationTests`: já estão no AHC.
- `NginxNavigationEndpointsTests`: host com provedor federado; não há coleção compartilhada desse host, e criar uma para
  uma classe não vale.
- `AgentCardSecuritySchemeTests`: decisão do dono (16/12/2026), abaixo.

## Um desvio do texto da #385, decidido pelo dono (16/12/2026)

**`AgentCardSecuritySchemeTests` não sai do host próprio.** A #385 e a D7 da #357 falam em "o montador do
card", que não existe como unidade: o `AgentCard` é montado dentro do `GetAgentCardAsync`, privado, depois de ler o
agente no banco, e o esquema sai do `OAuth2Scheme`, também privado (`apps/api/src/Buteco.Api/A2A/AgentCardEndpoints.cs:30`
e `:105`). Sem host, sobram duas saídas, e as duas estão fora do escopo:

- extrair um montador público: mudança de produção, com o teste como único consumidor novo (requisito "Dublê só nas
  formas aceitas");
- chamar o privado por reflexão: afirma um detalhe de implementação, e a `SecurityRequirements`, montada inline, ficaria
  sem cobertura.

A proposta (41dec72) levava a classe ao AHC. **Decisão do dono: ela fica como está** (design, D4). Levá-la ao AHC
afrouxaria o critério da coleção (gravar no banco compartilhado), e ela continuaria com host e banco, sem servir ao
motivo da extração. O critério da `ApiHostCompositionCollection` não muda, e a classe não tem guarda nesta change.

## O que muda também

- **`ApiHostCompositionCollection`:** o critério não muda; a coleção vai de 2 para 6 classes, e o comentário passa a
  citar as quatro novas (D2).
- **`AgentCardEndpointTests`:** a asserção da URL do `supportedInterfaces` passa de `http://localhost:5017/…` para
  `{ApiFactoryFixture.PublicBaseUrl}/…`. O valor de hoje vem do `appsettings.Development.json`, porque a
  `A2ATaskLifecycleFixture` não fixa a url pública; a `ApiFactoryFixture` fixa (D3). O nome do caso não muda. Um guarda
  próprio prova a asserção nova: o `AgentA2AAddressBuilder` ignorando a url pública faz o caso reprovar (D5, g9).
- **Guarda por classe extraída** (D5): um defeito por classe (7), mais o da URL do card, com arquivo, linha e caso que reprova, pelo
  `scripts/medicao/guarda.py`, 3/3 com o defeito e 3/3 revertido, CPU 100.
- **Nomes de caso** iguais aos da baseline, pelo `compare-trx.py`.
- **`docs/inventario-testes.md`:** as linhas das 8 classes, a da F4 na tabela de destino e os totais.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `test-infrastructure`: requisito novo "Lógica pura não sobe host nem banco próprio", com o host compartilhado de
  composição como destino da classe que precisa do host mas não afirma estado de banco, e o guarda por classe extraída.

## Impact

- **`apps/api` (testes):** 7 das 8 classes, a `ApiHostCompositionCollection`. Nenhuma fixture nova; a
  `A2ATaskLifecycleFixture` continua para a `A2ATaskLifecycleTests`.
- **Contêineres numa rodada do `apps/api`:** um RabbitMQ a menos (2 → 1), e 7 bancos do template a menos no servidor
  compartilhado (6 classes passam a usar o da coleção ou nenhum). É leitura dos `podman events` da rodada, não promessa de tempo.
- **Docs:** `docs/inventario-testes.md`; no archive, `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`.
- **Fora:** produção, `apps/inbox` e `tests/` (são a F4a2), as `[MCP]` (#378).
- **Pronto quando:** a suíte do `apps/api` pelo `scripts/medicao/suite.sh --ignorado-reprova` sai com código 0 (zero
  reprovados, zero ignorados); cada classe extraída tem o guarda registrado; os nomes são os da baseline
  (`compare-trx`); o inventário está atualizado.
