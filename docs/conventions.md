# Convenções e premissas

As regras que governam como código é escrito, testado e organizado neste
repositório. Elas não estão codificadas em lugar nenhum — são o padrão que se
formou ao longo do projeto, e vale conferir contra elas antes de propor
qualquer mudança.

Para a arquitetura e o modelo de domínio, ver
[architecture.md](architecture.md). Para o processo de contribuição, ver
[CONTRIBUTING.md](../CONTRIBUTING.md).

---

## Índice

- [Estrutura do repositório](#estrutura-do-repositório)
- [Isolamento entre apps e a régua de `libs/`](#isolamento-entre-apps-e-a-régua-de-libs)
- [Gerenciamento de pacotes](#gerenciamento-de-pacotes)
- [Sequenciamento de trabalho](#sequenciamento-de-trabalho)
- [Sem abstração prematura](#sem-abstração-prematura)
- [Credenciais e segredos](#credenciais-e-segredos)
- [Degradação graciosa](#degradação-graciosa)
- [Checagem de integridade no startup](#checagem-de-integridade-no-startup)
- [Contratos entre apps](#contratos-entre-apps)
- [Testes](#testes)
- [Frontend](#frontend)
- [Documentação](#documentação)

---

## Estrutura do repositório

```
docker-compose.yml          # Postgres + RabbitMQ + WAHA para desenvolvimento
docker-compose.prod.yml     # stack completo de servidor
global.json                 # fixa a versão do SDK do .NET
Directory.Build.props       # propriedades comuns aos projetos .NET
Directory.Packages.props    # Central Package Management
libs/
  ProviderCatalog/          # identidade de cada provedor de LLM
  ProviderCatalog.Tests/
  OutboundDestinations/     # política de destino das conexões de saída (#320)
  OutboundDestinations.Tests/
apps/
  api/                      # ASP.NET Core Minimal API
  workers/                  # .NET Worker Service
  inbox/                    # ASP.NET Core Minimal API, banco próprio
  connectors/               # ASP.NET Core Minimal API, sem banco
  frontend/                 # Vite + React + TypeScript + Mantine
tests/
  CrossAppTaskStoreCompatibility.Tests/   # acordo de schema api ↔ workers
  InboxOrchestratorRoundTrip.Tests/       # round-trip inbox → api → workers
  ApiConnectorsRoundTrip.Tests/           # validação de pasta api → connectors
deploy/
  migrate/                  # migration bundle one-shot
docs/                       # esta documentação
openspec/                   # propostas, specs, design e tasks de cada mudança
scripts/                    # utilitários de verificação
```

Cada app .NET tem sua própria solution (`Api.sln`, `Workers.sln`,
`Inbox.sln`, `Connectors.sln`), com `src/` e `tests/` dentro da pasta do app.

---

## Isolamento entre apps e a régua de `libs/`

Nenhum `.csproj` ou arquivo do frontend pode referenciar código de outro app
diretamente. Referências entre domínios de apps diferentes são sempre
validadas via HTTP autenticado, nunca por FK.

**`libs/` só existe quando houver necessidade real de compartilhamento**, com
justificativa explícita no `design.md` da mudança que a criar. Hoje há dois
casos, os dois referenciados por `apps/api` e `apps/workers` (nunca um pelo
outro):

- `libs/ProviderCatalog`, carregando só a identidade de cada provedor de LLM e o
  nome da seção de configuração — o mínimo que os dois processos precisam
  concordar, não um mecanismo geral de código compartilhado;
- `libs/OutboundDestinations` (#320), a política de destino das conexões de saída:
  a lista de faixas de endereço recusadas e a guarda do `ConnectCallback`. É uma
  lista de segurança que tem de ser uma só, sem dependência fora do BCL; duas
  cópias divergiriam sem teste que as amarrasse (design da change
  `mcp-destino-das-requisicoes`, D3).

Os três projetos em `tests/` são exceções de natureza diferente: referenciam
múltiplos apps de propósito, só para verificar acordos que nenhum app
sozinho consegue verificar. Nenhum app referencia esses projetos de volta,
nem eles são publicados junto.

---

## Gerenciamento de pacotes

**Central Package Management.** As versões de pacotes NuGet ficam em
`Directory.Packages.props`, na raiz; os `.csproj` referenciam pacotes **sem**
o atributo `Version`.

Antes de fixar qualquer versão de runtime, linguagem, framework ou biblioteca
como decisão, verifique a versão estável e ainda suportada na data — nunca
assuma a partir de memória.

---

## Sequenciamento de trabalho

**Catálogo/cadastro → vínculo → execução → UI**, sempre nessa ordem, em toda
linha de trabalho.

Corolário: se a etapa de UI descobrir que precisa de um dado que o backend
não serve, isso é **achado a reportar e sequenciar** — nunca backend feito de
improviso dentro da mudança de tela.

---

## Sem abstração prematura

Espere dois ou três consumidores reais antes de extrair código compartilhado.

O mesmo vale para configuração: uma opção só existe quando há cenário real de
alguém precisar de outro valor. O TTL do token de operador é configurável
(política de produto, varia por ambiente); o TTL do token de serviço não é
(nunca sai do processo).

O mesmo raciocínio decide **jsonb versus tabela relacional**: jsonb quando
não há necessidade de FK ou de consulta relacional; tabela quando os dois
lados do vínculo são entidades com identidade própria.

No frontend a régua é a mesma, e o gatilho é repetição **já observada**,
nunca prevista. Os componentes visuais compartilhados do painel saíram de
cópias idênticas contadas antes de extrair.

---

## Credenciais e segredos

- Sempre **write-only**: nunca retornadas em nenhuma resposta.
- Criptografadas com **AES-GCM**, com chave por domínio via variável de
  ambiente.
- Padrão "deixe em branco para manter a atual" na edição.
- Segredo compartilhado entre apps (como a chave de assinatura de token) vai
  por configuração com o mesmo valor nos dois, **nunca** por chamada entre
  processos.

---

## Degradação graciosa

Falha de dependência externa — MCP, alvo de delegação, entrega de webhook,
envio ao canal — **nunca derruba a task principal**. É logada, não propagada.

Quando a falha precisa ser visível para o operador, ela vira **estado
persistido além do log**: a degradação continua graciosa, só deixa de ser
invisível.

Todo `BackgroundService` deste repositório captura suas próprias falhas
recuperáveis **por unidade de trabalho**, e nunca depende de
`HostOptions.BackgroundServiceExceptionBehavior` para isso. `Ignore` não
reinicia o serviço após a primeira exceção — fica "vivo mas morto", pior que
o crash que evita — e é política de host, não de dependência específica.

> **O defeito que essa degradação evita já apareceu três vezes com a mesma
> forma**: um `try/catch` correto existe, mas a chamada que mais
> realisticamente falha (consulta ao banco, decifragem de credencial) está
> posicionada **fora** dele, então a exceção escapa antes de chegar à
> proteção. Ao revisar qualquer `try/catch` de degradação graciosa, confira
> se **todas** as chamadas capazes de falhar antes do resultado esperado
> estão dentro dele — não só a que motivou o `catch` originalmente. Não é
> uma checagem restrita a `BackgroundService`: um handler de endpoint HTTP
> comum já teve exatamente o mesmo defeito.

---

## Checagem de integridade no startup

**É o padrão para todo registro que possa ficar incompleto em silêncio — não
documentação em prosa.**

Já aplicado a quatro casos de natureza diferente:

| Caso | Checagem | App |
|---|---|---|
| DI keyed para ponto de extensão tipo-plugin | `ValidateChannelAdapterRegistrations` | `apps/inbox` |
| Classificação de rotas anônimas | `RouteAuthenticationExtensions.ValidateRouteAuthenticationClassification` | `apps/api`, `apps/inbox` |
| Fuso horário do sistema | `ValidateTimeZoneConfiguration` | `apps/workers` |
| Extratores de conteúdo por `SourceType` | checagem bidirecional no startup | `apps/api` |

Cada uma é chamada no fim do `Program.cs` correspondente e derruba o boot se
a coerência não se sustentar.

A checagem vale nos **dois sentidos** quando houver lista esperada e
realidade mapeada: item declarado sem contraparte real é tão problema quanto
o inverso.

### As duas formas do padrão, e por que a escolha importa

| Forma | Roda sobre | Quando usar |
|---|---|---|
| **Host construído** | `IHost` / `WebApplication`, depois do `Build()` | o caso geral — derruba o boot de verdade |
| **`IServiceCollection`** | antes do `Build()` | obrigatória para inspecionar **descritores de DI keyed**, porque é ali que as chaves registradas são enumeráveis |

O custo da forma `IServiceCollection` é que testar a checagem diretamente
verifica **a extensão**, não o caminho de boot: mover ou remover a chamada do
`Program.cs` deixa esses testes verdes e a aplicação sobe com registro
divergente.

Quem usar essa forma paga **um teste a mais**, que captura a
`IServiceCollection` real pelo `ConfigureServices` da `WebApplicationFactory`
(que roda depois de todos os registros do `Program.cs`) e afirma a coerência
sobre a composição de produção. É barato — sem container, sub-segundo — e é o
único que pega o caso "chamada removida **e** registro divergente".

---

## Contratos entre apps

**Contrato entre apps inclui o formato de fio, não só os campos.** Nome, tipo
e forma de serialização (enum como string, nunca ordinal) fazem parte do
requisito.

Defeito de formato pertence a quem **expõe**, e se corrige lá, em mudança
própria sequenciada antes — não se contorna no consumidor.

Vale também para as **opções de serialização** em si (encoder de escaping,
naming policy, tratamento de null), não só a representação de um campo:
dois pontos que serializam o mesmo tipo com opções diferentes produzem
payloads estruturalmente diferentes mesmo com os campos certos.

> **A cláusula de naming policy morde de forma sutil.** A política camelCase
> minúscula apenas a primeira letra, então uma propriedade `A2A` vai para o
> fio como `a2A`, e o consumidor que lê `a2a` recebe campo ausente. **Um
> teste que desserializa a resposta para o mesmo tipo é cego a isso** — a
> chave passa pela mesma política na ida e na volta e sempre casa. O teste
> que pega inspeciona o **texto** do JSON. Sempre que um nome de propriedade
> tiver sigla, número ou maiúsculas consecutivas, fixe o nome no fio
> explicitamente.

**Nunca confie em SDK de terceiro de memória.** Decompile (`ilspycmd`) ou
busque documentação real antes de codificar contra qualquer comportamento não
verificado. Vale também para nomes de header, campos de payload e rotas de
sistemas externos citados dentro de uma spec: requisito errado sobrevive ao
archive.

---

## Testes

**Testes de integração com infraestrutura real** — Testcontainers com
Postgres e RabbitMQ, não mocks, para os caminhos principais. Fakes apenas
para dependências HTTP externas.

Toda mudança de comportamento pede asserção explícita — nunca "processado
corretamente" genérico — e todo caso "com item" ganha o par "sem item" ou
vazio testado.

### Teste de acordo entre dois lados

Usa o **artefato real produzido por um lado contra o outro**, nunca um
artefato forjado no teste com a mesma configuração dos dois lados. Fixture
montado pelo próprio teste passa igual com o comportamento certo e com o
errado, e por isso não prova nada.

Na prática: token emitido pela outra API de verdade, JSON bruto lido da
resposta real em vez de round-trip pelo mesmo tipo, e — quando o ponto é
provar independência — a outra ponta deliberadamente inalcançável durante o
teste.

### Um guarda só vale depois de ter falhado contra o defeito real

Escreva o teste, **reintroduza o defeito de propósito**, veja reprovar, e só
então mantenha a correção.

Quatro guardas desta base passaram verde **com o defeito presente** antes de
serem consertados. Guarda não verificado é pior que nenhum, porque dá
impressão de cobertura sem ter.

**O erro tem uma segunda forma, que só aparece na implementação: o guarda no
lugar errado.** Um teste pode reprovar antes **e depois** da correção — e
passar a impressão de estar funcionando, porque a primeira metade da
verificação deu certo — quando ele afirma a garantia no componente errado.
Já aconteceu com três guardas que afirmavam unicidade dentro de cada
resolvedor de tools, enquanto a correção era global, no ponto que une os dois
conjuntos.

Ao escrever o guarda, cheque não só que ele reprova, mas que ele reprova **no
componente que a correção vai tocar**.

### "Pré-existente" e "ambiental" exigem a baseline

Antes de classificar uma falha de teste como pré-existente ou ambiental,
**rode a suíte contra a baseline num `git worktree` limpo**. É barato, não
mexe na sua árvore de trabalho, e é a única coisa que separa "já estava
assim" de "eu quebrei".

Três vezes nesta base uma falha foi classificada como pré-existente ou
ambiental e a classificação estava errada, cada vez por um motivo diferente:
um `TimeoutException` lido como latência do Podman quando era o próprio
timeout do teste cortando a espera; um `ObjectDisposedException` lido como
corrida de disposal quando o mecanismo real era outro; e uma suíte reprovando
em bloco lida como limite de contenção de containers quando a classe
responsável era da própria mudança.

**E a metade que a baseline não resolve:** uma baseline que *também* falha
remove a hipótese de regressão, e **só** ela. Não promove o sintoma a
"ambiental" nem dispensa achar a causa. Esse foi exatamente o erro de uma das
três leituras acima — o bisect comparou base e HEAD, viu falha idêntica, e
registrou "causa ambiental confirmada", quando a causa real só apareceu
depois.

> Baseline verde acusa regressão; baseline vermelha não absolve ninguém.

### Todo risco nomeado tem contraparte verificável

Um risco listado na seção de Risks de um `design.md` precisa de cenário na
spec e teste, ou de justificativa explícita de por que não é testável. Risco
listado e não coberto é o padrão de falha mais caro desta base, porque parece
cuidado sem ser.

---

## Estimativa de tamanho de mudança

**Estimar por diffstat de um commit anterior engana de duas formas conhecidas**,
e as duas foram medidas nesta base:

1. **O headline de um commit inclui os artefatos OpenSpec.** Um commit de
   referência com 30 arquivos e 1593 linhas tinha 8 arquivos e 787 linhas em
   `openspec/` — metade das linhas. O código real foram 21 arquivos e 592
   linhas. Comparar trabalho de código contra o headline subestima por
   construção.
2. **Cobertura de teste varia por uma ordem de grandeza entre mudanças**, e o
   diffstat não distingue. Uma âncora tinha 1 arquivo de teste; a mudança
   estimada contra ela teve 11, com 42% de todo o trabalho manual.

**A régua que mais corrige a intuição: contagem de arquivo é dirigida pelo
número de operações CQRS, não por complexidade.** Numa mudança medida, 24
arquivos de comando/handler/result somaram 450 linhas — média de 19 linhas por
arquivo. Uma etapa com muitas operações simples produz muitos arquivos
minúsculos; uma com poucas operações e lógica pesada produz poucos arquivos
longos. Projetar as duas com o mesmo fator é o erro.

Na prática: estime **por componente** (custo por operação CQRS, por cenário de
teste, por grupo de endpoints), só sobre **código**, e cite a âncora
**decomposta**, nunca o headline dela.

**E projete só depois que a verificação fechar.** Uma projeção por componente
feita antes do fim da verificação erra para baixo por construção — os
componentes que a verificação ainda vai descobrir não estão nela para serem
contados. Medido: uma projeção subiu ~15% entre a primeira redação do
`design.md` e a revisão, sem nenhuma mudança de escopo, porque três itens só
existiram depois de decompilar um SDK e consultar o banco. O número não é um
fator a somar em projeções futuras; a lição é o **momento** de contar.
Projeção feita durante a verificação é rascunho, não estimativa.

---

## Frontend

- **Página busca dados e repassa como prop.** Componente apresentacional
  nunca importa hook de query ou mutation diretamente.
- **Cada feature mantém seu próprio `request<T>` / `ApiError` fino** — sem
  cliente HTTP compartilhado entre features. Preocupação transversal (token)
  entra como módulo fino que cada `request<T>` importa, não como cliente
  comum.
- **Feature se organiza por conceito de domínio, não por origem do dado.**
  Uma rota `/channels/{id}/algo` pode pertencer a outra feature que não
  `channels`.

### Ações, botões e listas das telas de cadastro

Definidas pelo dono para as telas das Ferramentas (#347) e seguidas pelas que vierem depois (#348, #349). As telas
anteriores não foram migradas: mudam só quando uma change própria as tocar.

- **Formulário:** as ações ficam no fim, alinhadas à esquerda, nesta ordem: a principal ("Cadastrar" ou
  "Salvar"), "Cancelar" e a secundária (como "Testar conexão", com contorno azul).
- **Detalhe:** as ações ficam no cabeçalho, à direita: "Editar", a secundária ("Testar conexão") e
  "Desativar", com contorno vermelho e confirmação em modal. Não há card próprio de desativação no corpo.
- **O botão diz só a ação**, sem o nome da entidade ("Salvar", não "Salvar ferramenta"). A exceção é o botão de
  cadastro da lista ("Nova ferramenta").
- **Lista sem quadros de contagem.** A tabela é o conteúdo; total e contagem por estado não aparecem fora dela.
- **Registro sem detalhe próprio:** quando o registro só tem a página de edição (o endpoint da Ferramenta, #348),
  "Excluir" mora no cabeçalho da edição, à direita, depois das secundárias, com contorno vermelho e confirmação em
  modal. A lista ou a tabela que o mostra não ganha coluna de ações nem ícone sem texto.

### Seções editáveis na mesma aba

Quando uma aba tem mais de uma seção com rascunho próprio (os servidores MCP e as Ferramentas do agente, #349), a
edição é **exclusiva**: a seção com alteração não salva trava a outra (caixas desabilitadas; ver a lista e abrir o link
continuam), e a travada mostra no topo "Salve ou descarte as alterações em … para editar …". A barra de alterações é
**uma só**, com os textos da seção em edição, e cada seção salva com o próprio `PUT`. A guarda de saída é uma, armada
pela seção em edição. O rótulo do botão da barra é o mesmo nas seções ("Salvar vínculo" no agente, até a #376).

### Regra de outro app que a tela não recalcula

Quando o resultado depende de uma regra que só outro app aplica e a API não expõe (o dedupe de nomes de tool do
`apps/workers`, #349), a tela mostra uma **nota fixa** sobre o efeito, sem calcular o caso nem afirmar o resultado (o
nome final, o sufixo). A nota não bloqueia nada. O que a API recusa, a tela pode antecipar com os dados que já tem (a
colisão entre Ferramentas, #349); o que outro app decide, não.

### JSON cuja ordem das chaves é contrato

O `JSON.parse` do navegador põe na frente, em ordem numérica, as chaves que parecem índice de array (`"10"`, `"2"`).
Toda leitura em que a ordem das chaves é contrato (o body da operação e a função que o modelo vê, #348) passa pelo
parser ordenado da feature (`features/http-tools/utils/orderedJson.ts`), para uma árvore com as propriedades em
lista, e a escrita sai da mesma árvore, sem passar por objeto JS. `response.json()` nessas respostas reordena sem
ninguém ver; o teste que protege isso usa uma chave numérica.

### Bloco compartilhado com textos por consumidor

Quando duas features têm o mesmo bloco de formulário (a autenticação de saída do servidor MCP e da Ferramenta, em
`components/outbound-auth/`), o bloco é um componente só, e as frases que mudam de um consumidor para o outro vêm de
um objeto de textos que cada feature declara **por inteiro**, letra por letra. Montar a frase por pedaço esconderia
uma diferença de texto atrás de uma concatenação. O bloco não pergunta qual é o consumidor; o que é regra de um
só (o teste de conexão, por exemplo) fica na feature.

### A UI nunca afirma mais do que o sistema sabe

Se o dado não é coletado, a interface não o insinua. Um único indicador de
envio, jamais dois checks, porque entrega e leitura são recibos que o desenho
escolhido não coleta. Valor de enum desconhecido renderiza indicador neutro,
nunca reaproveita o indicador de sucesso.

A asserção que protege isso é a **negativa** — afirmar a ausência do segundo
indicador — porque é ela que impede a regressão bem-intencionada de "deixar
parecido com o WhatsApp".

### Mudança visual só é verificada por olho humano

A suíte roda em jsdom, que não enxerga cor, contraste nem layout. Uma mudança
de tema ou de composição pode deixar a suíte inteira verde e o painel
ilegível.

Mudança que mexe em aparência traz **conferência manual como tarefa
própria**, tela a tela, nos dois esquemas de cor. E a conferência é
**iterativa**, porque cada correção muda o que fica visível.

O que a suíte pode cobrir é contrato: que o token vale o que a spec diz, que
o componente recebe o que promete, que o link aponta para a rota certa.

### Papel visual que troca de ponta da escala precisa de variável por esquema

`gray[n]` é claro nos dois esquemas e `dark[n]` é escuro nos dois, então um
tom fixo usado como fundo de superfície funciona num tema e quebra no outro.
A causa é conceitual: no tema claro a superfície sutil é *mais clara* que o
card; no escuro, *mais escura*.

A saída é uma variável declarada nos dois esquemas pelo resolver, ou um token
da biblioteca que já troque sozinho.

---

## Documentação

### Fronteira de idioma

A divisão é por **camada**, não por arquivo:

| Camada | Idioma | Arquivos |
|---|---|---|
| Vitrine e legal | inglês | `README.md`, `LICENSE`, `NOTICE`, `SECURITY.md`, `CODE_OF_CONDUCT.md` |
| Trabalho real | pt-BR | `docs/**`, `CONTRIBUTING.md`, `CHANGELOG.md` |

`CONTRIBUTING.md` e `CHANGELOG.md` ficam em pt-BR apesar de estarem na raiz
porque ambos são derivados de material em português — as mudanças
arquivadas, o fluxo OpenSpec, os documentos internos. Traduzi-los criaria uma
segunda fonte de verdade em outro idioma.

O `README.md` declara essa fronteira explicitamente, para que ninguém
descubra o idioma clicando num link.

### Link para mudança arquivada usa o caminho de `archive/`

Uma mudança arquivada muda de caminho: `openspec/changes/<nome>/` vira
`openspec/changes/archive/AAAA-MM-DD-<nome>/`. Todo link escrito durante a
mudança quebra no arquivamento.

**Sempre escreva o link já com o caminho de `archive/`** quando a mudança
estiver arquivada. Esta é a causa mecânica mais comum de link quebrado neste
repositório.

### Integridade é verificada por script

Manter a documentação correta não depende só de disciplina. O script
[`scripts/check-docs.py`](../scripts/check-docs.py) verifica as invariantes e
falha identificando arquivo e problema:

- todo link relativo em `.md` resolve para um caminho existente;
- nenhum link aponta para `openspec/changes/<nome>/` quando a mudança está
  arquivada;
- todo diretório em `apps/` aparece em `docs/architecture.md`, e todo app
  descrito lá existe em `apps/` (checagem nos dois sentidos);
- `CHANGELOG.md` contém a seção `[Unreleased]`.

A varredura cobre a **documentação viva**: raiz, `docs/`, `.github/` e
mudanças ativas. Ficam de fora os dois documentos internos do mantenedor e
`openspec/changes/archive/`, porque mudança arquivada é registro histórico
congelado — corrigir um link dentro de uma delas falsificaria o que foi
escrito naquele momento. Violação irreparável mantida no relatório treina
qualquer pessoa a ignorar o relatório inteiro.

Rode-o antes de abrir um pull request — ver [CONTRIBUTING.md](../CONTRIBUTING.md).

### Documentos internos do mantenedor

`01-ARQUITETURA_E_CONVENCOES.md` e `02-HISTORICO_E_STATUS.md`, na raiz, são
notas de trabalho do mantenedor: memória de decisões, histórico de mudanças e
itens em aberto. São **fonte** para esta documentação, nunca destino — o
fluxo é em sentido único, e `docs/` descreve o estado atual sem narrar
histórico.

### Quando a implementação diverge do design

Toda vez que um achado técnico durante a implementação muda uma decisão, o
`design.md` é corrigido para refletir a causa real — nunca fica registrado
apenas no resumo da conversa.
