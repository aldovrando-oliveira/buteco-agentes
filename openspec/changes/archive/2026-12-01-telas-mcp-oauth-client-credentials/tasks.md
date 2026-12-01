# Tasks: tela do tipo OAuth client credentials (#310)

Toda tarefa de código roda em **`apps/frontend`**. Nenhuma toca `apps/api`, `apps/workers` nem
`libs/`. Cada comportamento tem teste; os textos vêm da spec e do protótipo, escritos no teste
(convenção 15, sexta forma).

## 0. Portões

Nenhuma tarefa dos grupos 1 a 13 começa antes deste grupo inteiro estar marcado.

- [x] 0.1 [docs] **Protótipo copiado e conferido.** Os cinco arquivos da versão aprovada
  `1796015944-5763` copiados sem edição do archive da #161 para `design/`, e os sha256 conferidos
  com `shasum -a 256`. **Cumprida em 30/11/2026:** os cinco batem (`design.md`, V1).
- [x] 0.2 [docs] **A #161 mesclada.** `origin/main` em `f288f11` (merge do PR #331), base deste
  worktree (`git merge-base HEAD origin/main` = `f288f1169f41f014a5f3630d02f344fdb9f78c97`).
- [x] 0.3 [docs] **Divergências do protótipo decididas pelo dono:** DP1 (valor do `resource` na
  caixa), DP2 (alerta de resumo ao salvar) e DP3 (barreira antes do teste), em `design.md`. Se
  alguma pedir versão nova do protótipo: copiar os quadros novos, conferir os sha256, refazer a
  conferência frase a frase (V6) e ajustar o delta antes de marcar.
  **Cumprida em 30/11/2026:** DP1 (b), DP2 sem o alerta, DP3 a primeira opção; sem versão nova do
  protótipo (`design.md`, "Decisões do dono"). Delta ajustado no requisito da caixa (marcador nos
  casos de discordância, DP1-a, e dois cenários).
