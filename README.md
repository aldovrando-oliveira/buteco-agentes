# Buteco Agents

A self-hosted platform for building, configuring and operating AI agents that
talk to real people on real messaging channels.

You register an agent, give it instructions and a model, connect it to
external tools over [MCP](https://modelcontextprotocol.io/) or plain REST APIs,
let it delegate to other agents, and attach it to a WhatsApp or Telegram inbox. Every agent is
also a first-class [A2A](https://a2a-protocol.org/latest/) endpoint, so other
systems can discover and invoke it over an open protocol instead of a
proprietary API.

> **Status: [v1.2.0](https://github.com/aldovrando-oliveira/buteco-agentes/releases/tag/v1.2.0).**
> The latest release, with a single version across all components. See the [changelog](CHANGELOG.md) for what is built and
> [open items](#project-status) for what is not.

> **Language note.** This README, the license and the security policy are in
> English. The technical documentation in [`docs/`](docs/README.md) and the
> [contribution guide](CONTRIBUTING.md) are in Portuguese, the working
> language of the project.

---

## Why it exists

Most agent platforms make you choose between a hosted product you cannot
inspect and a framework you have to assemble yourself. This one is a running
system you own: a handful of small services, a Postgres database, a message broker,
and a web panel — deployable on a single VM with `docker compose`.

The design commitment that shapes everything else: **an agent is reachable
over an open protocol, not just through this platform's own UI.** Every agent
publishes an A2A agent card, accepts `SendMessage`/`GetTask`, and can push
results back over webhooks.

---

## How it works

```
   messaging channel        apps/inbox            apps/api          apps/workers
  (WhatsApp / Telegram)
         │                      │                     │                   │
         │  webhook             │                     │                   │
         ├─────────────────────▶│                     │                   │
         │                      │ debounce per        │                   │
         │                      │ session             │                   │
         │                      │  SendMessage (A2A)  │                   │
         │                      ├────────────────────▶│                   │
         │                      │                     │  job (RabbitMQ)   │
         │                      │                     ├──────────────────▶│
         │                      │                     │                   │ calls the LLM
         │                      │                     │                   │ resolves MCP tools
         │                      │                     │                   │ delegates
         │                      │  push notification  │                   │
         │                      │◀────────────────────────────────────────┤
         │  reply               │                     │                   │
         │◀─────────────────────┤                     │                   │
```

| App | Role | Stack |
|---|---|---|
| **`apps/api`** | Agent catalog, MCP catalog, REST tool catalog, delegation, knowledge bases, insights, A2A endpoint and agent card, external applications, and the OpenID Connect issuer with users, roles and Google sign-in. Never calls the LLM — it persists the task and publishes a job | .NET 10, ASP.NET Core Minimal API, EF Core, OpenIddict, RabbitMQ publisher |
| **`apps/workers`** | Executes tasks: calls the LLM, resolves MCP and REST tools, runs delegation, fires push notifications | .NET 10 Worker Service, `Microsoft.Agents.AI` |
| **`apps/inbox`** | Inbound channel catalog, contact/session CRM, message history, debounce orchestrator, channel adapters | .NET 10 Minimal API, own isolated database |
| **`apps/connectors`** | File-provider connectors for knowledge bases: folder browsing, folder description, root listing and markdown per file. Today, Google Drive through a service account. Part of the server stack, behind the panel's nginx | .NET 10 Minimal API, no database, plain REST calls to the provider |
| **`apps/frontend`** | Operations panel for agents, MCP, REST tools, delegation, channels, sessions and conversation history, knowledge bases, insights, external applications, users, identity and the user's own account | React 19, TypeScript, Vite, Mantine |

The five apps never reference each other's code. Anything crossing an app
boundary goes over authenticated HTTP. See
[architecture](docs/architecture.md) for the reasoning.

---

## Features

- **Agent catalog** — instructions, description, skills, per-agent LLM
  provider and model, activate/deactivate. Each conversation hands the agent
  the current date, time and channel.
- **Multiple LLM providers** — OpenAI, Anthropic (Claude) and Google (Gemini);
  a provider appears only when its credential is configured.
- **A2A protocol** — `SendMessage`, `GetTask`, per-agent agent card at
  `/.well-known/agent-card.json`, and push notifications over webhooks.
- **External applications** — other systems call agents over A2A with a
  credential issued by Buteco, granted agent by agent and per operation.
- **MCP tools** — server catalog with encrypted credentials (no
  authentication, bearer token, a token in a custom header, or OAuth 2.0 client
  credentials), a connection test, per-binding tool selection, and real tool
  calls during execution.
- **REST tools** — REST APIs registered as agent functions: each endpoint
  becomes a function with its parameters and body schema, the same
  authentication options as MCP, a preview of exactly what the model sees, a
  live test, and per-function binding to agents.
- **Agent-to-agent delegation** — one-directional links with depth control,
  cycle detection, and a diagnosis for delegations that do not complete.
- **Messaging channels** — WhatsApp (via [WAHA](https://waha.devlike.pro/))
  and Telegram, behind a plugin contract that new adapters implement.
- **Conversation memory** — sessions persisted by context, with incremental
  summarization as conversations grow.
- **Knowledge bases** — manual bases, and bases synced from a Google Drive
  folder through `apps/connectors`. Documents go through markdown extraction
  and are chunked and embedded into a vector index in the background, with a
  history of the changes to each document. On manual bases, operators manage
  documents from the panel: upload or write them, update and delete them; on
  synced bases, the folder is the source. On both, operators watch each
  document move through indexing and retry one whose indexing failed. The
  base catalog shows, per base, how many documents it holds and how many are
  indexed, in progress or failed, and can filter down to the bases that have a
  failure. A diagnostics tab on each base reports the provenance actually
  recorded in the index — embedding provider, model and vector dimension, with
  the fragment count behind each — read from the index itself rather than from
  configuration, and names the corrupt state where more than one combination is
  present. At execution time each linked, active base becomes a search tool the
  agent can call; results carry the distance, and the agent decides what is
  relevant.
- **Insights** — token usage, tasks, failures and refusals, system-wide and
  per agent, as daily series over a chosen period. Delegation is shown from
  both sides, and measurement gaps are always flagged rather than shown as
  zero.
- **Access** — Buteco is its own OpenID Connect issuer, with automatic
  signing-key rotation. Users sign in with email and password; two-step
  verification is mandatory for everyone, with recovery codes. Access is by
  invitation link only, and an Admin generates password-reset links. Three
  roles: Admin, Operator and Reader. Users can also sign in with Google, accept
  an invitation with it, and connect or disconnect their Google account; the
  Buteco two-step code is still required to sign in.
- **Operations panel** — a web UI for all of the above, with an inventory of
  the catalogs, search, filters, and light and dark themes.

---

## Quickstart

Requires .NET SDK 10, Node.js 20+, and Docker or Podman.

```bash
# 1. infrastructure (Postgres, RabbitMQ, WAHA)
cp .env.example .env
docker compose up -d

# 2. database schemas
(cd apps/api/src/Buteco.Api     && dotnet ef database update)
(cd apps/inbox/src/Buteco.Inbox && dotnet ef database update)

# 3. run the services, each in its own terminal
dotnet run --project apps/api/src/Buteco.Api          # http://localhost:5017
dotnet run --project apps/workers/src/Buteco.Workers
dotnet run --project apps/inbox/src/Buteco.Inbox      # http://localhost:5027
dotnet run --project apps/connectors/src/Buteco.Connectors   # http://localhost:5037 (optional)

# 4. the panel
cd apps/frontend && npm install && npm run dev        # http://localhost:5173
```

Sign in with the first development Admin, `operador@buteco.local` /
`changeme`; the first sign-in asks you to set up two-step verification.

`apps/workers` requires the `TZ` environment variable set to a canonical IANA
name — it refuses to start otherwise. Using Podman? Read the
[Testcontainers notes](docs/development.md#testcontainers-com-podman) before
running the test suites; the most common failure looks like broken code and is
not.

Full setup, per-app details and troubleshooting:
[`docs/development.md`](docs/development.md).

---

## Documentation

| Document | For |
|---|---|
| [Development](docs/development.md) | Running everything locally, testing, building images |
| [Configuration](docs/configuration.md) | Every environment variable, per process |
| [Architecture](docs/architecture.md) | The five apps, domain model, business rules |
| [Conventions](docs/conventions.md) | House style and the assumptions behind it |
| [A2A integration](docs/a2a-integration.md) | Calling an agent from an external client |
| [Deployment](docs/deployment.md) | Running the stack on a server |
| [Contributing](CONTRIBUTING.md) | The spec-driven workflow, commits, pull requests |
| [Changelog](CHANGELOG.md) | What has been built so far |

Index: [`docs/README.md`](docs/README.md).

Two files in the repository root — `01-ARQUITETURA_E_CONVENCOES.md` and
`02-HISTORICO_E_STATUS.md` — are the maintainer's working notes, in
Portuguese: decision memory, per-change history and open items. They are the
source `docs/` is written from, not project documentation themselves.

---

## Project status

Everything listed under [Features](#features) is implemented and running.
Known gaps, tracked deliberately:

- **No continuous integration.** There is no `.github/workflows/`; tests and
  the documentation integrity check run locally. See
  [CONTRIBUTING.md](CONTRIBUTING.md).
- **WAHA webhooks are not authenticated.** An explicitly classified risk,
  accepted before any deployment served real traffic and now under
  reassessment — Telegram webhooks are verified. See [SECURITY.md](SECURITY.md).
- **Three coarse roles, no per-resource permissions.** Local users are Admin,
  Operator or Reader, checked per route in the three apps that accept the panel token;
  permissions per agent or knowledge base are out of scope.
- **Google is the only external sign-in provider.** A generic OpenID Connect
  provider, for corporate sign-in, is planned and not built.

---

## Development workflow

Changes here are **spec-driven**. Every behavioral change gets a proposal, a
design document and specifications before implementation, all versioned
alongside the code under `openspec/`:

```
explore → propose → review → apply → sync → archive
```

If you are opening a pull request, start with
[CONTRIBUTING.md](CONTRIBUTING.md) and
[`docs/conventions.md`](docs/conventions.md) — a contribution that ignores the
house conventions will need to be reworked even if it functions.

---

## Contributing

Contributions are welcome. Please read [CONTRIBUTING.md](CONTRIBUTING.md)
first, and note that participation is covered by the
[Code of Conduct](CODE_OF_CONDUCT.md).

Found a security vulnerability? **Do not open a public issue** — follow
[SECURITY.md](SECURITY.md).

---

## License

Licensed under the Apache License, Version 2.0. See [LICENSE](LICENSE) and
[NOTICE](NOTICE).

Copyright 2026 Aldovrando Oliveira.
