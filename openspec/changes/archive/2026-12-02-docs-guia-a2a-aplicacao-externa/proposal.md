**Issue:** #338

## Why

O `docs/a2a-integration.md` já trata da aplicação externa (seção Autenticação),
e os valores que cita batem com o código. Mas quem integra não consegue sair do
zero lendo só ele:

- o pré-requisito do topo pede o GUID do agente e não diz que a aplicação
  precisa estar **cadastrada e com o agente liberado** antes, nem o que pedir
  ao Admin, nem a ordem dos passos;
- o texto da liberação de agentes ainda diz que a tela "é da #188; até lá...",
  e a #188 entrou em `27e56f9`;
- desativar a aplicação revoga **todos** os segredos, e reativar exige segredo
  novo. O doc diz só que desativar "recusa o próximo pedido de token";
- a seção de webhook não diz que, sem a operação Notificação push, o
  `SendMessage` inteiro recebe `403` e nenhuma task é criada;
- faltam o procedimento de troca do segredo, a orientação de uso do token
  (5 minutos, sem refresh) e um diagnóstico consolidado dos erros de
  integração.

**Change só de documentação.** Nenhuma linha de código, teste, configuração,
migration, script ou front-end muda, e nenhum comportamento é decidido aqui: o
doc passa a dizer o que o código já faz, com a origem de cada afirmação no
`design.md`.

## What Changes

Todas as edições são em `docs/a2a-integration.md`:

- **E1. Pré-requisito do topo** reescrito: cadastro e liberação antes de tudo,
  com link para o checklist (lacuna 2).
- **E2. Seção nova "Checklist de integração"**, logo depois do índice: a ordem
  dos passos, o que o Admin faz no painel e o que a aplicação faz (lacuna 2 e a
  seção sugerida na issue).
- **E3. "A credencial: aplicação externa"**: onde ficam client ID, endpoint de
  token e segredos no painel; subseções novas **"Desativar e reativar"**
  (lacuna 3) e **"Trocar o segredo sem parar"** (lacuna 5).
- **E4. "O token"**: subseção nova **"Uso do token"** (lacuna 6).
- **E5. "O que a aplicação alcança"**: o trecho da #188 trocado pela aba
  Agentes, com o roteiro de `deployment.md` mantido como alternativa (lacuna 1).
- **E6. "Push Notification (Webhook)"**: aviso da operação Notificação push
  dentro da própria seção (lacuna 4).
- **E7. Seção nova "Diagnóstico de erros na integração"**, antes de "Erros do
  protocolo" (lacuna 7).
- **E8. Índice** com as duas seções novas.

`docs/deployment.md` **não muda**: a seção "Agentes liberados por aplicação
externa (#187)" já trata o roteiro pela API como alternativa à tela ("Desde a
#188, o caminho principal é a aba Agentes"), e a âncora usada pelo link
continua a mesma (D1 do `design.md`).

Fechamento: entrada no `02-HISTORICO_E_STATUS.md` e no `CHANGELOG.md`
(`[Unreleased]`), escritas antes do archive.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

Nenhuma. Os requisitos que o doc passa a descrever já estão nas specs vivas
(`external-applications`, `external-application-agents`,
`panel-external-applications`, `panel-external-application-agents`,
`a2a-task-lifecycle`, `a2a-push-notifications`), e esta change não os altera.
Por isso não há delta de spec.

## Impact

- **Apps afetados:** nenhum. Nada roda em `apps/api`, `apps/workers`,
  `apps/inbox`, `apps/connectors`, `apps/frontend` ou `libs/`.
- **Arquivos:** `docs/a2a-integration.md`; no fechamento,
  `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`.
- **Deploy:** nenhum.
