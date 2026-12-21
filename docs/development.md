# Ambiente de desenvolvimento

Como preparar a máquina, subir a infraestrutura, rodar cada um dos quatro
apps, executar os testes e construir as imagens Docker.

Para o inventário completo de variáveis de ambiente, ver
[configuration.md](configuration.md). Para deploy em servidor, ver
[deployment.md](deployment.md).

---

## Índice

- [Pré-requisitos](#pré-requisitos)
- [Testcontainers com Podman](#testcontainers-com-podman)
- [Subir as dependências (Postgres, RabbitMQ, WAHA)](#subir-as-dependências-postgres-rabbitmq-waha)
- [Migrations](#migrations)
- [Rodar cada app](#rodar-cada-app)
  - [apps/api](#appsapi)
  - [apps/workers](#appsworkers)
  - [apps/inbox](#appsinbox)
  - [apps/connectors](#appsconnectors)
  - [apps/frontend](#appsfrontend)
- [Autenticação em desenvolvimento](#autenticação-em-desenvolvimento)
- [Checklists de round-trip manual](#checklists-de-round-trip-manual)
- [Rodar os testes](#rodar-os-testes)
- [Medição de suítes](#medição-de-suítes)
- [Construir as imagens Docker](#construir-as-imagens-docker)

---

## Pré-requisitos

- **.NET SDK 10** — `dotnet --version` deve reportar `10.x`. A versão exata
  está fixada em `global.json` (`10.0.301`, com `rollForward: latestFeature`).
- **Node.js 20+** e npm — para `apps/frontend`.
- **Docker**, ou **Podman** com `podman machine` rodando — para o
  `docker-compose.yml` de desenvolvimento e para os testes de integração, que
  sobem Postgres e RabbitMQ efêmeros via
  [Testcontainers](https://testcontainers.com/).

Se você usa Podman, leia a próxima seção antes de rodar qualquer teste.

---

## Testcontainers com Podman

Com Podman são **duas** variáveis, e **as duas são obrigatórias**: faltando
qualquer uma, a suíte de integração reprova inteira — e nos dois casos a falha
**parece defeito de código**, não de ambiente. Nenhuma das duas é definida
sozinha.

O trecho abaixo detecta o runtime disponível e exporta as duas quando é o Podman
que está no ar, então serve nas duas máquinas sem alteração. **Copie o bloco
inteiro** — foi perder a segunda linha dele que invalidou uma baseline em
12/09/2026:

```bash
if ! command -v docker >/dev/null && command -v podman >/dev/null; then
  export DOCKER_HOST="unix://$(podman machine inspect --format '{{.ConnectionInfo.PodmanSocket.Path}}' | head -1)"
  export TESTCONTAINERS_RYUK_DISABLED=true
fi
```

`TESTCONTAINERS_RYUK_DISABLED` é necessário porque o contêiner de limpeza do
Testcontainers pressupõe socket do Docker. Sem Ryuk, os contêineres efêmeros
são removidos ao fim da execução pelo próprio Testcontainers; se uma execução
for interrompida, sobram contêineres a remover à mão com `podman ps -a`.

**As duas variáveis falham de formas diferentes, e a segunda engana mais.**

| Variável ausente | Sintoma |
|---|---|
| `DOCKER_HOST` | erro de conexão ao daemon — sintoma claro |
| `TESTCONTAINERS_RYUK_DISABLED` | a conexão funciona e o Ryuk tenta bind-montar o socket do host dentro de um contêiner; o Podman no macOS responde `operation not supported` (`DockerApiException`, HTTP 500) e **toda** classe que usa Testcontainers reprova em ~1 s — o que parece falha de teste em massa |

O sinal que distingue os dois casos é a pilha terminar em
`ResourceReaper.GetAndStartNewAsync` dentro do `InitializeAsync` da fixture:
aí é infraestrutura, não código.

**E quem escrever script de suíte: registre o valor das duas variáveis na saída,
antes de rodar.** Este documento já trazia as duas num bloco só, com a tabela de
sintomas acima, e mesmo assim um runner de baseline foi escrito com só a
primeira. O que teria custado um segundo para diagnosticar — e custou uma
baseline inteira — é o script imprimir `DOCKER_HOST` **e**
`TESTCONTAINERS_RYUK_DISABLED` no seu próprio registro de ambiente. Prosa
correta não impede transcrição pela metade; a saída do runner impede.

---

## Subir as dependências (Postgres, RabbitMQ, WAHA)

```bash
cp .env.example .env   # as portas já vêm alinhadas; não edite sem necessidade
docker compose up -d   # ou: podman compose up -d
```

Isso sobe:

- **Postgres** na porta `15532`, com banco, usuário e senha definidos no `.env`.
- **RabbitMQ** nas portas `15772` (AMQP) e `15872` (UI de management, em
  `http://localhost:15872`, com as mesmas credenciais do `.env`).

> **Por que portas não-padrão.** Os `appsettings.Development.json` dos três apps
> são **versionados** e apontam para `15532`/`15772`. O `.env.example` traz os
> mesmos valores, de modo que copiar o exemplo e subir o compose produza um
> ambiente que conecta, sem ajuste manual. Se você mudar as portas no `.env`,
> mude também nos `appsettings` — ou exporte `ConnectionStrings__Postgres` e
> `RabbitMq__Port` no ambiente, que é o caminho que não mexe em arquivo
> versionado.
- **WAHA** (WhatsApp HTTP API) na porta `3000` (padrão), usado por
  `apps/inbox` para exercitar o adapter `waha`. Sobe sem sessão
  pré-configurada — ver
  [checklist de round-trip com WAHA](#checklist-de-round-trip-manual-com-waha).

Os dados persistem em volumes nomeados entre `docker compose down` e
`docker compose up`. Para apagar tudo, inclusive os volumes:

```bash
docker compose down -v
```

Este compose é **apenas infraestrutura de desenvolvimento local**. Não
confundir com `docker-compose.prod.yml`, que sobe o stack completo em
servidor — ver [deployment.md](deployment.md).

---

## Migrations

Dois bancos independentes, cada um com sua migration:

```bash
# apps/api — banco compartilhado com apps/workers
cd apps/api/src/Buteco.Api
dotnet ef database update

# apps/inbox — banco próprio (buteco_inbox), criado automaticamente
# se ainda não existir no mesmo servidor Postgres
cd apps/inbox/src/Buteco.Inbox
dotnet ef database update
```

`apps/workers` compartilha o schema de `apps/api`, mas **nunca o cria** — não
aplica migration em runtime nem em tempo de deploy. `apps/inbox` não tem
nenhuma tabela em comum com os outros dois.

---

## Rodar cada app

### apps/api

```bash
cd apps/api
dotnet run --project src/Buteco.Api
```

Escuta em `http://localhost:5017` em desenvolvimento.

Lê `ConnectionStrings:Postgres`, `RabbitMq:*` e `Auth:*` via
`appsettings.Development.json` (defaults de dev, os mesmos do `.env.example`)
ou por variáveis de ambiente (`ConnectionStrings__Postgres`,
`RabbitMq__Host`, `Auth__BootstrapAdminEmail`, etc.) — nunca fixados em código.

Os segredos dos clientes de serviço (`Identity:ServiceClients:Inbox:Secret` e
`Identity:ServiceClients:Connectors:Secret`) são **obrigatórios**: o processo falha ao
subir sem eles, e o `appsettings.Development.json` já traz os de desenvolvimento.
`Auth:BootstrapAdminEmail` e `Auth:OperatorPasswordHash` só servem para criar o
primeiro Admin ([Autenticação em desenvolvimento](#autenticação-em-desenvolvimento)).

Toda rota exige `Authorization: Bearer <token>`, exceto `GET /health`,
`POST /auth/session`, `GET /connect/authorize`, `GET /connect/logout` e
`GET /agents/{id}/.well-known/agent-card.json` (mais os endpoints do emissor
OIDC, `/.well-known/*` e `/connect/token`). Sem token, rota inexistente também
responde `401`. O token é o access token do emissor, obtido pelo fluxo de
["Primeiro Admin local e o fluxo do emissor"](#primeiro-admin-local-e-o-fluxo-do-emissor),
abaixo, que termina com ele em `$TOKEN`. Os exemplos abaixo o reaproveitam:

```bash
curl -i http://localhost:5017/health

# $TOKEN: o access token do emissor (ver "Primeiro Admin local e o fluxo do emissor")

# provedores de LLM disponíveis — só aparecem os que têm variável
# de ambiente configurada no ambiente de apps/api, cada um com os modelos
# HABILITADOS na lista curada (#296; a migration habilita os nove do catálogo
# estático de antes e os pares já usados por agentes)
curl -H "Authorization: Bearer $TOKEN" http://localhost:5017/providers

# curadoria (só Admin, com o papel gravado): a lista curada com a contagem de
# agentes, as opções que o fornecedor lista para a chave, habilitar e retirar
curl -H "Authorization: Bearer $TOKEN" http://localhost:5017/providers/models
curl -H "Authorization: Bearer $TOKEN" http://localhost:5017/providers/openai/vendor-models
curl -X POST -H "Content-Type: application/json" -H "Authorization: Bearer $TOKEN" \
  -d '{"model":"<id listado pelo fornecedor>"}' http://localhost:5017/providers/openai/models
curl -X DELETE -H "Authorization: Bearer $TOKEN" "http://localhost:5017/providers/openai/models?model=<id>"

# cadastrar um agente — provider/model precisam estar entre os
# disponíveis em GET /providers
curl -X POST http://localhost:5017/agents \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" \
  -d '{"name":"Atendente","instructions":"Você é um atendente simpático.","provider":"openai","model":"gpt-5.6-sol"}'

# usar o agente via A2A (SendMessage, JSON-RPC). A rota é do apps/inbox, e não do painel:
# desde a #184 o token do painel recebe 403 nela. O token de serviço do buteco-servico-inbox,
# com o segredo de desenvolvimento (appsettings.Development.json do apps/api):
SERVICE_TOKEN=$(curl -s http://localhost:5017/connect/token \
  --data-urlencode grant_type=client_credentials \
  --data-urlencode client_id=buteco-servico-inbox \
  --data-urlencode client_secret=NKJuLg/TwMPOtSsIKhT3L3HSUkWnpLhRnPCf+JD3Xyo= \
  --data-urlencode scope=buteco-api | jq -r .access_token)
curl -X POST http://localhost:5017/agents/<id>/a2a \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $SERVICE_TOKEN" \
  -d '{"jsonrpc":"2.0","id":1,"method":"SendMessage","params":{"message":{"role":"ROLE_USER","parts":[{"text":"Olá!"}],"messageId":"<uuid>"}}}'

# consultar o estado da task (GetTask)
curl -X POST http://localhost:5017/agents/<id>/a2a \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $SERVICE_TOKEN" \
  -d '{"jsonrpc":"2.0","id":2,"method":"GetTask","params":{"id":"<taskId do SendMessage>"}}'
```

A task nasce `TASK_STATE_SUBMITTED` e, com `apps/workers` rodando, avança
para `TASK_STATE_WORKING` e depois `TASK_STATE_COMPLETED` (ou
`TASK_STATE_FAILED` se o LLM falhar).

O guia completo de integração externa via A2A — AgentCard, push
notification, enumeradores, erros do protocolo e recomendações de polling —
está em [a2a-integration.md](a2a-integration.md).

### apps/workers

```bash
cd apps/workers
dotnet run --project src/Buteco.Workers
```

Além de `ConnectionStrings:Postgres` e `RabbitMq:*`, lê a configuração de
cada provedor de LLM:

| Variável | Provedor |
|---|---|
| `OpenAI:BaseUrl` / `OpenAI:ApiKey` / `OpenAI:Model` | OpenAI, ou Azure OpenAI / gateway compatível. **Não há valor utilizável no `appsettings.Development.json` versionado** — ver a nota abaixo |
| `Embedding:Provider` / `Embedding:Model` / `Embedding:Dimensions` | Modelo de embedding da indexação de bases de conhecimento (`apps/workers`). Sem credencial própria — reusa a de `OpenAI`. `apps/workers` **falha o boot** se divergir do que já está gravado no índice |
| `Anthropic:ApiKey` | Claude, via pacote oficial `Anthropic` |
| `Gemini:ApiKey` | Gemini, via pacote oficial `Google.GenAI` |

Só a configuração do provedor referenciado pelo agente em execução é usada de
fato, mas **a mesma chave precisa existir nos dois processos**. `apps/api` e
`apps/workers` são deploys separados: se `apps/api` anunciar um provedor
disponível em `GET /providers` e `apps/workers` não tiver a mesma chave, a
task termina `failed` (com log de erro no worker) em vez de travar.

> **O endpoint e a chave de LLM não vêm no repositório, e isso é deliberado.**
> `apps/workers/src/Buteco.Workers/appsettings.Development.json` traz
> `OpenAI:BaseUrl` e `OpenAI:ApiKey` como `changeme` — arquivo versionado não
> carrega credencial funcional de serviço externo. **Sem configurá-las, toda
> task termina `failed`**, e o motivo só aparece no log do worker.
>
> Passe as suas no ambiente, sem tocar o arquivo versionado:
>
> ```bash
> OpenAI__BaseUrl=https://api.openai.com/v1 OpenAI__ApiKey=sk-... \
>   dotnet run --project apps/workers/src/Buteco.Workers
> ```

`apps/workers` também exige a variável de ambiente **`TZ` do sistema
operacional** — não lida via `IConfiguration` — com o nome IANA canônico da
tz database, por exemplo `America/Sao_Paulo`, nunca com o prefixo POSIX `:`.
O processo **falha ao subir** se `TZ` estiver ausente, vazia, ou se o fuso
resolvido pelo SO não corresponder exatamente ao valor declarado. É uma
checagem de integridade no startup, o mesmo padrão descrito em
[conventions.md](conventions.md). É o único ponto de acesso a relógio e fuso
do worker, usado para renderizar o instante de processamento e o dia da
semana (sempre em pt-BR) no bloco de contexto temporal enviado ao LLM.

Esperado no console: `Worker starting at: ...`, junto com o fuso resolvido e
o offset atual (ex. `Fuso horário do sistema: America/Sao_Paulo, offset
atual: -03:00:00`) e, com um job na fila, os logs de transição de estado da
task. `Ctrl+C` encerra e loga `Worker stopping at: ...`.

> **Delegação entre agentes exige dois slots de execução livres ao mesmo
> tempo**: um para o Source, que espera, e outro para o Target. Cada instância
> de `apps/workers` executa até `TaskConsumer__MaxConcurrentExecutions` tasks ao
> mesmo tempo (default **4**), então **uma instância local basta**. Com
> `TaskConsumer__MaxConcurrentExecutions=1` (o rollback), a instância que
> espera a task delegada é a única que poderia consumi-la, e a delegação sempre
> expira pelo timeout de 120 s; nesse caso, rode um segundo
> `dotnet run --project src/Buteco.Workers` em outro terminal, com a mesma
> configuração.

### apps/inbox

Aplique a migration antes do primeiro run (ver [Migrations](#migrations)).

```bash
cd apps/inbox
dotnet run --project src/Buteco.Inbox
```

Escuta em `http://localhost:5027` em desenvolvimento.

Lê `ConnectionStrings:Postgres`, `Inbox:CredentialEncryptionKey`,
`Api:BaseUrl`, `PublicUrl:BaseUrl`, `Debounce:*`, `ServiceClient:Secret` e
`Identity:Issuer` via `appsettings.Development.json` ou variáveis de
ambiente. Quatro valores merecem atenção:

- **`Api:BaseUrl`** deve apontar para onde `apps/api` está escutando
  (`http://localhost:5017` em dev). É usado para validar o `AgentId` de um
  canal (`GET /agents/{id}`) e para o cliente A2A (`POST /agents/{id}/a2a`),
  ambos autenticados com o token de serviço que o `apps/inbox` obtém no
  emissor do `apps/api`, em `{Api:BaseUrl}/connect/token`.
- **`ServiceClient:Secret`** **precisa ser igual** ao
  `Identity:ServiceClients:Inbox:Secret` do `apps/api` (os dois
  `appsettings.Development.json` já trazem o mesmo valor). Divergente, o
  emissor responde `invalid_client`, e o inbox loga `Error`. **Com o `apps/api`
  parado**, o inbox sobe; as chamadas ao `apps/api` falham já no pedido de
  token, e durante 10 s depois de cada falha falham na hora, sem rede.
- **`Identity:Issuer`** é obrigatório desde a #182: sem ele o inbox não sobe. É o
  `PublicUrl:BaseUrl` do `apps/api` (`http://localhost:5017/` em dev, já no
  arquivo), e as chaves do emissor vêm pelo `Api:BaseUrl`. Com o `apps/api`
  parado, o inbox sobe; o token do painel recebe `503` até a primeira obtenção das
  chaves, e quem chega sem token recebe `401`.
- **`PublicUrl:BaseUrl`** deve ser a URL pela qual este processo é alcançável
  a partir de `apps/api` e `apps/workers` (`http://localhost:5027` em dev).
  É usada no `pushNotificationConfig.url` enviado em cada `SendMessage`.

Toda rota exige `Authorization: Bearer <token>`, exceto `GET /health`,
`POST /webhooks/{channelId}` e `POST /internal/push-notifications`. Use o
mesmo token de operador obtido em `apps/api`:

```bash
curl -i http://localhost:5027/health

# cadastrar um canal WAHA — credential é o JSON de WahaCredential
# serializado como string; agentId precisa existir em apps/api, que
# precisa estar rodando (o cadastro é rejeitado em fail-fast se não estiver)
curl -X POST http://localhost:5027/channels \
  -H "Content-Type: application/json" \
  -H "Authorization: Bearer $TOKEN" \
  -d '{"channelType":"waha","name":"Suporte WhatsApp","credential":"{\"ServiceUrl\":\"http://localhost:3000\",\"SessionName\":\"default\",\"AuthToken\":\"<api key do WAHA>\"}","agentId":"<id de um agente existente em apps/api>"}'

# listar e consultar canais — a credencial nunca aparece na resposta;
# webhookUrl vem pronto para configurar no canal externo
curl -H "Authorization: Bearer $TOKEN" http://localhost:5027/channels
curl -H "Authorization: Bearer $TOKEN" http://localhost:5027/channels/<id>

# ativar e desativar (idempotente, nunca exclui o registro)
curl -X POST -H "Authorization: Bearer $TOKEN" http://localhost:5027/channels/<id>/deactivate
curl -X POST -H "Authorization: Bearer $TOKEN" http://localhost:5027/channels/<id>/activate
```

O orquestrador (`IInboundMessageOrchestrator`) é um serviço interno, sem
endpoint HTTP próprio — consumido diretamente por código e pelos handlers de
webhook de cada adapter (`IInboundWebhookHandler`, despachados pela rota
genérica `POST /webhooks/{channelId}`). Mensagens bufferizadas por sessão
aguardam a janela de debounce (`Debounce:Window`, varrida periodicamente por
um `BackgroundService` a cada `Debounce:SweepInterval`) antes de disparar um
`SendMessage` real contra `apps/api`. Um segundo `BackgroundService`, a cada
`DispatchReconciliation:Interval`, resolve pelo `GetTask` os disparos cujo push
não chegou; em dev, com o push falhando, a resposta aparece com até ~3 min de
atraso, e não nunca.

### apps/connectors

Sem banco e sem migration.

```bash
cd apps/connectors
dotnet run --project src/Buteco.Connectors
```

Escuta em `http://localhost:5037` em desenvolvimento. Lê `Identity:Issuer` e
`Api:BaseUrl` (os dois obrigatórios desde a #182, e já no
`appsettings.Development.json`, como no `apps/inbox`), `Cors:*`,
`ServiceClient:Secret` (igual ao `Identity:ServiceClients:Connectors:Secret` do
`apps/api`, também já no arquivo; é com ele que o ciclo obtém o token de serviço) e,
se houver, `GoogleDrive:ServiceAccountKeyBase64`.

**Sem a chave do Google o app sobe sem provedor**, e `GET /connectors/providers`
responde `[]`. Para ligar o Google Drive, passe o arquivo JSON da chave de uma service
account em base64, **sem imprimir o valor nem gravá-lo em arquivo versionado**:

```bash
GoogleDrive__ServiceAccountKeyBase64="$(base64 -i caminho/da/chave.json | tr -d '\n')" \
  dotnet run --project src/Buteco.Connectors
```

A service account precisa da Drive API ativada no projeto dela, e cada pasta precisa
estar compartilhada com o `client_email` da conta como Leitor.

**Ciclo de sincronização.** O `appsettings.Development.json` aponta `Api:BaseUrl` para
o `apps/api` local (`http://localhost:5017`), então, com os dois apps de pé, o ciclo roda
logo depois do boot e a cada 5 minutos, sobre toda base `Synced` do banco local. Para
subir o `apps/connectors` sem o ciclo, passe `Api__BaseUrl=` vazio. O "Sincronizar
agora" é `POST /connectors/knowledge-bases/{id}/sync` com o token do operador. Os testes
do `apps/connectors` fixam o endereço vazio, para a suíte nunca chamar o `apps/api` local.

As rotas de provedores e de navegação aceitam o token do operador obtido em
`apps/api`. A descrição de pasta é do `apps/api` (`service:api`), e o operador recebe
`403` nela:

```bash
curl -H "Authorization: Bearer $TOKEN" http://localhost:5037/connectors/providers
curl -H "Authorization: Bearer $TOKEN" http://localhost:5037/connectors/providers/google-drive/folders
curl -H "Authorization: Bearer $TOKEN" "http://localhost:5037/connectors/providers/google-drive/folders?parentId=<id da pasta>"
```

### apps/frontend

```bash
cd apps/frontend
npm install   # primeira vez
npm run dev
```

Abra `http://localhost:5173`. A aplicação redireciona para `/entrar`: entre com
o e-mail e a senha do primeiro Admin de desenvolvimento (`operador@buteco.local` /
`changeme`, ver "Primeiro Admin local e o fluxo do emissor").

- **O `apps/api` precisa estar de pé** em `http://localhost:5017`. O
  `vite.config.ts` faz proxy de `/auth`, `/connect` e `/.well-known` para ele, e o
  painel fala com o emissor pela própria origem, como em produção. O proxy não
  troca o `Origin`, que o `POST /auth/session` confere contra o
  `Identity:PanelBaseUrl` (`http://localhost:5173`).
- **Contexto seguro:** o login usa Web Locks e Web Crypto, que só existem em
  HTTPS ou em `localhost`. Aberto por outro endereço (o IP da máquina na rede, por
  exemplo), o `/entrar` mostra "O painel precisa ser aberto por HTTPS." e não
  envia.
- A sessão fica no `localStorage` (`buteco.sessao`), compartilhada entre as abas.
  "Sair" no rodapé da navegação encerra também a autorização no emissor.

O cadastro de base sincronizada chama `apps/connectors` direto do navegador, e só
quando o painel conhece o endereço dele: copie `apps/frontend/.env.example` para
`apps/frontend/.env`, que já traz `VITE_CONNECTORS_BASE_URL=http://localhost:5037`.
Sem a variável, a origem "Sincronizada" aparece indisponível e o resto do painel
funciona igual.

---

## Autenticação em desenvolvimento

O painel e os exemplos de `curl` entram pelo emissor do `apps/api`, com os
usuários locais (tabela `users`). O primeiro usuário vem do bootstrap
(abaixo). Os três apps aceitam só o access token do emissor (#182). O segredo de
cada serviço precisa ser igual no serviço e no `apps/api`; os
`appsettings.Development.json` já trazem os mesmos valores.

Default de desenvolvimento (`appsettings.Development.json`): e-mail
`operador@buteco.local`, senha `changeme`, que valem para o primeiro Admin.

Para gerar um `Auth:OperatorPasswordHash` novo, o hash inicial do primeiro
Admin (em produção, ou para trocar a senha de dev antes do primeiro login), use
o formato composto
`{iterations}.{saltBase64}.{hashBase64}`, PBKDF2-HMAC-SHA256. O hash é
gerado **offline**, nunca por código de produção:

```bash
python3 -c "
import hashlib, base64, secrets
password = 'sua-senha-aqui'
salt = secrets.token_bytes(16)
iterations = 100_000
h = hashlib.pbkdf2_hmac('sha256', password.encode(), salt, iterations, dklen=32)
print(f'{iterations}.{base64.b64encode(salt).decode()}.{base64.b64encode(h).decode()}')
"
```

Cole a saída em `Auth:OperatorPasswordHash` (variável de ambiente
`Auth__OperatorPasswordHash` em `apps/api`). Ele só é lido quando não há nenhum
usuário: depois do primeiro login, a senha está em Argon2id na tabela `users`.

### Primeiro Admin local e o fluxo do emissor

Com o banco sem nenhum usuário, o `apps/api` cria no aquecimento o usuário
`operador@buteco.local` (`Auth:BootstrapAdminEmail` do
`appsettings.Development.json`), com a senha de desenvolvimento (`changeme`). O
log traz `Primeiro Admin criado pelo bootstrap`.
O primeiro login refaz o hash em Argon2id, e o bootstrap não roda de novo
enquanto houver usuário. Para recomeçar, apague as linhas de `users`.

O painel faz esse fluxo pelo `/entrar`. Para chamar o `apps/api` por `curl`, o
mesmo fluxo, contra `http://localhost:5017`, termina com o access token em
`$TOKEN`. A verificação em 2 etapas é obrigatória (#220): a senha certa abre o
segundo passo, e só ele completa a sessão. O código sai do segredo pelo relógio
local, como num app autenticador:

```bash
# O código de 6 dígitos do passo atual (RFC 6238, HMAC-SHA1, 30 s)
codigo() { python3 -c "import base64,hmac,hashlib,struct,time,sys; k=base64.b32decode(sys.argv[1]); h=hmac.new(k,struct.pack('>Q',int(time.time())//30),hashlib.sha1).digest(); o=h[-1]&15; print('%06d'%((struct.unpack('>I',h[o:o+4])[0]&0x7fffffff)%1000000))" "$1"; }
J='Content-Type: application/json'; O='Origin: http://localhost:5173'

# PKCE: um verifier aleatório e o challenge S256 dele, em base64url
VERIFIER=$(openssl rand -base64 32 | tr '+/' '-_' | tr -d '=')
CHALLENGE=$(printf %s "$VERIFIER" | openssl dgst -sha256 -binary | openssl base64 | tr '+/' '-_' | tr -d '=')

# 1. Sessão do emissor: só JSON, e o Origin precisa ser o do issuer ou o do painel.
#    Responde 200 {"segundoPasso":"cadastro"} no primeiro login, e {"segundoPasso":"totp"} nos seguintes.
curl -s -c /tmp/buteco-cookie -X POST http://localhost:5017/auth/session -H "$J" -H "$O" \
     --data '{"email":"operador@buteco.local","senha":"changeme"}'

# 1a. Só no primeiro login ("cadastro"): o segredo, e a confirmação com um código dele, que
#     devolve os 10 códigos de recuperação uma vez e completa a sessão. Guarde o $SEGREDO.
SEGREDO=$(curl -s -b /tmp/buteco-cookie -c /tmp/buteco-cookie -X POST http://localhost:5017/auth/session/enrollment/setup \
     -H "$J" -H "$O" --data '{}' | jq -r .segredo)
curl -s -b /tmp/buteco-cookie -c /tmp/buteco-cookie -X POST http://localhost:5017/auth/session/enrollment/confirm \
     -H "$J" -H "$O" --data "{\"codigo\":\"$(codigo $SEGREDO)\"}" | jq .

# 1b. Nos logins seguintes ("totp"): o código do app, ou um de recuperação. O mesmo código não
#     serve duas vezes: espere o próximo passo de 30 s.
curl -s -o /dev/null -w '%{http_code}\n' -b /tmp/buteco-cookie -c /tmp/buteco-cookie \
     -X POST http://localhost:5017/auth/session/second-factor -H "$J" -H "$O" \
     --data "{\"codigo\":\"$(codigo $SEGREDO)\"}"                                   # 204

# 2. Authorize: 302 para http://localhost:5173/entrar/retorno?code=...
CODE=$(curl -s -o /dev/null -w '%{redirect_url}' -b /tmp/buteco-cookie \
  "http://localhost:5017/connect/authorize?client_id=buteco-painel&response_type=code&scope=openid%20offline_access%20buteco-api&redirect_uri=http://localhost:5173/entrar/retorno&code_challenge=$CHALLENGE&code_challenge_method=S256" \
  | sed -n 's/.*[?&]code=\([^&]*\).*/\1/p')

# 3. Troca do código
TOKEN=$(curl -s -X POST http://localhost:5017/connect/token -d grant_type=authorization_code \
     -d client_id=buteco-painel -d code="$CODE" \
     -d redirect_uri=http://localhost:5173/entrar/retorno -d code_verifier="$VERIFIER" | jq -r .access_token)
```

O access token vale 15 minutos; depois, repita os passos (o 1b no lugar do 1a).

O `redirect_uri` usa `Identity:PanelBaseUrl` (`http://localhost:5173`, o Vite).
Cinco senhas erradas seguidas pausam o e-mail por 5 minutos, e isso vale também
em desenvolvimento.

### Verificação em 2 etapas em desenvolvimento

A verificação é **obrigatória** para todo usuário, em desenvolvimento como em produção
(#220). No painel, o primeiro login de cada usuário abre o cadastro no próprio `/entrar`:
o QR (ou o segredo para digitar), o código do app e os 10 códigos de recuperação, e só
então a sessão. Os logins seguintes pedem o código do app ou um código de recuperação, no
mesmo campo. Por `curl`, os passos 1a e 1b do fluxo acima.

Em Minha conta (`/account`) ficam a situação e "Gerar novos códigos". Não há "Remover
verificação": quem troca de celular pede a outro usuário a redefinição, em Editar usuário.

> **Perdeu o segredo e os códigos de recuperação?** Peça a outro usuário a redefinição
> (`POST /users/{id}/two-factor/reset`). Sem outro usuário, use o comando de emergência,
> com o `apps/api` local:
>
> ```bash
> cd apps/api/src/Buteco.Api && dotnet run -- two-factor-reset --email operador@buteco.local
> ```
>
> Ele apaga a verificação, troca o carimbo de segurança e encerra as sessões, e o próximo
> login cadastra de novo ([deployment.md](deployment.md#verificação-em-2-etapas-obrigatória-e-o-comando-de-emergência-220)).
>
> **Perdeu a senha, sem outro Admin para gerar o link?** O comando irmão imprime o link de
> redefinição (só para Admin ativo), com a base do painel do `appsettings.Development.json`
> (`http://localhost:5173`):
>
> ```bash
> cd apps/api/src/Buteco.Api && dotnet run -- password-reset-link --email operador@buteco.local
> ```
>
> Com as duas perdas, rode primeiro o `two-factor-reset` e depois este ([deployment.md](deployment.md#comando-de-emergência-da-senha-password-reset-link-257)).

Um código errado conta no mesmo bloqueio de 5 falhas da senha, também no cadastro.

---

## Checklists de round-trip manual

Os dois checklists abaixo dependem de serviços externos reais, por isso são
manuais e não automatizados.

### Checklist de round-trip manual com WAHA

Depende de um WAHA real conectado a um WhatsApp de teste.

1. Suba o WAHA: `docker compose up -d waha` (ou `docker compose up -d` para
   tudo). Confirme com `curl -i http://localhost:3000/api/sessions`.
2. Cadastre o canal em `apps/inbox` (`POST /channels`, exemplo acima) e anote
   o `webhookUrl` retornado — formato
   `http://localhost:5027/webhooks/<channelId>`.
3. Configure a sessão no próprio WAHA, apontando o webhook para a URL do
   passo 2. Este passo é manual, não automatizado por `apps/inbox`:
   ```bash
   curl -X POST http://localhost:3000/api/sessions \
     -H "Content-Type: application/json" \
     -d '{"name":"default","config":{"webhooks":[{"url":"<webhookUrl do passo 2>","events":["message"]}]}}'
   ```
4. Escaneie o QR code (`GET /api/screenshot?session=default` no WAHA, ou a UI
   do próprio WAHA) com um WhatsApp de teste, até o status da sessão virar
   `WORKING`.
5. Envie uma mensagem de WhatsApp real para o número conectado. Confirme que
   uma `Session` e um `PendingDispatch` foram criados em `apps/inbox` e que,
   depois da janela de debounce, o agente responde no mesmo WhatsApp —
   round-trip completo: webhook → orquestrador → `apps/api` →
   `apps/workers` → push notification → `WahaOutboundMessageSender` →
   `POST /api/sendText`.

### Checklist de round-trip manual com Telegram

Depende de um bot Telegram real. Ao contrário do WAHA, o cadastro do canal já
configura o webhook automaticamente — não há passo manual de configuração de
sessão.

1. Crie um bot com o [@BotFather](https://t.me/BotFather) (`/newbot`) e anote
   o `BotToken` retornado.
2. Cadastre o canal em `apps/inbox`. A credencial é o JSON de
   `TelegramCredential` serializado como string, contendo apenas `BotToken` —
   `WebhookSecret` é preenchido pelo provisionamento, não informado pelo
   cliente:
   ```bash
   curl -X POST http://localhost:5027/channels \
     -H "Content-Type: application/json" \
     -H "Authorization: Bearer $TOKEN" \
     -d '{"channelType":"telegram","name":"Suporte Telegram","credential":"{\"BotToken\":\"<token do BotFather>\"}","agentId":"<id de um agente existente em apps/api>"}'
   ```
   Se o `BotToken` for inválido ou o Telegram estiver inalcançável, o cadastro
   inteiro falha com HTTP 502 — nenhum canal é persistido sem o webhook de
   fato registrado.
3. Confirme o registro do webhook consultando o Telegram diretamente:
   ```bash
   curl "https://api.telegram.org/bot<token do BotFather>/getWebhookInfo"
   ```
   O campo `url` deve bater com o `webhookUrl` retornado no passo 2. Em
   desenvolvimento (`http://localhost:5027/...`) o Telegram só alcança o
   processo se ele estiver exposto publicamente, por exemplo via túnel.
4. Envie uma mensagem para o bot. Confirme que uma `Session` e um
   `PendingDispatch` foram criados em `apps/inbox` e que, depois da janela de
   debounce, o agente responde no Telegram — round-trip completo: webhook →
   verificação de `secret_token` → orquestrador → `apps/api` →
   `apps/workers` → push notification → `TelegramOutboundMessageSender` →
   `POST .../sendMessage`.

---

## Rodar os testes

Os testes de integração de `apps/api`, `apps/workers`, `apps/inbox` e dos
três projetos cruzados em `tests/` sobem Postgres e RabbitMQ efêmeros via
Testcontainers. Eles **não** precisam do `docker compose up` acima rodando,
mas precisam de Docker ou Podman disponível — se você usa Podman, veja
[Testcontainers com Podman](#testcontainers-com-podman).

```bash
# libs/ProviderCatalog
dotnet test libs/ProviderCatalog.Tests

# libs/OutboundDestinations (#320)
dotnet test libs/OutboundDestinations.Tests

# apps/api
dotnet test apps/api/Api.sln

# apps/workers
dotnet test apps/workers/Workers.sln

# apps/inbox
dotnet test apps/inbox/Inbox.sln

# apps/connectors — sem contêiner; o Google é um HttpMessageHandler falso
dotnet test apps/connectors/Connectors.sln

# compatibilidade de schema entre apps/api e apps/workers
dotnet test tests/CrossAppTaskStoreCompatibility.Tests

# round-trip completo: apps/inbox (debounce + cliente A2A)
# -> apps/api -> apps/workers -> push notification
dotnet test tests/InboxOrchestratorRoundTrip.Tests

# ida e volta: apps/api valida a pasta no apps/connectors real (conector falso,
# sem Google); sobe só um Postgres
dotnet test tests/ApiConnectorsRoundTrip.Tests

# apps/frontend
cd apps/frontend
npm run lint
npm run format:check
npm run test
npm run build
```

### Paralelismo da suíte do `apps/api`

A suíte do `apps/api` roda com **no máximo 6 coleções do xUnit ao mesmo tempo**, e não com o
padrão (uma por thread de CPU, 12 na máquina de referência). O valor fica em
`apps/api/tests/Buteco.Api.Tests/xunit.runner.json` (`maxParallelThreads`), copiado para a
saída pelo `.csproj`, e vale para qualquer forma de rodar a suíte: o projeto, a solução, a IDE.

**O motivo é validade, não velocidade.** Quase toda classe dessa suíte sobe um Postgres
próprio. Com 12 coleções ao mesmo tempo, a VM do Podman e a CPU do Mac saturam, a CPU é
estrangulada, e um caso que mede prazo reprova (`FederatedProviderHangingTests`,
`IdentityKeyRotationTests`): a rodada sai **inconclusiva** e se repete inteira. Medido em
19–20/11/2026: com 12, 4 inconclusivas em 10 rodadas; com 6, 0 em 6, com tempo parecido
(485–509 s contra 483–599 s). A duração não melhora; o que melhora é a taxa de rodadas válidas.

**Calibrado numa máquina**: macOS com 12 núcleos e 16 GiB, VM do Podman (`applehv`) com 6 CPUs
e 6 GiB, `postgres` e `rabbitmq` do compose de pé, em 20/11/2026. **É provisório.** O gatilho
da recalibração, com os limites, fica num lugar só: o item "O paralelismo da suíte do
`apps/api` (6 coleções, #302) é calibração provisória", nos itens em aberto do
`02-HISTORICO_E_STATUS.md`.

**Ver o valor efetivo de uma execução.** O `xunit.runner.json` liga `diagnosticMessages`, e o
runner grava na partida do assembly a linha:

```
Starting:    Buteco.Api.Tests (parallel test collections = on [6 threads], …)
```

- **No `.trx`**, a linha fica gravada em **qualquer** verbosidade, no bloco de saída da execução.
  É o registro que vale. Com `--logger "trx;LogFileName=…"`, procure por `parallel test
  collections` no arquivo.
- **No console**, ela só aparece com `--logger "console;verbosity=normal"` (ou `detailed`). Na
  saída padrão do `dotnet test`, não aparece.
- Se um dia as mensagens de diagnóstico forem desligadas no arquivo, a linha volta por
  execução com `dotnet test … -- xUnit.DiagnosticMessages=true`.

**Para mudar o valor numa execução só**, a linha de comando vence o arquivo:
`dotnet test … -- xUnit.MaxParallelThreads=4` roda com `[4 threads]`. Use isso para medir,
nunca como forma normal de rodar.

**Toda baseline e todo fechamento** que rodarem a suíte do `apps/api` registram, por rodada, as
threads efetivas (da linha acima), o veredito (aprovada, reprovada válida ou inconclusiva), a
duração e o `CPU_Speed_Limit` mínimo e mediano, das amostras a cada 5 s. A mínima decide se
uma reprovação vale (regra assimétrica); a mediana é a que acompanha a duração: as rodadas
normais ficaram com mediana 55–67, e duas rodadas lentas, com 34 e 44. A série fica no
`02-HISTORICO_E_STATUS.md`, e a regra está na convenção 19 do `01-ARQUITETURA_E_CONVENCOES.md`.

**Rodada comparável numa série de fechamento** (a série alternada change/baseline que decide um
ganho de tempo): a definição é registrada no design da change **antes** da série e tem dois
critérios, os dois do início ao fim da rodada.

- **CPU:** por exemplo, `CPU_Speed_Limit` mínimo ≥ 60. Abaixo disso a rodada não conta para a
  faixa e se repete. A regra assimétrica continua valendo para o veredito: uma rodada aprovada
  com CPU baixa vale como resultado, mas não como duração.
- **Contêineres:** na janela da rodada, só os da própria suíte no `podman events`. A VM não pode
  ter outro compose de pé, nem de outro projeto.

Motivo, da série da F2 (`api-postgres-compartilhado`, #354, 08/12/2026):

- a c1 rodou com CPU mínima 30 e sobrepôs as faixas, e a série ficou inconclusiva;
- nas rodadas com CPU mínima 60 a 62, a diferença foi de −87,6 s;
- uma rodada da baseline saiu da faixa porque o `buteco-portal_web_1`, de outro projeto, subiu
  na mesma VM.

O `apps/workers` e os projetos de `tests/` continuam no padrão do xUnit: o paralelismo deles não
foi medido.

Nenhuma suíte tem caso ignorado (#384). A conferência contra o Google Drive real e a medição de tempo do prune de
tokens ficam fora da suíte, como roteiros: [Conferência no Drive real](#conferência-no-drive-real) e
[Medição de tempo do prune de tokens](#medição-de-tempo-do-prune-de-tokens).

Os três projetos em `tests/` são as únicas exceções ao isolamento entre apps,
e existem exatamente para verificar acordos que nenhum app sozinho consegue
verificar — ver [conventions.md](conventions.md).

### Teste novo: infraestrutura real, reuso de contêiner e dublê

A régua é a convenção 5 do `01-ARQUITETURA_E_CONVENCOES.md` (change `suites-dotnet-mais-leves`, #352). O que decide é
**a asserção**, e não se o caminho é "principal".

**1. A asserção depende do motor? Então Postgres e RabbitMQ reais.** A lista do que conta como "depende do motor" é
fechada e fica num lugar só: a convenção 5 do `01-ARQUITETURA_E_CONVENCOES.md`. Confira a classe contra ela, item por
item.

Se **um** caso da classe depende de um item da lista, a classe inteira fica com o motor de que essa asserção depende.
Infraestrutura que **nenhum** caso da classe usa pode sair, pela forma (a) do passo 3; por exemplo, o RabbitMQ que a
fixture sobe e nenhum caso acessa. A que algum caso usa, mesmo só como gatilho, fica numa classe A.

**2. Para baratear, o primeiro recurso é reusar o contêiner, não trocar por dublê.** É um servidor Postgres por assembly
de teste, com **banco próprio por classe**, copiado de um template migrado, nunca dividido com outra classe.

- **A fixture:** chega pelas fatias (F2 #354 no `apps/api`, F5 #355 no `apps/workers`, F3 #356 no `apps/inbox` e em
  `tests/`), num arquivo de `tests/Shared/` vinculado a cada projeto. O `tests/InboxOrchestratorRoundTrip` continua
  com os contêineres por classe (decisão do dono, #356).
- **No `apps/api` (desde a F2):** o arquivo é o `tests/Shared/SharedPostgresServer.cs`, e a instância do api é a
  `Support/ApiSharedPostgres.cs`, com a imagem e a migração do `AppDbContext`.
  - **Classe nova com `ApiFactoryFixture`** recebe o banco do template no servidor compartilhado, sem fazer nada.
  - **Com `MigratesOnInitialize = false`,** recebe o banco vazio.
  - **Teste de migration** entra na coleção `SharedMigrationCollection` e pede banco vazio com
    `CreateDatabaseAsync()`.
  - **Contêiner próprio** é exceção por tipo:
    - `OwnContainerApiFactoryFixture`, só para as `[MCP]` anteriores ao aviso da #340;
    - `QueryPlanPostgresFixture`, para o teste de tempo;
    - `MigrationPostgresCollection`, para as 2 `[MCP]` de migration.
  - **Espera por bloqueio:** os guardas que esperam um bloqueio consultam pelo `Support/LockWaits.cs`, filtrado pelo
    próprio banco.
  - **`max_connections`:** é o padrão da imagem (100), pelo pico medido de 9 conexões.
- **No `apps/workers` (desde a F5):** o mesmo arquivo, vinculado, e a instância do workers é a
  `Support/WorkerSharedPostgres.cs`, com a imagem e a migração do `AppDbContext` do próprio workers (as migrations
  espelho, sem depender das do api).
  - **Classe nova com `WorkerPostgresFixture`** recebe o banco do template; **com `WorkerInfrastructureFixture`**,
    o banco do template e um RabbitMQ próprio, que continua um contêiner por classe. A forma
    `fixture.Postgres.GetConnectionString()` não muda (`Support/ClassDatabase.cs`).
  - **Não há contêiner próprio nem banco vazio** no workers: as 29 classes com contêiner usam o template.
  - **Lock de contexto:** os guardas que contam ou derrubam o lock consultivo da conversa passam pelo
    `Support/ContextAdvisoryLocks.cs`, filtrado pelo próprio banco.
  - **`max_connections`:** é o padrão da imagem (100), pelo pico medido de 18 conexões, na largada.
- **No `apps/inbox` (desde a F3, `openspec/changes/archive/2026-12-15-inbox-tests-postgres-compartilhado/`):** o mesmo arquivo, vinculado, e a instância do inbox é a
  `Support/InboxSharedPostgres.cs`, com a imagem `postgres:18` e a migração do `AppDbContext` do inbox.
  - **As quatro fixtures** (`InboxFactoryFixture`, `OrchestrationFactoryFixture`, `ReconciliationFactoryFixture` e
    `PostgresOnlyFixture`) recebem o banco do template e descartam o host antes do banco. A forma
    `fixture.Postgres.GetConnectionString()` não muda (`Support/ClassDatabase.cs`).
  - **Não há contêiner próprio nem banco vazio** no inbox.
  - **`max_connections`:** é o padrão da imagem (100), pelo pico medido de 21 conexões.
- **Em `tests/CrossAppTaskStoreCompatibility` e `tests/ApiConnectorsRoundTrip` (desde a F3):** o mesmo arquivo,
  vinculado, com `pgvector/pgvector:pg18`. As classes são `[vazio]`: recebem **banco vazio**, por teste no CrossApp e
  por classe no ApiConnectors, e as migrations reais do api correm do zero. O `Support/EmptyDatabase` de cada projeto
  tem a mesma superfície do contêiner (`StartAsync`, `GetConnectionString()`, `DisposeAsync`), e o template de cada
  um é inalcançável: o delegado de migração lança. Picos medidos de 7 e 11 conexões, com o padrão da imagem.
- **Servidor órfão (#370):** cada servidor sobe com o rótulo do processo dono (PID, instante de início e máquina), e cada
  processo, antes de subir o próprio, remove os servidores cujo dono não existe mais, com tolerância de ±1 s no
  instante. Servidor com dono vivo ou sem os rótulos do dono fica. A linha
  `[buteco.tests.shared-postgres] limpeza de órfãos: …` vai ao stderr do testhost (visível com
  `--logger "console;verbosity=normal"`) e, com `BUTECO_TESTES_PG_DIAGNOSTICO=<arquivo>`, a esse arquivo, junto com o
  começo e o fim do descarte no `ProcessExit`. O cliente Docker é o `Docker.DotNet.Enhanced`, declarado
  em cada projeto que vincula o arquivo, na versão que o Testcontainers resolve: sobem juntos.
- **No servidor compartilhado:**
  - nenhum teste altera o servidor (roles, configuração, extensão fora do template, `template1`);
  - quem lê ou age sobre o servidor (`pg_locks`, `pg_stat_activity`, `pg_terminate_backend`) filtra pelo próprio banco;
  - no fim da classe, o host é descartado e o banco é apagado com `DROP DATABASE … WITH (FORCE)`, que encerra as
    sessões do pool que o `UseVector()` mantém no processo (o descarte do host e o `ClearPool` não as fecham); a
    garantia contra conexão acumulada é o pico medido de conexões, refeito quando a fixture mudar.
- **Exceções ao template** (marcadas `[vazio]` no inventário): o teste de migration, o que afirma o estado antes de
  migrar e o de acordo entre apps que migra do zero recebem **banco vazio**, nunca o template. Um teste de migration
  que recebesse o template poderia ficar verde testando outro caminho.
- **Teste que afirma tempo de execução no Postgres** fica num contêiner só dele. Teste que afirma só a forma do plano,
  como a `IdentityTokenPruneQueryPlanTests` desde a #384, não afirma tempo e usa o servidor compartilhado.
- **Classe de concorrência cuja fixture muda** (marcada `[conc]`): é provada contra o defeito com a fixture nova.

**3. Dublê só onde a asserção não usa a infraestrutura**, e só numa destas três formas:

- **(a) Broker não usado ou só gatilho:** a classe que não usa o RabbitMQ deixa de subi-lo. A que só o usa como gatilho
  chama a entrada pública que o consumidor chamaria, ou um publisher em memória atrás de uma porta **que já existe em
  produção**. O caminho do consumidor continua guardado por uma classe com broker real.
- **(b) EF Core InMemory:** **só** para entidade sem nenhum item da lista do passo 1 e para fluxo sem `ExecuteUpdate`,
  `ExecuteDelete`, SQL cru ou transação explícita. A change que acrescentar a uma entidade qualquer item da lista move
  os testes InMemory dessa entidade para o motor real na mesma change.
- **(c) Nenhuma infraestrutura:** quando a lógica é pura e só estava num host por conveniência.

**Porta de produção criada só para o teste não é forma aceita.** Se o dublê só cabe com uma interface nova no código de
produção, o teste fica com o motor real (convenção 2).

**4. Toda troca de infraestrutura é guarda novo** (convenção 15). Reintroduza o defeito que a asserção protege e veja a
classe reprovar com a infraestrutura nova. Só então a troca fica. Os casos mantêm os nomes, e todo par "com item"/"sem
item" continua com os dois lados.

**Onde está o inventário:** a categoria de cada classe com contêiner (A motor real, B armazenamento, C transporte, D
lógica pura), a asserção que decide, as marcas `[vazio]`, `[conc]` e `[MCP]` e o destino por fatia ficam em
[inventario-testes.md](inventario-testes.md). A classe nova com contêiner entra lá, na categoria da asserção dela, na
change que a cria.

### Rodadas intermediárias: a seleção pelo diff

Durante uma change, entre a baseline e o fechamento, não é preciso rodar todas as suítes a
cada rodada. O `scripts/selecionar-testes.py` calcula, a partir do diff da branch contra o
`origin/main` (com o que ainda não foi commitado e os arquivos novos), **o que rodar e por quê**:

```bash
python3 scripts/selecionar-testes.py            # o plano: os caminhos, a regra de cada um, os passos
python3 scripts/selecionar-testes.py --passos   # uma linha por passo: id, diretório, comando
python3 scripts/selecionar-testes.py --base <ref>
echo apps/inbox/src/Buteco.Inbox/Program.cs | python3 scripts/selecionar-testes.py --caminhos -
```

**O script só planeja.** Ele não roda suíte nem compila, e não faz `fetch`: o plano imprime o
SHA da base contra a qual foi calculado. Rode os passos **um por vez**, na ordem do plano, cada
comando no diretório indicado. Duas suítes .NET com Testcontainers ao mesmo tempo estouram a
VM do Podman.

**A baseline e o fechamento continuam completos** (convenção 19 do
`01-ARQUITETURA_E_CONVENCOES.md`), e a suíte de cada app afetado continua obrigatória antes do
PR ([CONTRIBUTING](../CONTRIBUTING.md#1-testes-dos-apps-afetados)). O que a seleção não rodou, o
fechamento roda.

**Em todo plano** entram o `check-docs.py` e os testes do próprio script
(`python3 -B -m unittest discover -s scripts/tests`, ~2 s). Os testes do script reprovam quando
aparece projeto de teste que nenhuma regra alcança, ou teste que lê arquivo de fora do próprio
projeto sem regra para isso. Essas duas coisas mudam em `apps/` e em `tests/`, não em `scripts/`.

**As regras.** Cada caminho cai na primeira linha que casa. Os acréscimos valem além dela.

| Caminho tocado | O que roda |
|---|---|
| `docs/`, `openspec/`, `.github/`, `.claude/`, `.gitignore` e `.md` da raiz, `LICENSE`, `NOTICE` | nada além dos dois de sempre |
| `apps/{api,workers,inbox,connectors}/**` | a suíte inteira do app e os projetos de teste que dependem dele, pelo grafo de `ProjectReference` e `Compile Include` lido dos `.csproj` na hora |
| `tests/<P>/**` (fora `tests/Shared`) | o projeto `P` |
| `apps/frontend/deploy/**` | os testes `Nginx*` do api, do inbox e do connectors (filtrados) e o `nginxHeaders.test.ts` |
| `apps/frontend/src/auth/**`, `src/app/**`, `src/theme.ts`, arquivo apagado de `src/` | `tsc -b`, lint e o Vitest inteiro |
| `apps/frontend/src/**` (o resto) | `tsc -b`, lint, `vitest related --run <arquivos>` e as varreduras de `src/` |
| `apps/frontend/**` (o resto: `package.json`, configuração, `index.html`) | `tsc -b`, lint e o Vitest inteiro |
| `scripts/**` | nada além dos dois de sempre |
| `tests/Shared/SharedPostgresServer.cs` | a suíte inteira de cada projeto que o vincula por `Compile Include` (o api, o workers, o inbox, o `CrossAppTaskStoreCompatibility` e o `ApiConnectorsRoundTrip`), e nenhuma outra (F2, #354; F5, #355; F3, #356) |
| `tests/Shared/RawHttpServer.cs` | a suíte inteira de cada projeto que o vincula por `Compile Include` (o worker, o api e o `CrossAppTaskStoreCompatibility`), e nenhuma outra (#346) |
| **qualquer outro** (`Directory.*.props`, `global.json`, `libs/`, o resto de `tests/Shared/`, app novo, `deploy/`, compose) | **tudo** |
| acréscimo: qualquer `*.csproj`, e `apps/frontend/package.json` | o `ProductVersionCoherenceTests` do api (filtrado) |
| acréscimo: `features/mcp-servers/types/mcpServer.ts` e `features/mcp-servers/components/ConnectionTestResultAlert.tsx` do frontend | o `McpFailureReasonWireAgreementTests` do api (filtrado), que compara os motivos do teste de conexão das duas pontas |
| acréscimo: `apps/api/src/Buteco.Api/appsettings.Development.json` | o `HttpToolRegistrationTests` do worker (filtrado), que confere que a chave de desenvolvimento das Ferramentas do worker é a do api (#345) |
| acréscimo: `features/http-tools/types/httpTool.ts` e `features/http-tools/components/TokenTestResultAlert.tsx` do frontend | o `HttpToolFailureReasonWireAgreementTests` do api (filtrado), que compara os motivos do teste de token da Ferramenta das duas pontas (#347) |

**Por que os artefatos de outra pilha têm regra própria.** O `nginx.conf` do frontend é
conferido por testes .NET de três apps (`tests/Shared/NginxRouting.cs`). A versão do produto,
no `package.json` do frontend e em todo `.csproj`, é conferida por um teste do api. Nenhum dos
dois aparece pelo app tocado. **As varreduras** são os testes do frontend que leem `src/`
inteiro por `readdirSync` (notificação vermelha fora do `notifyFailure`, tom fixo de superfície,
`PasswordInput` direto). O `related` não os alcança, porque eles não importam o que varrem.

**Limites.** O `related` segue imports: contrato copiado à mão entre api e frontend (um código
de erro que o painel lê, por exemplo) não aparece do lado do frontend. É por isso que o
fechamento é completo.

A expectativa das regras está escrita à parte, em `scripts/tests/selecao-esperada.md`. Ao mudar
uma regra, mude a tabela primeiro.

---

## Medição de suítes

Os roteiros de `scripts/medicao/` medem suítes, provam guardas pela convenção 15 e comparam rodadas. Foram versionados
na #383. O que cada um faz e a regra do veredito estão no [`scripts/medicao/README.md`](../scripts/medicao/README.md).
Aqui ficam o que eles exigem da máquina e como rodar.

**Pré-requisitos:**

- **Podman com a VM de pé.** O `suite.sh` monta o `DOCKER_HOST` a partir do `podman machine inspect`, como na seção
  [Testcontainers com Podman](#testcontainers-com-podman).
- **O `npm ci` feito em `apps/frontend`**, antes do passo `frontend`. O roteiro não instala nada: sem o `node_modules`,
  ele sai com erro.
- **A VM vazia na largada** (`podman ps -a`). O `rodada.sh` não larga com contêiner de outro dono. Derrube o compose
  de desenvolvimento antes de medir.
- **Uma suíte de cada vez.** O lock garante isso entre roteiros. Não rode build nem outra suíte à mão ao mesmo tempo.

**Fixos em todo passo, por motivo do projeto:**

- `TZ=America/Sao_Paulo`: sem ela, o `apps/api` reprova no boot com o fuso `Brazil/East`.
- `DOTNET_SYSTEM_NET_DISABLEIPV6=1`: o restore do NuGet por IPv6 não conecta nesta rede.
- `TESTCONTAINERS_RYUK_DISABLED=true`: o Ryuk tenta montar o socket do host, e o Podman no macOS recusa (seção
  [Testcontainers com Podman](#testcontainers-com-podman)). A limpeza fica com cada fixture.

**Exemplos** (`$WT` é o worktree medido, `$O` a saída):

```bash
# uma rodada: build e suíte do inbox, com a VM registrada antes e depois
scripts/medicao/rodada.sh $WT $O/r1 build-inbox inbox

# a rodada completa da F4d (#389): ignorado também reprova
scripts/medicao/rodada.sh --ignorado-reprova $WT $O/f4d build-api api frontend scripts

# uma série alternada change/baseline, com o critério registrado antes da primeira rodada
scripts/medicao/serie.py --change $WT_C --baseline $WT_B --base $(git rev-parse --short origin/main) \
  --suites inbox,rt-crossapp --saida $O/serie --cpu-min 60 --minimo 3 \
  --conteineres c=postgres:18:1 --conteineres b=postgres:18:1

# um guarda da tabela da change, um defeito por vez
scripts/medicao/guarda.py openspec/changes/<change>/rascunhos/guardas.json d1 $WT $O/guardas

# a comparação por nome entre a baseline e o fechamento: dois .trx, ou dois JUnit do frontend
scripts/medicao/compare-trx.py $O/baseline/api.trx $O/fechamento/api.trx
scripts/medicao/compare-trx.py $O/baseline/frontend.junit.xml $O/fechamento/frontend.junit.xml

# o levantamento de ignorados (sai com 1 quando acha)
scripts/medicao/ignorados.sh
```

**Códigos de saída** do `suite.sh` e do `rodada.sh`, o mais grave dos passos (a tabela completa, com a dos outros
roteiros, está no README):

| Código | Significado |
|---|---|
| 0 | todo passo aprovado |
| 6 | `REPROVADA (válida)`: caso reprovado com CPU 100 |
| 7 | reprovada pelo `--ignorado-reprova` |
| 8 | `INCONCLUSIVA` |
| 9 | `VAZIA`: nenhum caso executado |
| 10 | build que falhou |
| 11 | VM não respondeu: uma chamada à VM estourou o prazo (`MEDICAO_PRAZO_VM`, 30 s) ou saiu com erro |
| 12 | `LIMITE ESTOURADO`: a suíte foi morta pelo limite de `scripts/medicao/limites-suite.txt` |
| 2 | argumento inválido |
| 3 | VM com contêiner de outro dono (`rodada.sh`) |
| 75 | lock ocupado (`suite.sh`; o `rodada.sh` espera) |

A precedência entre passos é 6, 7, 12, 9, 10, 11, 8. Dentro do passo, a reprovação também vence o ignorado: com caso
reprovado, o passo sai com 6 ou 8, e o 7 fica para o passo em que o ignorado é o único motivo. Com uma chamada à VM em
11 no passo, 6, 7, 9, 10 e 12 prevalecem, e só 0 e 8 viram 11. Com 11 ou 12, a rodada não segue para o passo
seguinte, e a série e o guarda param com o mesmo código. O prazo, o limite e as variáveis de teste estão no README,
em "Prazo da VM e limite da suíte".

**O que é do Mac:**

- **A CPU** vem do `pmset -g therm` (`CPU_Speed_Limit`). O `suite.sh` espera 100 antes de largar.
- **O load** vem do `sysctl -n vm.loadavg`. O roteiro espera o de 1 e o de 5 minutos abaixo de 8 (`LOAD_MAX`).
- **O lock** é o `zsystem flock` do zsh, em `${XDG_CACHE_HOME:-$HOME/.cache}/buteco-agents/suites.lock`.
- **O relógio da VM** é acertado pelo `podman machine ssh` antes de cada passo, porque ele atrasa. O `free -m` da VM
  também vem por ele.

**Fora do Mac:**

- Sem `pmset`, a CPU é registrada como `n/d`, e a espera por CPU é pulada.
- O load vem do `/proc/loadavg`.
- Uma reprovação sem medida de CPU é `INCONCLUSIVA`, nunca `REPROVADA (válida)`.
- As séries e os guardas das changes continuam sendo rodados no Mac, onde a regra assimétrica tem a CPU para decidir.

### Medição de tempo do prune de tokens

A `IdentityTokenPruneQueryPlanTests` (`apps/api`) afirma só a **forma** do plano das quatro consultas do prune e da
revogação de tokens: os índices esperados e nenhum `Seq Scan` além dos dois aceitos (#384). Ela sempre imprime o SQL, a
forma e o `Execution Time` de cada consulta. A quantidade de linhas da suíte é a menor que mantém a forma de 150.000
tokens. A variável `BUTECO_PLANO_TOKENS` troca só a carga (as autorizações ficam em 1% dos tokens). Ela não liga nem
desliga caso e não muda asserção.

Para medir o tempo com a carga da decisão original (D6 da #209, 150.000 tokens):

```bash
BUTECO_PLANO_TOKENS=150000 FILTRO='FullyQualifiedName~IdentityTokenPruneQueryPlanTests' \
  scripts/medicao/suite.sh $WT $O build-api filt-api
```

- **Os tempos** estão no `StdOut` do `$O/filt-api.trx`, numa linha `Execution Time:` por consulta.
- **Só vale com CPU 100 do início ao fim**, pelo `$O/filt-api-estado.txt`, e sem outra suíte na máquina. O lock
  garante a segunda condição.
- **A referência** é a rodada válida da #209: 36 / 3,6 / 3,5 / 43 ms (prune de tokens, prune de autorizações,
  revogação por autorização, revogação por subject). Acima de 100 ms em qualquer uma, a decisão de índice volta ao
  dono, como na D6 da #209.

### Conferência no Drive real

O caminho do conector Google é coberto sem rede pela `GoogleDriveContentSourceCompositionTests` (o content source
composto pelo registro do host) e pela `GoogleDriveFolderContentSourceTests`. A conferência contra o Drive real fica
fora da suíte (#384). Ela usa as variáveis do antigo teste manual e imprime a mesma saída: nomes, códigos, tamanhos e
MD5, **nunca o conteúdo nem a chave**.

- **`GoogleDrive__ServiceAccountKeyBase64`:** a chave da service account em base64, como em
  [apps/connectors](#appsconnectors). Monte-a no próprio comando, sem gravar nem imprimir o valor.
- **`CONNECTORS_MANUAL_FOLDER_ID`:** o id de uma pasta compartilhada com o `client_email` da conta como Leitor.

O programa abaixo é descartável. Grave-o **fora do repositório** (por exemplo `/tmp/drive-real/drive-real.cs`) e
troque `<repo>` pelo caminho absoluto do clone. Ele usa o `AddGoogleDriveConnector` do `apps/connectors` pela
referência de projeto do `dotnet run` de arquivo único:

```csharp
#:project <repo>/apps/connectors/src/Buteco.Connectors/Buteco.Connectors.csproj
using System.Security.Cryptography;
using System.Text;
using Buteco.Connectors.Connectors;
using Buteco.Connectors.Connectors.GoogleDrive;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
var services = new ServiceCollection()
    .AddLogging(logging => logging.SetMinimumLevel(LogLevel.Warning))
    .AddSingleton(TimeProvider.System);
services.AddGoogleDriveConnector(configuration);
await using var provider = services.BuildServiceProvider();
var source = provider.GetRequiredKeyedService<IFolderContentSource>(GoogleDriveRegistrationExtensions.ProviderKey);

var listing = await source.ListRootAsync(Environment.GetEnvironmentVariable("CONNECTORS_MANUAL_FOLDER_ID")!, CancellationToken.None);
foreach (var file in listing.Files)
    Console.WriteLine($"suportado: {file.Name} | {file.MimeType} | versão {file.ExternalVersion}");
foreach (var ignored in listing.Ignored)
    Console.WriteLine($"ignorado: {ignored.Name} | {ignored.Code} | {ignored.Detail}");
foreach (var file in listing.Files)
{
    var started = System.Diagnostics.Stopwatch.StartNew();
    try
    {
        var bytes = Encoding.UTF8.GetBytes(await source.GetMarkdownAsync(file, CancellationToken.None));
        var md5 = Convert.ToHexString(MD5.HashData(bytes)).ToLowerInvariant();
        var image = Encoding.UTF8.GetString(bytes).Contains("data:image", StringComparison.Ordinal);
        Console.WriteLine($"markdown: {file.Name} | {bytes.Length} B | md5 {md5} | data:image presente: {image} | {started.Elapsed.TotalSeconds:F1} s");
    }
    catch (ConnectorFailure failure)
    {
        Console.WriteLine($"markdown: {file.Name} | falhou com {failure.Code} | {started.Elapsed.TotalSeconds:F1} s");
    }
}
```

```bash
GoogleDrive__ServiceAccountKeyBase64="$(base64 -i caminho/da/chave.json | tr -d '\n')" \
CONNECTORS_MANUAL_FOLDER_ID=<id da pasta> \
  dotnet run /tmp/drive-real/drive-real.cs
```

- **Uma linha por item:** `suportado: nome | mimeType | versão`, `ignorado: nome | código | detalhe` e
  `markdown: nome | bytes | md5 | data:image presente | segundos`, ou `falhou com <código>`.
- **Por que programa e não a sincronização real:** a listagem da raiz e a entrega do markdown não têm rota no
  `apps/connectors`. A sincronização exigiria o `apps/api`, uma base cadastrada e a leitura dos documentos pela API,
  e não daria essa saída. O programa é o menor código fora do repositório que dá a mesma saída.

---

## Construir as imagens Docker

Cada app tem um `Dockerfile` na própria pasta, mas o **build context é sempre
a raiz do monorepo**. Isso é necessário porque `Directory.Build.props`,
`Directory.Packages.props`, `global.json`, `libs/ProviderCatalog` e
`libs/OutboundDestinations` vivem fora
da pasta de cada app. Rode os comandos a partir da raiz:

```bash
# apps/api
docker build -f apps/api/Dockerfile -t buteco-api .

# apps/inbox
docker build -f apps/inbox/Dockerfile -t buteco-inbox .

# apps/workers
docker build -f apps/workers/Dockerfile -t buteco-workers .

# apps/connectors
docker build -f apps/connectors/Dockerfile -t buteco-connectors .

# apps/frontend
docker build -f apps/frontend/Dockerfile \
  --build-arg VITE_API_BASE_URL= \
  --build-arg VITE_INBOX_BASE_URL= \
  -t buteco-frontend .

# migration bundle — apps/api e apps/inbox, nunca apps/workers
docker build -f deploy/migrate/Dockerfile -t buteco-migrate .
```

`VITE_API_BASE_URL` e `VITE_INBOX_BASE_URL` são **build-time** (embutidas no
bundle) e **obrigatórias**: o build do frontend falha se não forem passadas,
mesmo que vazias. Vazio (`""`) significa caminho relativo, para quando o
nginx do stack serve o SPA e faz proxy para `apps/api` e `apps/inbox` no
mesmo domínio.

`VITE_CONNECTORS_BASE_URL` é a exceção: **opcional**, e o build da imagem passa
sem ela. Ausente, o painel publica a origem "Sincronizada" indisponível; o
`Dockerfile` declara o `ARG` sem a checagem de presença dos outros dois e sem
`ENV`, porque `ENV` com o argumento ausente gravaria `""`, que é caminho
relativo ([configuration.md](configuration.md#vite_connectors_base_url-opcional)).

Todas as imagens finais usam a variante **default** das imagens
`mcr.microsoft.com/dotnet/*`, nunca a `-alpine`. A `-alpine` não traz a tz
database nem o ICU por padrão, o que quebra a checagem de fuso horário de
`apps/workers` e a formatação de data em pt-BR — verificado empiricamente.

Para subir o stack completo em um servidor, ver
[deployment.md](deployment.md).