- [x] 0.4 [docs] **Questões abertas 2 e 3 respondidas pelo dono** (`design.md`, "Open
  Questions"). Se a 3 virar issue de API, registrar o número aqui.
  **Cumprida em 30/11/2026:** 2, sem aviso novo; 3, manter, sem issue.
- [x] 0.5 [docs] **Delta sobre a spec viva.** Para os quatro requisitos MODIFIED, o `diff` entre a
  spec viva e o delta mostra só o que esta change acrescenta. **Medido em 30/11/2026, sobre
  `f288f11`:** linhas trocadas (`<` / `>`): Cadastro 9/12, Detalhe 3/7, Edição 10/14, Teste inline
  6/17; toda linha trocada mantém o texto vivo e acrescenta o tipo OAuth, salvo "três opções" →
  "quatro opções" no cenário do seletor; nenhuma regra nem cenário vivo removido. Diff completo em
  `rascunhos/diff-requisitos-modificados.txt`. Para marcar: refazer o `diff` sobre a `main` do dia
  do apply e conferir que a spec viva não mudou desde `f288f11`.
  **Refeita em 30/11/2026, no apply:** `origin/main` continua em `f288f11` (sem rebase); a spec viva
  `mcp-server-catalog-ui` é a mesma (`git diff f288f11 origin/main` vazio). Os quatro MODIFIED não
  mudaram com as decisões; o diff continua o registrado acima.
- [x] 0.6 [docs] **Aprovação do dono a esta proposta.** **Aprovada em 30/11/2026**, com as decisões
  da 0.3 e da 0.4.

## 1. Verificações que a implementação reconfere antes de codificar

- [x] 1.1 [apps/frontend] Reler as linhas citadas no `design.md` (V2, V3, V5) na `main` do dia; linha
  que mudou é registrada aqui antes de seguir (convenção 6).
  **Feita em 30/11/2026:** `origin/main` continua em `f288f11`, a base da proposta; nenhuma linha
  citada mudou. Achado: `McpServerEditPage.tsx`, `McpServerForm.tsx` e os utilitários estão como
  descritos no V3.
- [x] 1.2 [apps/frontend] Conferir no pacote instalado que `Checkbox` do Mantine liga a descrição ao
  `<input>` por `aria-describedby` e que `Radio.Group` com `label` renderiza `fieldset`/`legend`;
  registrar o arquivo e a linha do pacote.
  **Feita em 30/11/2026, `@mantine/core` 9.4.2:** o `Checkbox` liga a descrição e o erro ao
  `<input>` por `aria-describedby` (`esm/components/Checkbox/Checkbox.mjs:68-72`, aplicado em
  `:129`). O `Radio.Group` **não** renderiza `fieldset`/`legend`: o rótulo sai num `div`
  (`labelElement: "div"`, `esm/components/Radio/RadioGroup/RadioGroup.mjs:33`) e o grupo é um `div`
  com `role="radiogroup"` e `aria-labelledby` apontando para o rótulo
  (`esm/utils/InputsGroupFieldset/InputsGroupFieldset.mjs:9-13`). A semântica de grupo rotulado é a
  mesma; o D11 do `design.md` foi corrigido para dizer isso (convenção 9, sem mudança visível).
- [x] 1.3 [apps/frontend] **Medir o ponto de corte das duas colunas** (D4): container do formulário,
  pior caso de título marcado ("Token em header customizado" e "Header Authorization: Basic"), fonte
  e borda do `RadioCardOption`; registrar a largura útil e o comprimento do título, e o número
  escolhido, no comentário de `cardsColumns` e aqui.
  **Medida em 30/11/2026** no Chrome, com o `ibm-plex-sans-latin-600-normal.woff2` do
  `@fontsource` instalado, 12px, peso 600: "Nenhuma" 53,86; "Bearer Token" 73,41; "Token em header
  customizado" **169,02** (o mesmo número da medição de 18/10/2026, o que confere o método); "OAuth
  (client credentials)" 142,36; "Header Authorization: Basic" 155,97; "Corpo do pedido" 91,11. A
  sobra do cartão (bordas de 2px, padding 14, indicador e gap 10) é a da medição de 18/10: 760px em
  três colunas davam 245,33 de cartão para 183 de largura útil, ou seja 62,33px. Em duas colunas com
  espaçamento 12: largura útil = (W − 12) / 2 − 62,33 ≥ 169,02 ⇒ W ≥ 474,7px. **Corte escolhido:
  `480px`** (171,67px úteis para 169,02 no pior caso). A largura real é conferida no navegador na
  11.5.

## 2. apps/frontend — tipos, cliente e rótulos (D2, D5)

- [x] 2.1 [apps/frontend] `types/mcpServer.ts`: `OAuthClientCredentials` na união do tipo;
  `McpOAuthClientAuthMethod`; os seis campos em `McpServer`; os seis opcionais em
  `CreateMcpServerInput` e `TestMcpServerConfigInput`; os seis motivos na união de falha.
  **Feita:** os seis campos de `McpServer` ficaram **opcionais** (`?: … | null`), e não
  obrigatórios como o D2 dizia: as fixtures de `McpServer` de outros testes (agentes, inventário,
  listagem) não têm as chaves, e torná-los obrigatórios mudaria esses arquivos. Ausente e nulo são
  lidos igual pela tela. Divergência registrada no D2 (convenção 9; sem mudança visível). Os seis
  campos do pedido ficaram num `McpOAuthInput` que `CreateMcpServerInput` e
  `TestMcpServerConfigInput` estendem. O `tsc` passa a reprovar em `ConnectionTestResultAlert.tsx:23`
  e `McpServerForm.tsx:86` (os `Record` exaustivos), corrigidos nos grupos 4 e 5.
- [x] 2.2 [apps/frontend] `utils/authTypeLabels.ts`: "OAuth (client credentials)".
- [x] 2.3 [apps/frontend] `api/mcpServersApi.test.ts`: o corpo de `createMcpServer`,
  `updateMcpServer` e `testUnsavedMcpServerConnection` com um input OAuth tem exatamente as chaves
  `oauthTokenUrl`, `oauthClientId`, `oauthScope`, `oauthClientAuthMethod`, `oauthAudience` e
  `oauthSendResource`, escritas no teste (G4).
- [x] 2.4 [apps/frontend] `McpServerTable.test.tsx`: a célula mostra "OAuth (client credentials)"
  (G1).

## 3. apps/frontend — utilitários (D6, D8)

- [x] 3.1 [apps/frontend] `utils/oauthRebind.ts` (novo): função pura com os três valores salvos e
  os três digitados, devolvendo os itens mudados na ordem e a frase "Mudou `<lista>`.", com
  `urlChanged` para os três. Comentário: a regra é a de `McpServer.Differs` e a lista é a de
  `urlChanged.ts`, guardada pelo `EdgeSpaceListAgreementTests`.
- [x] 3.2 [apps/frontend] `utils/oauthRebind.test.ts` (novo): nenhum, um, dois ("e") e três
  itens (vírgula e "e"), em cada combinação; espaço U+0020 e U+00A0 nas pontas do client id não
  contam; U+FEFF conta (G8, G9).
- [x] 3.3 [apps/frontend] `utils/connectionTestMode.ts`: entradas da URL de token e do client id
  salvos e digitados; com OAuth mantido, secret em branco e algum dos três mudado, `blocked`; sem
  mudança, `saved`; com secret, `unsaved`. Comentário de topo atualizado.
- [x] 3.4 [apps/frontend] `utils/connectionTestMode.test.ts`: os casos novos, inclusive "só a URL
  de token mudou" e "só o client id mudou" (G10), e os casos de hoje sem alteração.

## 4. apps/frontend — resultado do teste (D2, D8)

- [x] 4.1 [apps/frontend] `ConnectionTestResultAlert.tsx`: as seis orientações (T4 a T9), a prop
  `authType` com o sucesso T2 só para OAuth, e a explicação neutra de hoje para motivo
  desconhecido.
- [x] 4.2 [apps/frontend] `ConnectionTestResultAlert.test.tsx`: cada um dos seis motivos com o texto
  inteiro e a `message` como detalhe (G2); motivo `MotivoFuturo` com a explicação neutra, o código
  cru e a mensagem, e sem a orientação de nenhum outro motivo (G3); sucesso OAuth com T2 e
  sucesso `BearerToken` sem "O token foi obtido" (G13).

## 5. apps/frontend — formulário, criação (D3, D4, D5, D10)

- [x] 5.1 [apps/frontend] `McpServerForm.tsx`: estado com os seis campos pelos nomes de fio e os
  defaults; `authTypeOrder` com o quarto tipo e `cardsColumns` de uma ou duas colunas (número da
  1.3); os campos na ordem do protótipo com os textos M11 a M33; o secret no `PasswordField` com
  rótulo, placeholder e descrição do OAuth; obrigatoriedade local com M13, M15 e M19; o envio com
  as regras de D4; `testErrorFields` com os seis.
- [x] 5.2 [apps/frontend] `OAuthTokenFlowPreview.tsx` (novo): a caixa de D10, com o valor do
  `resource` conforme a decisão da DP1, e o comentário de afirmação sobre outro app com o gatilho.
- [x] 5.3 [apps/frontend] `McpServerForm.tsx:502-514`: reescrever o comentário da caixa do
  `CustomHeader` sem a cláusula sobre a #161 (V3, D10).
- [x] 5.4 [apps/frontend] `OAuthTokenFlowPreview.test.tsx` (novo): os cenários do requisito "Caixa
  de como o token OAuth é obtido e enviado" (Basic com `resource`, corpo sem `resource`, `resource`
  com caixa e porta conforme a DP1, nenhum segredo renderizado).
