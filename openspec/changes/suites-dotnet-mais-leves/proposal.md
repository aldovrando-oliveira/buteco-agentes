**Issue:** #352. Fatias: F1 #353, F2 #354, F5 #355, F3 #356, F4 #357.

# Suítes .NET mais leves: reuso de contêiner primeiro; dublê só onde a asserção não usa a infraestrutura

## Why

As suítes .NET que sobem contêiner levam ~15 min somadas (912 s na baseline de 06/12/2026, `49d3d66`, as seis aprovadas), e a maior parte desse tempo não é teste: no `apps/api`, **69% das vagas de execução** passam sem nenhum corpo de teste rodando; no `apps/workers`, **36% da parede**. O custo fixo é por classe: subir um Postgres (e, no workers, um RabbitMQ), migrar e compor o host.

**O objetivo mudou durante a proposta, e a change diz isso de frente.** A pergunta de partida era trocar contêineres por mocks, stubs e fakes onde isso não tirasse o valor da asserção. A medição desmentiu a premissa: **no `apps/api`, o contêiner é ~30% do custo fixo de uma classe** (2,6–2,7 s de 8,5–9,2 s, medido isolado); **os outros ~70% são migração e subida do host com o anel de chaves**, e os testes B (o banco como armazenamento) continuam precisando do host, porque afirmam status HTTP, autorização e fio. Um dublê tiraria o contêiner e a migração, o que o **reuso** (um servidor por assembly, banco próprio por classe copiado de um template migrado) também tira, sem trocar o motor; e o dublê só chegaria lá criando portas de produção para o teste, que a convenção 2 proíbe. **Novo objetivo: reuso de contêiner primeiro; dublê só onde a infraestrutura não é usada pela asserção** (o RabbitMQ que a classe sobe e não afirma, a lógica pura presa a um host).

A convenção 5 do `01` manda "Testcontainers, não mocks, para os caminhos principais; fakes só para dependências HTTP externas". "Caminhos principais" nunca foi definido, e o reuso não está previsto. A change não contorna a regra: propõe a **nova redação**, com o critério que decide (a asserção depende ou não do motor), as condições do reuso para classes que dependem do motor, e a prova pela convenção 15 onde a infraestrutura de um guarda muda.

## What Changes

- **Convenção 5 do `01`, nova redação** (design, D1): motor real quando a asserção depende dele (lista fechada); **reuso de contêiner como primeiro recurso**, inclusive para essas classes, com cinco condições (banco próprio do template; nada altera nem lê o servidor fora do próprio banco; migrations e acordo entre apps partem do schema vazio; concorrência provada contra o defeito quando a fixture muda; teste que afirma tempo de execução no Postgres não divide servidor); **dublê só onde a asserção não usa a infraestrutura**, em três formas, sem porta de produção criada para teste; prova pela convenção 15 em todo teste que troca infraestrutura por dublê.
- **Inventário por categoria** (`docs/inventario-testes.md`, documento vivo fora da change, design D14): 248 classes com contêiner, **A 96, B 129, C 1, D 22**, cada uma com a asserção que decide citada por arquivo e linha; **revisado** com o destino por fatia, as **28 exceções ao template** marcadas `[vazio]`, as **18 A de concorrência** marcadas `[conc]`, e o eixo do RabbitMQ do workers, que é o que decide o ganho lá.
- **Fatias em changes pequenas, reuso primeiro, nenhuma classe A vai para dublê** (design, D7): **F1 `apps/workers`** (tirar o RabbitMQ que a asserção não usa; menor risco), **F2 `apps/api`** (Postgres compartilhado com template; maior ganho), **F3 `apps/inbox` e `tests/`** (reuso, respeitando as exceções de migração e de acordo), **F4** (extração das classes D), e **F5 `apps/workers`** (Postgres compartilhado, medido em −31,6 s), que roda logo depois da F2: ordem **F1 → F2 → F5 → F3 → F4**. A fixture do servidor compartilhado mora em `tests/Shared/` e entra em cada projeto de teste por arquivo vinculado, sem `ProjectReference` cruzado (design, D13).
- **Recusa registrada** (design, D8): migrar B para dublê no `apps/api` e no `apps/inbox` sai do escopo: ganho de 10–20 s e 5–10 s [E], e quase sempre exigiria porta de produção.
- **Lista das mudanças de produção que os B pediriam** (design, D9), à parte: nenhuma é proposta.
- **`02-HISTORICO_E_STATUS.md`**: a entrada da change com o novo objetivo, a baseline, a série baseline × POC, a decomposição com [M] e [E] separados e as decisões; itens em aberto.
- **`docs/development.md`, "Rodar os testes"**: a régua da convenção 5 na forma de quem escreve teste, e onde fica o inventário.
- **Nenhum código de produção nem de teste muda nesta change.** Ela fecha a regra, o inventário e o plano; o código muda nas fatias, cada uma com issue, baseline e fechamento próprios.

## Capabilities

### New Capabilities

- `test-infrastructure`: o que roda contra infraestrutura real, como o reuso de contêiner preserva o isolamento, o que aceita dublê e o que uma troca de infraestrutura precisa provar. É a forma verificável da nova convenção 5, que as fatias cumprem.

### Modified Capabilities

Nenhuma. O requisito do paralelismo do `apps/api` (`api-scaffold`, #302) não muda: a série desta change roda com 6 threads, e a recalibração fica para o gatilho do `02`.

## Impact

- `01-ARQUITETURA_E_CONVENCOES.md`: convenção 5 reescrita; convenção 15 ganha a remissão para a troca de infraestrutura.
- `02-HISTORICO_E_STATUS.md`: entrada da change e itens em aberto.
- `docs/development.md`: "Rodar os testes".
- `openspec/specs/test-infrastructure/spec.md`: nova, pelo sync do archive.
- **Interseção com a frente das Ferramentas (#340–#349; a #341 fechou em 06/12/2026, as #342–#349 seguem abertas)**: 25 classes `[MCP]` com contêiner no inventário (21 no api, 3 no workers, 1 em `tests/`), mais as que a #167 acrescentou depois da baseline (`8d20ca1`), ficam fora das fatias até a frente fechar. F1 toca o `WorkerInfrastructureFixture` (a #345 vai usá-lo; a superfície pública fica igual); F2 toca o `ApiFactoryFixture`, de que classes `[MCP]` também derivam, e a fatia decide na hora entre deixá-las na fixture antiga ou esperar a frente (design, D10).
- Duração projetada: ver design, D4 (tabela com [M] e [E] separados): [M] −158,7 s, [E] −57 a −80 s, sobre 912 s. O
  [M] da F1 (−35,4 s) é **teto**: a rodada que o mediu também tirou o RabbitMQ de duas classes `[MCP]` que a F1 não
  toca. Por isso a proporção entre reuso e "tirar o não usado" fica, na prática, um pouco mais a favor do reuso.
- Nome da change: `suites-dotnet-mais-leves` continua servindo (nomeia o resultado, não o meio); a alternativa, se o dono preferir o meio no nome, é `reuso-de-conteiner-nas-suites-dotnet` (design, D12). Decidido: o nome fica.
