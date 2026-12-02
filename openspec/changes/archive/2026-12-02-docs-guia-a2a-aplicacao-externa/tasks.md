> **Nenhuma tarefa roda num app.** Nenhuma toca `apps/api`, `apps/workers`,
> `apps/inbox`, `apps/connectors`, `apps/frontend` ou `libs/`. O arquivo editado
> é `docs/a2a-integration.md`; no fechamento, `02-HISTORICO_E_STATUS.md` e
> `CHANGELOG.md`. Não há suíte a medir nem deploy.
>
> **O texto é o do `design.md`.** Se, na edição, um trecho não puder ser
> sustentado pela origem citada, ele sai do doc e entra em Pendências do
> `design.md`, sem ampliar o escopo em silêncio.

## 0. Baseline

- [x] 0.1 `python3 scripts/check-docs.py` no worktree → `Integridade da
      documentação: OK` (02/12/2026, sobre `95a595f`).

## 1. Edições em `docs/a2a-integration.md` (nenhum app)

- [x] 1.1 E1: pré-requisito do topo.
- [x] 1.2 E2: seção "Checklist de integração", depois do índice.
- [x] 1.3 E3: "A credencial", com "Desativar e reativar" e "Trocar o segredo
      sem parar".
- [x] 1.4 E4: "Uso do token".
- [x] 1.5 E5: trecho da #188 trocado pela aba Agentes; link para
      `deployment.md` mantido como alternativa.
- [x] 1.6 E6: aviso da operação Notificação push em "Como registrar".
- [x] 1.7 E7: "Diagnóstico de erros na integração", antes de "Erros do
      protocolo".
- [x] 1.8 E8: índice.

## 2. Conferência

- [x] 2.1 `python3 scripts/check-docs.py` → OK (links e âncoras novas, inclusive
      `#checklist-de-integração`, `#uso-do-token`,
      `#trocar-o-segredo-sem-parar`, `#diagnóstico-de-erros-na-integração`).
- [x] 2.2 `grep -n "#188" docs/a2a-integration.md` não mostra a #188 como
      trabalho futuro.
- [x] 2.3 `git diff --stat main` só lista `.md` de `docs/`, os artefatos de
      `openspec/changes/docs-guia-a2a-aplicacao-externa/`, e, depois do grupo 3,
      `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md`.
- [x] 2.4 Valores no doc iguais aos do código: `btc_app_` + 8, `btc_sk_` + 43,
      1 ano, 7 dias, 3 vivos, 5 minutos (`expires_in` = 300), `buteco-api`,
      nome 1–80, descrição até 280.

## 3. Fechamento (antes do archive)

- [x] 3.1 Entrada no `02-HISTORICO_E_STATUS.md`.
- [x] 3.2 Entrada no `CHANGELOG.md`, em `[Unreleased]`, seção `Changed`
      (documentação).
- [x] 3.3 Archive sem delta de spec. `openspec validate` reprova a change por
      não ter delta ("Change must have at least one delta"), como reprovaria a
      `2026-09-19-docs-premissa-producao-e-env-file`, também só de documentação
      e arquivada sem `specs/`. O archive usa `--skip-specs`, sem nada a
      sincronizar.

## Checklist de revisão (antes do apply)

- [x] Cada trecho `+` do `design.md` tem origem citada, e a origem diz o que o
      trecho diz (não só o assunto).
- [x] Nada do que está em Pendências (P1–P4) aparece no texto proposto.
- [x] Nenhum trecho decide comportamento: o doc descreve, não promete.
- [x] Rótulos de tela iguais aos de `applicationsTexts.ts`: "Aplicações
      externas", "Credencial e conexão", "Agentes", "Enviar mensagem",
      "Consultar task", "Notificação push", "Ativo", "Substituído",
      "Revogado", "Expirado".
- [x] Os números aparecem uma vez, na seção que os explica; o checklist só
      linka (D2).
- [x] `docs/deployment.md` não muda, e a âncora usada pelo link existe (D1).
- [x] As 7 lacunas da #338 mapeadas: 1→E5, 2→E1+E2, 3→E3, 4→E6, 5→E3,
      6→E4, 7→E7.

### Ajustes da revisão de 02/12/2026

- [x] **A1.** E3 diz que revogar recusa na hora o próximo pedido de token, mas
      o token já emitido vale até 5 minutos, e que desativar é o corte na hora
      (`404` na requisição seguinte). "Desativar e reativar" e o passo 4 de
      "Trocar o segredo sem parar" dizem o mesmo.
- [x] **A2.** A linha `TASK_STATE_REJECTED` da E7 cobre as quatro causas da
      tabela de estados, linka para ela, tem "pedir ao Admin" como ação e
      **não** traz o `GET /agents/{id}`.
- [x] **S1.** O passo 3 da troca é verificável pela coluna **Último uso** (rótulo
      de `ApplicationCredentialTab.tsx:206`), e diz que o uso é o do pedido de
      token, com resolução de 1 minuto.
- [x] **S2.** A linha do `403` da E7 inclui "método desconhecido" (`403`, não
      `-32601`), e **não** inclui corpo ilegível.
- [x] **A3.** O bullet de revogação da seção "O token" (linhas 125-127) perde
      o "ou da desativação" e diz que desativar corta na hora na rota A2A
      (`404`). A regra "revogar não corta o token já emitido; até 5 minutos"
      fica só nesse bullet; a E3 linka para ele. A origem da A1 na E3 separa
      revogar (linhas 125-127) de desativar (`ApplicationA2AFilter.cs:16-19`,
      `:85`). Escolha registrada na D2.
- [x] **S3.** O checklist da E2 não traz "1 ano" nem outro prazo/limite
      explicado em outra seção; só 80 e 280 ficam, e eles não aparecem em
      outra seção do doc.