- [x] 5.5 [apps/frontend] `McpServerForm.test.tsx`, criação: quatro cartões; campos e ordem com os
  padrões; corpo do cadastro com os seis campos; escopo e audiência em branco ausentes (G5); corpo
  do pedido e `resource` desligado; obrigatórios com os três textos; 400 em `oauthTokenUrl` e em
  `oauthScope` no campo; campos OAuth fora do envio com outro tipo e de volta ao reselecionar.
  Os testes de hoje continuam sem linha removida; caso que mude é listado aqui com o motivo.
  **Feita:** 11 casos novos no `McpServerForm.test.tsx`, 7 no `OAuthTokenFlowPreview.test.tsx` e
  21 no `oauthResource.test.ts` (novo: `utils/oauthResource.ts`, a função do `resource` separada do
  componente para o teste de acordo com a API, DP1). **Nenhuma linha removida nem alterada** nos
  testes de hoje (`git diff` do arquivo só com `+`); o caso "oferece os três tipos…" continua como
  está e passa (ele não afirma a ausência do quarto). O código das tarefas 6.1 e 7.1 entrou no
  mesmo commit do 5.1, porque o formulário foi reescrito de uma vez; os testes de cada grupo vêm em
  commits próprios.

## 6. apps/frontend — formulário, edição por papel e troca de tipo (D6, D7)

- [x] 6.1 [apps/frontend] `McpServerForm.tsx`: com OAuth salvo e mantido, o aviso composto no
  lugar do aviso de Url (Admin: some com o secret digitado; Operador: continua), secret opcional
  para o Admin e obrigatório para o Operador com M21, placeholders e descrições de cada caso;
  precedência do aviso de troca de tipo; comentário de `keepsCredentialOnUrlChange` atualizado.
- [x] 6.2 [apps/frontend] `auth/roles.ts`: o comentário de `manterCredencialAoMudarUrl` cita a URL
  de token e o client id do tipo OAuth. Nenhum campo novo; `roles.test.ts` não muda.
- [x] 6.3 [apps/frontend] `McpServerEditPage.tsx`: os seis campos salvos nos `initialValues`
  (nulos viram `''` ou o default).
