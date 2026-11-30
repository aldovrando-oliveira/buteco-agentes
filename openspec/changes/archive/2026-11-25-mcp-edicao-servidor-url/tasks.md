Cada tarefa indica o app em que roda. Nenhuma referência de projeto entre apps e
nada em `libs/`. `apps/workers` não muda. Pela exceção de segurança da convenção 23,
os artefatos, os testes, os comentários de código e o texto do PR citam o achado,
quando citam, **só pelo identificador e pelo componente** (`GHSA-42ww-gjh2-q7x8`,
`apps/api`); reprodução, mecanismo e motivo de segurança, nunca. O código descreve a
regra como comportamento: "a credencial salva não é reaproveitada quando a URL
muda".

Ambiente local, a reconferir antes de medir: Testcontainers com o Podman
(`DOCKER_HOST`), `TZ=America/Sao_Paulo` no `apps/api`, uma suíte de cada vez.

## 0. Portão: protótipo de tela aprovado

Nenhuma tarefa de código começa antes deste grupo estar marcado.

- [x] 0.1 [docs] Protótipo aprovado pelo dono em 25/11/2026: canvas
  https://claude.ai/artifact/GWnp8cCfVLBkRSf743tJxK, versão `1795581103-b5ce`, que
  substituiu a `1795578851-f777` com a revisão do D1. Copiado sem edição para
  `design/`, com os sha256 conferidos contra os informados pelo dono
  (`Main.dc.html` `ead0529d…`, `Erros.dc.html` `05b4a537…`, `Testes.dc.html`
  `8e279ef8…`, `canvas.json` `5d40ff90…`; completos em `design/PROTOTIPO.md`).
- [x] 0.2 [docs] Conferência frase a frase feita (convenção 13), com a seção
  "Divergências do protótipo" no `design.md` (convenção 17). Nenhuma divergência:
  a P1 da versão anterior saiu com a regra de texto.

## 1. apps/api — a regra

- [x] 1.1 [apps/api] `McpServer`: `UrlChanged(persistida, nova)` privado estático e
  a lista do `trim` do D2 como constante; `UpdateDetails` limpa
  `EncryptedCredential` quando o tipo é mantido, exige credencial, e a URL mudou
  (D3), e guarda o motivo. O comentário descreve a regra como comportamento.
- [x] 1.2 [apps/api] `UpdateMcpServerResult` com o motivo (`TypeChanged`,
  `UrlChanged`, `Missing`), `UpdateMcpServerCommandHandler` preenchendo-o, e
  `McpServerEndpoints` com a mensagem de `UrlChanged` (D6); as dos outros motivos
  sem mudança.

## 2. apps/api — testes

- [x] 2.1 [apps/api] `McpServerUrlChangeTests`: a tabela do D2 pelo endpoint, com o
  resultado esperado escrito à parte, a partir do design e não do código
  (convenção 15, sexta forma): URL igual; espaço, tab, U+00A0 e U+3000 nas pontas
  (mantém); U+0085 e U+FEFF nas pontas (mudou); caixa do host, porta padrão
  explícita, barra final, caminho, query, outro host, outra porta, outro esquema
  (mudou).
- [x] 2.2 [apps/api] Os cenários de "Atualização de servidor MCP" desta change, com
  o re-teste depois da edição (o servidor MCP falso registra a credencial
  recebida). Cada rejeição afirma também o registro persistido intacto, e cada
  "mantém" afirma a credencial usada.
- [x] 2.3 [apps/api] Testes existentes de `BearerToken` e `CustomHeader` verdes
  **sem edição de asserção**. Se algum mudar a URL com a credencial em branco e
  esperar 200, ele é o comportamento que esta change muda: ajustar e registrar no
  `design.md`.

## 3. apps/frontend — tela

- [x] 3.1 [apps/frontend] `utils/urlChanged.ts`: a regra e a lista do D2.
- [x] 3.2 [apps/frontend] `utils/urlChanged.test.ts`: a mesma tabela da 2.1.
- [x] 3.3 [apps/frontend] `connectionTestMode`: recebe `savedUrl` e `url`, e
  devolve `blocked` na mudança da URL com a credencial em branco e o tipo mantido
  (D5). Testes com os pares: URL mudou e igual, credencial em branco e digitada,
  tipo mantido e mudado, `None`.
- [x] 3.4 [apps/frontend] `McpServerForm.tsx`: o aviso dentro do campo, com a
  precedência do aviso de troca de tipo; a obrigatoriedade com a mensagem do D6; a
  nota do teste bloqueado. O comentário de afirmação estrutural (convenção 13) cita
  o arquivo e a linha do `UpdateDetails` e o gatilho.
- [x] 3.5 [apps/frontend] `McpServerForm.test.tsx`: os cenários de "Edição de
  servidor MCP pela interface" e de "Teste de conexão exibido inline na interface"
  desta change, com a asserção negativa (espaço nas pontas **não** mostra o aviso).
- [x] 3.6 [apps/frontend] Conferência visual da tela contra o protótipo aprovado,
  quadro a quadro, nos dois esquemas (convenção 14). **Do dono.**
  **Transferida para a homologação depois do merge** (decisão do dono, 25/11/2026).
  Ajuste que ela achar vira bug, numa issue própria; não fica pendência aqui.

## 4. Documentação

- [x] 4.1 [docs] `01-ARQUITETURA_E_CONVENCOES.md`: a exceção da convenção 23, com o
  texto aprovado no comentário da #316, sem edição (D10).
- [x] 4.2 [docs] `01-ARQUITETURA_E_CONVENCOES.md`, modelo de domínio do
  `McpServer`: a credencial vinculada ao tipo e à URL.
