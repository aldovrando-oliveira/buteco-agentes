**Issue:** #348

## Why

Fatia 7 das Ferramentas REST (#340). O `apps/api` já tem tudo o que a operação precisa: cadastro, edição,
exclusão e prévia (#343), a recusa do renomeio que colide num agente (#344), a reconferência na execução (#345) e o
"Testar" (#346). A #347 pôs no painel o catálogo da Ferramenta, mas os endpoints continuam só pela API: o operador não
cadastra uma função, não vê o que o modelo recebe e não testa antes de vincular. Sem esta change, a Ferramenta no
painel fica pela metade, e a #347 só vai para produção junto com ela (decisão do dono).

**O princípio:** a tela não recalcula o que a API faz. A prévia vem da rota de prévia, o teste vem da rota de teste,
e as validações de path, nome da função, parâmetros e body são da API. A tela antecipa só o trivial (vazio,
obrigatório), e o erro que vale é o da API, no campo certo. Assim o operador vê exatamente o que a lib produz (R7).

## What Changes

- **Tabela de endpoints no detalhe da Ferramenta** (`/http-tools/{id}`), a partir de `GET
  /http-tools/{id}/operations`, para os três papéis: verbo, função (link para o editor, para Admin e Operador), path,
  parâmetros do modelo, valores fixos (o secreto como `••••`), "Confirmar com o contato" quando marcado e os agentes
  que usam o endpoint (derivado de `GET /agents`, o `httpTools` da #344). "+ Novo endpoint" para Admin e Operador.
  "Importar de OpenAPI" fica fora (fase 2), sem botão desabilitado.
- **Editor de endpoint** (criar em `/http-tools/{id}/operations/new`, editar em
  `/http-tools/{id}/operations/{operationId}/edit`), Admin e Operador, com as ações do formulário no fim, à esquerda
  ("Cadastrar"/"Salvar", "Cancelar"), e no cabeçalho, à direita, "O que o agente vê" (neutro), "Testar" (contorno
  azul) e, na edição, "Excluir" (contorno vermelho). Seções:
  - **Requisição:** verbo (GET, POST, PUT, PATCH) e path, com as etiquetas das variáveis do path ("`{x}` declarado"
    ou a falta) e o erro de path da API;
  - **Função:** nome (com a regra na ajuda) e descrição para o modelo, obrigatória, com a ajuda "diga do que trata e
    do que não trata";
  - **Parâmetros** de path, query e header numa tabela editável: nome, onde, tipo, quem preenche (Modelo ou Fixo),
    obrigatório (sempre no path), descrição ou valor fixo, e "Secreto" no valor fixo. O segredo gravado nunca volta:
    o campo mostra "Gravado · digite para trocar";
  - **Body**, só em POST, PUT e PATCH: árvore editável (string, integer, number, boolean, enum, object, array de
    objeto, array de string), com enum, mínimo, tamanho máximo, obrigatório e descrição por campo, "+ campo dentro" em
    objeto e remoção em cascata. A ordem na tela é a ordem enviada, a gravada (coluna `json`, #343) e a que o modelo
    vê;
  - **Efeitos e limites:** "Incluir na descrição: pedir confirmação ao contato antes de chamar", com a ajuda "o
    modelo pode ignorar; não é uma trava" (V6); timeout (1 a 30 s) e limite da resposta (1.000 a 20.000) opcionais,
    com o padrão da Ferramenta.
- **Erros da API no campo:** `400` em `method`, `path`, `functionName`, `functionDescription`, `timeoutSeconds`,
  `responseMaxCharacters`, `parameters[i].campo` e `body` vão ao campo; o `409` de unicidade aparece com o `title`
  da API; o `400` de renomeio que colide num agente (#344) aparece no campo do nome, com os agentes afetados.
- **Modal "O que o agente vê"**, do rascunho, antes de salvar (`POST /http-tools/{id}/operations/preview`): o JSON
  exato da função vindo da API, um resumo (parâmetros do modelo, valores fixos, campos no body, tamanho em
  caracteres) e "Fica na ferramenta" (verbo, URL montada, valores fixos com o secreto mascarado, credencial pelo
  tipo). Não promete o nome final (o dedupe pode renomear) nem que a função esteja no agente.
- **Modal "Testar"**, do rascunho (`POST /http-tools/{id}/operations/test` ou `…/{operationId}/test`): para POST,
  PUT e PATCH, o aviso e a caixa "Entendo que esta chamada cria ou altera dados de verdade", sem a qual "Executar"
  fica desabilitado e nenhuma chamada é feita. Argumentos em formulário (montado da função que a prévia devolve) ou
  em JSON. Resultado com a faixa de status, "Requisição enviada", "Resposta da API" e "O que volta para o modelo",
  com a nota de cada desfecho (no 5xx o operador vê o corpo, e o modelo recebe o texto fixo).
- **Exclusão** real (#343), do editor, com modal que lista os agentes vinculados, porque o vínculo some junto.
- **Acordo dos desfechos do "Testar"**: teste no `apps/api` que lê a união e o `Record` reais da tela e compara com o
  que a API serializa de `HttpToolOperationTestOutcome`, no molde do `HttpToolFailureReasonWireAgreementTests`; entra
  no `scripts/selecionar-testes.py` como acréscimo A7.
- **Segredo gravado na edição**: a tela nunca recebe nem mostra o valor ("Gravado · digite para trocar"); salvar sem
  tocar no campo manda "manter" (o parâmetro secreto sem a chave `fixedValue`, como o `PUT` da #343 já entende),
  nunca um valor vazio; desmarcar "Secreto", passar de Fixo para Modelo ou remover a linha descarta o segredo de
  propósito, com o aviso "Descartar valor secreto?" antes de salvar. Um teste no `apps/api` envia o corpo real que a
  tela manda (fixture compartilhado) e confere pela rota de teste que o segredo continua valendo; entra no seletor
  como acréscimo A8.
- **Os motivos que tiram uma função da execução** (#345) não são mostrados como estado: a API não os expõe, e a tela
  não afirma o que não sabe. Ela diz, na prévia, de que condições depende a função chegar ao agente, e deixa à
  validação da API, ao prever, testar ou salvar, apontar o que hoje a execução recusaria.

Fora: "Importar de OpenAPI" (fase 2) e a aba Ferramentas do agente (#349). Nenhuma mudança de comportamento no
`apps/api`, no `apps/workers` nem em `libs/`: só o teste de acordo e o seletor.

## Capabilities

### New Capabilities

- `http-tool-operation-ui`: as telas das operações no `apps/frontend`: a tabela de endpoints do detalhe, o editor
  (criar e editar, parâmetros, segredo, árvore do body, efeitos e limites), os erros da API no campo, a exclusão, os
  modais "O que o agente vê" e "Testar", e o acordo dos desfechos do teste com a API.

### Modified Capabilities

- `http-tool-catalog-ui`: o detalhe da Ferramenta ganha a tabela de endpoints; o propósito deixa de dizer que as
  operações são de outra issue; "Botões dizem a ação" ganha os botões da operação e a exceção "Novo endpoint".
- `panel-roles`: as rotas do editor de endpoint na guarda de Admin e Operador; o que o Leitor não vê no detalhe da
  Ferramenta ("Novo endpoint" e o link para o editor).

## Impact

- **apps/frontend:** `features/http-tools` (tipos, cliente e hooks das operações, prévia e teste; a tabela; o
  editor, a árvore do body, a tabela de parâmetros; os modais; as páginas do editor; textos dos desfechos), rotas em
  `app/routes.tsx` e `app/routeRoles.ts`, o `HttpToolDetailPage` com o card de endpoints.
- **apps/api:** só teste (`HttpToolOperationTestOutcomeWireAgreementTests`), sem mudança de código de produção.
- **scripts:** acréscimos A7 e A8 em `scripts/selecionar-testes.py` e nos testes do seletor.
- **docs:** `docs/conventions.md`, `docs/development.md` (A7, A8), `docs/inventario-testes.md`, `02` e `CHANGELOG` no
  fechamento.
- **Sem migração, sem dependência nova, sem referência entre apps.**