- [x] 6.4 [apps/frontend] `McpServerForm.test.tsx`, edição: pré-preenchimento; só o escopo mudado
  salva sem aviso e sem `credential`; Operador com a URL de token e o client id (texto inteiro,
  obrigatório, M21 ao enviar em branco, sem requisição); aviso do Operador continua ao digitar;
  três itens; Admin salva em branco com o aviso; aviso do Admin some ao digitar (G6); espaço nas
  pontas não avisa; Bearer → OAuth e OAuth → Bearer e OAuth → None, com os avisos e o envio sem as
  chaves OAuth.
- [x] 6.5 [apps/frontend] `McpServerEditPage.test.tsx`, **com `signInAsRole`, nos dois sentidos:**
  Admin muda a URL de token e salva em branco (corpo sem `credential`); Operador muda e é barrado
  (G7, G15); Admin com 400 da API no campo do secret; Operador com o secret digitado salva. Os dois
  papéis também no caso sem mudança (nenhum aviso para nenhum).
  **Feita:** 11 casos no `McpServerForm.test.tsx` (6.4) e 7 no `McpServerEditPage.test.tsx`
  (6.5, com `signInAsRole('admin')` e `signInAsRole('operador')`: sem mudança para os dois, Admin
  salva em branco, Operador barrado, Operador com o secret, 400 da API para o Admin no campo do
  secret, e o pré-preenchimento). O código do 6.1 entrou no commit do grupo 5.

## 7. apps/frontend — teste de conexão no formulário (D8)

- [x] 7.1 [apps/frontend] `McpServerForm.tsx`: modo do teste com as entradas novas; notas M40, M41
  e M42; barreira antes do teste conforme a decisão da DP3; payload do teste com as regras de D4;
  a comparação do último teste com os seis campos; `authType` do que foi testado ao alerta.
- [x] 7.2 [apps/frontend] `McpServerForm.test.tsx`, teste: salvo com a nota; desabilitado para o
  Operador e para o Admin com as notas (sem requisição); não salvo com os campos OAuth; barrado
  sem URL de token; 400 em `oauthTokenUrl` no campo com o alerta de hoje e sem resultado (G12);
  mudar o escopo limpa o resultado (G11).
  **Feita:** 8 casos no `McpServerForm.test.tsx`, mais a falha OAuth com a orientação e a mensagem.
  O código do 7.1 entrou no commit do grupo 5. O arquivo tem 97 casos, 67 de antes sem linha
  mudada.

## 8. apps/frontend — detalhe e card (D9)

- [x] 8.1 [apps/frontend] `McpServerConfigCard.tsx`: as linhas OAuth na ordem, os três estados por
  linha, a linha "Client secret".
- [x] 8.2 [apps/frontend] `McpServerConfigCard.test.tsx`: os cenários do requisito "Configuração
  OAuth no detalhe e rótulo do tipo", e a asserção negativa: um objeto com um campo `credential`
  sentinela não faz a sentinela aparecer (G14).
- [x] 8.3 [apps/frontend] `McpServerDetailPage.tsx` e o teste: o re-teste passa o `authType` do
  servidor ao alerta; sucesso OAuth com T2 e `TokenEndpointBlocked` com a orientação e a mensagem.
  **Feita:** 5 casos no `McpServerConfigCard.test.tsx` e 3 no `McpServerDetailPage.test.tsx`.
  `prettier` aplicado só aos arquivos tocados que já estavam formatados na `main` (o
  `agentUsage.ts`, que não estava, não foi tocado). Nos testes de hoje, a única linha "removida" do
  diff é o `import` de `mcpServersApi.test.ts`, estendido com os símbolos novos; nenhuma asserção
  mudou.

## 9. Documentação

- [x] 9.1 [docs] `02-HISTORICO_E_STATUS.md`: a #310 entregue, a janela da #161 fechada, e as
  decisões das DP e das questões.
  **Feita:** seção nova no fim do `02-HISTORICO_E_STATUS.md`; os números das suítes entram no
  fechamento do grupo 12.
- [x] 9.2 [docs] `CHANGELOG.md`, `[Unreleased]`: a tela do tipo OAuth. Nenhuma etapa de versão.
  **Feita:** entrada em `[Unreleased]` / `Added`. Nenhuma etapa de versão.