- [x] 4.3 [docs] `CHANGELOG.md`, `[Unreleased]`, `Changed`: o texto neutro do D8.

## 5. Regressão e suítes

- [x] 5.1 [apps/api] Suíte completa, com o número medido. **Medido em 25/11/2026:** 1881 aprovados, 1 ignorado, 1882 no total, 6 min 15 s (inclui os 21 de `McpServerUrlChangeTests`).
- [x] 5.2 [apps/frontend] Suíte completa, com o número medido. **Medido em 25/11/2026:** 2850 aprovados em 208 arquivos. `tsc -b`, `eslint` e `prettier --check` limpos nos arquivos tocados; o aviso do Prettier em `utils/agentUsage.ts` é de arquivo fora do diff.
- [x] 5.3 [todos] `openspec validate mcp-edicao-servidor-url --strict`.

## 6. Demonstração de que cada guarda reprova (convenção 15)

Para cada linha da tabela do `design.md`: reintroduzir o defeito, rodar o guarda,
registrar aqui se reprovou, com a mensagem, no componente indicado.

- [x] 6.1 [apps/api] URL diferente exige credencial: `UpdateDetails` sem a regra.
  **Reprovou** (25/11/2026): 12 de 21 falharam em `McpServerUrlChangeTests` (os casos de URL diferente e os cenários de rejeição), com o 200 no lugar do 400.
- [x] 6.2 [apps/api] URL diferente exige, também na mesma origem: voltar a comparar
  só a origem (esquema, host e porta).
  **Reprovou**: 9 falharam, os casos de barra final, caixa do esquema e do host, query, U+FEFF, porta padrão explícita, outro caminho, e o cenário do `CustomHeader` só com o caminho mudado.
- [x] 6.3 [apps/api] URL igual mantém: exigir a credencial sempre que o tipo é
  mantido.
  **Reprovou**: 6 falharam, os cinco casos de URL igual (com e sem espaço nas pontas) e o cenário do re-teste com espaço.
- [x] 6.4 [apps/api, apps/frontend] Mesmo `trim` nos dois lados: `Trim()` nativo na
  API e `trim()` nativo na tela.
  **Reprovou nos dois lados**, cada um no caractere em que o `trim` nativo diverge: na API, só o caso U+0085 (`Trim()` o remove e a URL passa por igual); na tela, só o caso U+FEFF (`trim()` o remove).
- [x] 6.5 [apps/api] Motivo do 400: mensagem fixa.
  **Reprovou**: 12 falharam, todos os que afirmam a mensagem "A Url do servidor MCP mudou".
- [x] 6.6 [apps/api] Tipo e URL juntos: motivo decidido pela URL antes do tipo.
  **Reprovou**: 1 falhou, `Update_TypeAndUrlChangeTogether_WithoutCredential_ReturnsTheTypeMessage` (`Assert.Contains` da mensagem do tipo).
- [x] 6.7 [apps/frontend] Aviso: `urlChanged` sempre falso.
  **Reprovou**: 5 falharam em `McpServerForm.test.tsx`, os quatro que esperam o aviso ou o bloqueio e o da nota do token.
- [x] 6.8 [apps/frontend] Teste bloqueado: `connectionTestMode` sem a URL.
  **Reprovou**: 1 falhou, "edição com o tipo mantido, a URL mudada e a credencial em branco fica bloqueada".

## 7. Fechamento

- [x] 7.1 [docs] `02-HISTORICO_E_STATUS.md` e `CHANGELOG.md` escritos antes do
  archive, com o que a implementação mediu, sem reprodução e sem o advisory.
- [ ] 7.2 [todos] Archive com sync das specs; depois, push e PR com o título e o
  corpo do D8 e `Closes #316`, só com a autorização do dono.
- [ ] 7.3 [docs] No worktree da #161, marcar o portão 0.5 dela com o commit do
  merge. A cópia do requisito é a tarefa 0.6 da #161.

## 8. Release 1.0.1 e advisory (do dono; D8)

Na ordem. Nenhum passo começa antes do anterior.

- [ ] 8.1 [todos] Merge do PR desta change em `main` (dono).
- [ ] 8.2 [todos] PR de release, um commit só (convenção 26): `CHANGELOG.md`
  (`[Unreleased]` → `[1.0.1] - AAAA-MM-DD`, `[Unreleased]` vazio acima, links do
  rodapé com a `1.0.1`); `apps/frontend/package.json` e `package-lock.json` (`npm
  version 1.0.1 --no-git-tag-version`); `<Version>` do `Directory.Build.props`.
  `ProductVersionCoherenceTests` verde.
- [ ] 8.3 [todos] Merge do PR de release (dono).
- [ ] 8.4 [todos] Tag no commit do merge, `git tag -a v1.0.1 -m "v1.0.1"`, e push
  da tag (dono).
- [ ] 8.5 [docs] Release no GitHub a partir da tag, com notas para quem usa, sem
  número de issue nem de PR, e o link para o `CHANGELOG` da tag (dono).
- [ ] 8.6 [deploy] Implantação da `1.0.1` (`docs/deployment.md`) (dono).
- [ ] 8.7 [docs] **Publicação do advisory GHSA-42ww-gjh2-q7x8**, com a versão
  corrigida `1.0.1`, depois de confirmada a implantação (**dono**). Antes de
  publicar, a seção "Correção proposta" é revista para não citar achado que ainda
  não foi publicado, com o texto aprovado pelo dono (D8).
- [ ] 8.8 [docs] Depois da publicação, a linha do `CHANGELOG` sob a `1.0.1` que
  cita o advisory, num PR do dono.