- [x] 9.4 [docs] `02-HISTORICO_E_STATUS.md`, entrada da correção da #316: logo abaixo da linha que
  afirmava uma versão de correção "sozinha logo depois do merge", acrescentar uma linha datada:
  não houve essa versão, as correções estão na `main` sem versão fechada, e fechamento de versão
  só acontece por pedido explícito do dono. Sem apagar o histórico. Outras frases do mesmo tipo em
  documento vivo, se houver, tratadas igual e listadas aqui.
  **Feita:** linha datada logo abaixo, sem apagar o histórico. Inventário de outras frases do mesmo
  tipo em documento vivo (`git grep -n -i '1\.0\.1\|release/1\.0' origin/main`, fora do lock do npm e
  do archive): só mais uma, em `01-ARQUITETURA_E_CONVENCOES.md:2861`, que relata uma medição feita
  com a `<Version>` (o props com outro número para ver a DLL acompanhar), não um plano de versão;
  relatada, sem mudança.
- [x] 9.3 [docs] `01-ARQUITETURA_E_CONVENCOES.md`: só se a implementação mostrar algo que a casa
  precise registrar; senão, registrar aqui "sem mudança".

  **Feita:** sem mudança. `scripts/check-docs.py`: "Integridade da documentação: OK".
## 10. Demonstração de que cada guarda reprova (convenção 15)

Para cada linha da tabela do `design.md`: reintroduzir o defeito, rodar o guarda, registrar aqui se
reprovou, com a mensagem e a contagem, **no componente indicado**. Só depois manter a correção.

- [x] 10.1 [apps/frontend] G1 rótulo: `tsc` e `McpServerTable.test`.
  Defeito: tirar `OAuthClientCredentials` de `authTypeLabels`. **Reprovou:** `tsc -b` com TS2741 em `authTypeLabels.ts(12,14)`; e `McpServerTable.test` 1 de 9 ("Unable to find an element with the text: OAuth (client credentials)").
- [x] 10.2 [apps/frontend] G2 seis orientações: `ConnectionTestResultAlert.test`.
  Defeito: a chave `OAuthClientRejected` renomeada no `Record` (com o `tsc` fora). **Reprovou:** 1 de 22, o caso `OAuthClientRejected` ("Unable to find an element with the text: Cliente recusado: …").
- [x] 10.3 [apps/frontend] G3 motivo desconhecido: `ConnectionTestResultAlert.test`.
  Defeito: sem o `?? NEUTRAL_FAILURE`. **Reprovou:** 1 de 22, "motivo que a tela não conhece…" ("Unable to find … Não foi possível conectar ao servidor MCP.").
- [x] 10.4 [apps/frontend] G4 nomes de fio: `mcpServersApi.test` e `McpServerForm.test`.
  Defeito no formulário: `oAuthTokenUrl` no `oauthPayload`. **Reprovou:** `McpServerForm.test` 3 de 97 (cadastro, Admin salva em branco, teste não salvo: "expected … to deeply equal …"). Defeito no cliente da API (G4b): o `POST` troca a chave por `oAuthTokenUrl`. **Reprovou:** `mcpServersApi.test` 1 de 5 ("expected [ 'oAuthTokenUrl', … ] to deeply equal [ 'oauthAudience', … ]").
- [x] 10.5 [apps/frontend] G5 opcional em branco: `McpServerForm.test`.
  Defeito: `oauthScope` sempre enviado. **Reprovou:** 2 de 97 ("expected … to not have property \"oauthScope\""; e o corpo do teste não salvo com 8 chaves em vez de 7).
- [x] 10.6 [apps/frontend] G6 aviso do Admin some: `McpServerForm.test`.
  Defeito: o aviso do Admin sem a condição do secret em branco. **Reprovou:** 2 de 97, o caso OAuth (G6) e o da #324 ("expect(element).not.toBeInTheDocument()").
- [x] 10.7 [apps/frontend] G7 Operador obrigado: `McpServerForm.test` e `McpServerEditPage.test`.
  Defeito: a obrigatoriedade do Operador devolvendo `null` com OAuth. **Reprovou:** `McpServerForm.test` 1 e `McpServerEditPage.test` 1, de 119 ("expected vi.fn() to not be called at all, but actually been called 1 times").
- [x] 10.8 [apps/frontend] G8 lista com "e": `oauthRebind.test`.
  Defeito: lista só com vírgula. **Reprovou:** 4 de 11, os casos de dois e de três itens.
- [x] 10.9 [apps/frontend] G9 comparação da API (`trim()` nativo): `oauthRebind.test`.
  Defeito: `trim()` nativo no client id. **Reprovou:** 1 de 11, "U+FEFF no fim do client id conta como mudança, como na API" ("expected null to be 'Mudou o client id.'").
- [x] 10.10 [apps/frontend] G10 teste bloqueado: `connectionTestMode.test`.
  Defeito: `connectionTestMode` ignorando a URL de token digitada. **Reprovou:** 1 de 21, "só a URL de token mudou…" ("expected 'saved' to be 'blocked'").
- [x] 10.11 [apps/frontend] G11 resultado some: `McpServerForm.test`.
  Defeito: a configuração testada sem o escopo. **Reprovou:** 1 de 97, "mudar o escopo depois de um teste limpa o resultado (G11)".
- [x] 10.12 [apps/frontend] G12 400 no campo: `McpServerForm.test`.
  Defeito: `oauthScope` fora de `testErrorFields`. **Reprovou:** 1 de 97 (G12: "toHaveAccessibleDescription" do Escopo).
- [x] 10.13 [apps/frontend] G13 sucesso só do OAuth: `ConnectionTestResultAlert.test`.
  Defeito: o sucesso do token para qualquer tipo. **Reprovou:** 2 de 22, o caso de hoje "exibe uma indicação de sucesso…" e "sucesso dos outros tipos não fala de token".
- [x] 10.14 [apps/frontend] G14 secret nunca exibido: `McpServerConfigCard.test`.
  Defeito: o card renderiza um campo `credential` que chegue no objeto. **Reprovou:** 1 de 12 ("expected … not to contain 'sentinela-do-secret'").
- [x] 10.15 [apps/frontend] G15 papel real: `McpServerEditPage.test`.
  Defeito: a página passa `keepsCredentialOnUrlChange={true}` sempre. **Reprovou:** 2 de 22, os casos do Operador (por `signInAsRole('operador')`) da #324 e do OAuth ("Unable to find an element by: [data-testid=\"url-change-warning\"]").
- [x] 10.16 [apps/frontend] G16 acordo do `resource` com a API (DP1): `oauthResource.test`. Defeito:
  devolver a Url sem o `URL` (só cortando query e fragmento). **Reprovou:** 8 de 21, entre eles as
  linhas copiadas da API (`HTTPS://MCP.Example.com:8443/mcp?api_key=x`, `:443`). Defeito G16b: sem a
  lista de caracteres concordantes. **Reprovou:** 4 de 21, os quatro casos de discordância
  ("expected 'https://xn--mcpo-ioax.example.com/mcp' to be null" e os outros três).

Cada defeito foi aplicado por um script que guarda o arquivo, roda o teste indicado e devolve o
arquivo como estava; `git status` limpo depois de cada rodada. Nenhum guarda passou com o defeito.

## 11. Conferência visual contra o protótipo (convenção 14)

Iterativa: cada correção muda o que fica visível, e a rodada recomeça no quadro corrigido. Nos dois
esquemas de cor (o protótipo só tem o claro; o escuro se confere por contraste e pelo `theme.ts`,
regra 7 do `PROTOTIPO.md`). Ambiente: `apps/frontend` do worktree contra a `apps/api` do `main`
(com `TZ=America/Sao_Paulo`), com um servidor de cada tipo cadastrado; nenhuma suíte rodando
durante a conferência.

**Ambiente desta rodada (30/11/2026):** `apps/api` deste worktree (o mesmo código do `main`
`f288f11`) com `TZ=America/Sao_Paulo`, contra um banco **separado** criado para a conferência,
`buteco_agents_conferencia_310` no Postgres local (de `template0`, porque o `template1` tem a
colação desatualizada), com as migrations aplicadas por `dotnet ef database update`; o banco de
dev `buteco_agents` estava em `20261102053419_AddUserAccessLinks`, sem a migration da #161, e não
foi tocado. Login com o primeiro Admin do bootstrap de desenvolvimento, e o cadastro da verificação
em 2 etapas com o código calculado do segredo, como `docs/development.md` descreve. `apps/frontend`
do worktree pelo `vite`. Chrome, janela 1502 × 812. O banco da conferência fica na máquina, para o
dono decidir.

**Evidência:** para cada estado, uma captura por esquema em
`rascunhos/conferencia/<quadro>-<estado>-<claro|escuro>.png`, e uma linha nesta tarefa com a data,
o estado, o resultado ("confere" ou a diferença) e, na diferença, a correção ou a divergência
registrada no `design.md`.

- [x] 11.1 [apps/frontend] **Parcial por decisão do dono (30/11/2026):** o conferido e o que foi para a homologação estão abaixo; a lista de homologação é `rascunhos/HOMOLOGACAO-310.md`. Quadro `Main`, nos estados dos ajustes:
  - `modo` Criar: tipo OAuth com os padrões; Basic e Corpo; `resource` ligado e desligado (caixa);
    `resultadoDoTeste` em cada um dos oito valores (Sucesso e os sete de falha), com os textos do
    quadro `Testes`;
  - `modo` Editar × `papel` Admin e Operador × `tipoSalvo` `OAuthClientCredentials`: sem mudança
    (nota do teste salvo); URL de token mudada; client id mudado; Url do servidor, URL de token e
    client id mudados (três itens); Admin com o secret digitado (aviso some);
  - `modo` Editar × `tipoSalvo` `BearerToken`, `CustomHeader` e `None`, trocando para OAuth; e
    `OAuthClientCredentials` trocando para cada um dos outros três.
  **Parcial.** Conferidos, sem diferença de texto contra o protótipo: `Criar` com OAuth e os
  padrões (`main-criar-oauth-topo-claro.jpg`, `main-criar-oauth-basic-resource-claro.jpg`); Corpo do
  pedido e `resource` desligado, com a barreira da DP3 (`main-criar-dp3-barreira-corpo-sem-resource-claro.jpg`);
  `Editar` × Admin × OAuth salvo: URL de token mudada, com o aviso e a nota do teste desabilitado
  (`main-editar-admin-url-de-token-aviso-escuro.jpg`, `main-editar-admin-teste-desabilitado-escuro.jpg`),
  e o secret digitado, com o aviso sumindo e o teste habilitado
  (`main-editar-admin-secret-digitado-aviso-some-escuro.jpg`). A caixa do token usa
  `--buteco-surface-subtle`, mais escura no claro que o `#faf9f8` do quadro: é a superfície da caixa
  do `CustomHeader` e do cabeçalho de tabela (precedente P11 da #168), confere.
  **Não conferidos nesta rodada, para a homologação:** `papel` Operador (o banco da conferência só
  tem o Admin do bootstrap; criar um Operador exige convite, senha pelo link e o cadastro da
  verificação em 2 etapas dele); Url do servidor e client id mudados, três itens; `tipoSalvo`
  `BearerToken`, `CustomHeader` e `None` trocando para OAuth, e OAuth trocando para os outros. Todos
  cobertos pelos testes dos grupos 6 e 7, com os textos inteiros.
- [x] 11.2 [apps/frontend] **Parcial por decisão do dono (30/11/2026):** o conferido e o que foi para a homologação estão abaixo; a lista de homologação é `rascunhos/HOMOLOGACAO-310.md`. Quadro `Erros`: o formulário do Operador com os erros da URL de token, do
  client id, do secret e do escopo (os de formato provocados pelo 400 real da API); e o bloco Admin
  com o 400 no campo do secret (provocado com uma sessão Admin cujo papel gravado foi rebaixado).
  **Não conferido, para a homologação:** o formulário do Operador (sem Operador no ambiente) e o
  bloco Admin com o 400 (exige rebaixar o papel gravado de um Admin com a sessão aberta). A barreira
  de obrigatoriedade apareceu na 11.1, com a mensagem do campo da URL de token. Cobertos pelos
  testes do grupo 6 (`McpServerEditPage.test`, 400 da API no campo do secret).
- [x] 11.3 [apps/frontend] Quadro `Testes`: os dez resultados, provocados contra endpoints de token
  de teste locais ou com servidores de exemplo, no formulário e no detalhe; o que não for
  provocável no ambiente é registrado como tal, com o motivo.
  **Parcial.** Provocados e conferidos: `TokenEndpointBlocked` (URL de token `169.254.169.254`,
  `testes-TokenEndpointBlocked-claro.jpg`); `TokenEndpointUnavailable` por rede (`127.0.0.1:9`,
  "a conexão com o servidor não foi estabelecida", `testes-TokenEndpointUnavailable-rede-claro.jpg`)
  e por DNS (`auth.invalid`, no re-teste do detalhe, `detalhe-retest-TokenEndpointUnavailable-dns-escuro.jpg`);
  `TokenRequestRejected` (`testes-TokenRequestRejected-claro.jpg`). **Atenção:** este último saiu
  porque `auth.exemplo.com`, o exemplo do protótipo, **resolve na internet e respondeu 400**; o
  pedido levou o client id de exemplo e um secret de teste gerado na hora, sem valor real. Depois
  disso, só `.invalid` e endereços locais. **Não provocáveis no ambiente local, para a
  homologação:** sucesso, `OAuthClientRejected`, `TokenResponseInvalid`, `AccessTokenRejected`,
  `HostUnreachable` e `RedirectRefused` do servidor MCP de um servidor OAuth, e o
  `TokenRequestRejected` com a frase do `resource`: exigem um servidor de autorização e um servidor
  MCP que respondam de propósito, e a guarda de destino recusa endereço privado para o servidor MCP.
  Os textos dos seis motivos estão nos testes do grupo 4.
- [x] 11.4 [apps/frontend] Quadro `Detalhe`: card completo; opcionais em branco com `resource`
  desligado; a coluna da listagem com os quatro tipos.
  **Feita:** card completo com opcionais vazios e `resource` desligado
  (`detalhe-oauth-opcionais-vazios-claro.jpg`; escopo preenchido, audiência "Nenhuma (o pedido de
  token vai sem audience)", "Não enviado", "Corpo do pedido", "Client secret" mascarado), no claro
  e no escuro (`detalhe-retest-…-escuro.jpg`), e a coluna da listagem com "OAuth (client
  credentials)" (`detalhe-lista-coluna-autenticacao-claro.jpg`). O caso com escopo e audiência
  vazios ao mesmo tempo e os quatro tipos na lista ficam nos testes do grupo 8.
- [x] 11.5 [apps/frontend] Largura: o formulário na largura do ponto de corte da 1.3, um pixel
  acima e um abaixo, sem título quebrado nem cartão órfão.

  **Feita:** com a largura do contêiner dos cartões forçada no navegador: 479px, uma coluna;
  480px e 481px, duas, nos dois grupos de cartões (tipo e forma de autenticação). Em 480px, o
  título ocupa 174px no cartão sem marca e 172px no marcado (a previsão da 1.3 era 171,67), em uma
  linha, sem transbordar; nenhum cartão órfão.
## 12. Regressão e suítes

- [x] 12.1 [apps/frontend] Suíte completa do frontend (`npx vitest run`), com o número medido e a
  carga da máquina conferida antes; número de suíte nunca de memória.
  **30/11/2026:** `npx vitest run`: **2970/2970 em 211 arquivos**, 211 s, carga da máquina 2,6 no início. Linha de base, antes do código: 2865/2865 em 208 arquivos. Diferença: +105 casos, +3 arquivos (`oauthRebind.test.ts`, `oauthResource.test.ts`, `OAuthTokenFlowPreview.test.tsx`).
- [x] 12.2 [apps/frontend] `npx tsc -b` e `npm run lint` sem erro.
  **30/11/2026:** `npx tsc -b` sem erro; `npm run lint` sem erro (igual à linha de base).
- [x] 12.3 [scripts] `python3 -B -m unittest discover -s scripts/tests`, com o número medido.
  **30/11/2026:** 12 de 12 (igual à linha de base).
- [x] 12.4 [todos] Escopo: `git diff --stat origin/main...HEAD -- . ':!apps/frontend' ':!openspec'
  ':!*.md'` sai vazio, e `git diff --stat origin/main...HEAD -- apps/frontend/src/features/mcp-servers/utils/urlChanged.ts`
  também (D6). As suítes de `apps/api` e `apps/workers` não mudam e não rodam.
  **30/11/2026:** os dois `git diff --stat` saem vazios.
- [x] 12.5 [todos] `openspec validate telas-mcp-oauth-client-credentials --strict`.

  **30/11/2026:** válida; 10 requisitos e 105 cenários no delta.
## 13. Fechamento (só com autorização do dono, em mensagem própria)

- [x] 13.1 [docs] Grupo 9 escrito antes do archive. **Conferido em 30/11/2026 contra o código final** (`apps/frontend` sem mudança desde `e61ebec`): o `02-HISTORICO_E_STATUS.md` registra a #310 entregue, a janela da #161 fechada, as DP1 a DP3 e a DP1-a, a conferência parcial com o que foi para a homologação, e a linha da 9.4; o `CHANGELOG.md` só em `[Unreleased]`. `scripts/check-docs.py`: OK.
- [x] 13.2 [docs] Archive com sync das specs. **Feito:** `openspec archive` arquivou a change como `2026-12-01-telas-mcp-oauth-client-credentials` (a data do relógio na hora do archive), com `mcp-server-catalog-ui` atualizada (+6, ~4, -0). Spec viva antes e depois: 10 → 16 requisitos, 92 → 136 cenários; nenhum cenário vivo sumiu (44 novos); as 28 linhas trocadas são as do `diff` da tarefa 0.5. `openspec validate --specs --strict`: 105 de 105.
- [x] 13.3 [git] Push da branch `feat/310-mcp-oauth-tela` e PR com `Closes #310`, sem etapa de
  versão; a issue vai para In review.
  **Feito em 30/11/2026:** push de `feat/310-mcp-oauth-tela` e o PR #333 para a `main`, com `Closes #310` (nenhuma outra issue em `Closes`); a #310 passou a In review. Sem merge.
