# Protótipo: mudança da Url na edição de servidor MCP (#316)

**Fonte:** canvas https://claude.ai/artifact/GWnp8cCfVLBkRSf743tJxK.

**Versão aprovada:** `1795581103-b5ce`, aprovada pelo dono em 25/11/2026. Lida em
25/11/2026 pela ação `read` do Artifact (`paths`), que informou essa versão. A
versão lida era a aprovada; nenhuma mais nova foi usada.

**Versão anterior, substituída:** `1795578851-f777`, aprovada e substituída em
25/11/2026. Ela avisava só na mudança da **origem** da Url (esquema, host e porta),
e o dono revisou a regra para a **Url inteira** (`../design.md`, D1). A versão nova
avisa em qualquer mudança da Url, troca os textos de "endereço" por "Url", tira do
quadro de erros os dois blocos do caso em que a API recusava sem a tela avisar
(que deixou de existir, D2), e troca no quadro de testes "só caminho ou query" por
"Url inalterada". Os sha256 dela estão no fim deste arquivo.

**Pedido:** o protótipo foi montado pelo dono a partir de `BRIEFING-PROTOTIPO.md`,
que fica nesta pasta como registro do pedido (com a regra da primeira redação).

**Cópia:** os três quadros e o `canvas.json` da versão aprovada foram copiados sem
edição para esta pasta, substituindo os da versão anterior. Os sha256 abaixo foram
conferidos na cópia (`shasum -a 256`) e batem com os que o dono informou na
aprovação. Esta cópia é o que sobrevive ao archive; o canvas pode mudar depois. O
`support.js` que os `.dc.html` carregam é do runtime do canvas, não do protótipo, e
**não** foi copiado: abertos fora do canvas, os quadros não renderizam a parte
interativa.

| arquivo | quadro no canvas | sha256 |
|---|---|---|
| `Main.dc.html` | Formulário de edição — mudança da Url (interativo), 1280 × 1180 | `ead0529d43a857a62a5bc208b620af5a2bad7866794ee41b082edadd954c596c` |
| `Erros.dc.html` | Erros ao salvar, 760 × 740 | `05b4a5374d705a827be8247d823101f81634ebb4934b997e70f36c0ac446e786` |
| `Testes.dc.html` | Testar conexão, 760 × 1180 | `8e279ef8b8a54491b1a61b49d088cf035ef3a77a78a740685227427fbe4034d2` |
| `canvas.json` | posição e título dos quadros | `5d40ff907d534fa1c9426f6ffc94c2c3f07780f8dd66639196e3b9ec79512718` |

`Main.dc.html` é interativo. O ajuste `tipoSalvo` (Bearer Token, Token em header
customizado, Nenhuma) escolhe o servidor salvo. A Url salva é sempre
`https://mcp.exemplo.com/mcp`. Os botões "Exemplos para o protótipo" sob o campo Url
trocam a Url por: salva, outro host, outra porta, outro caminho, e salva com espaço
no fim.

## Requisitos de entrada

- Só o formulário de edição muda. O seletor continua com três tipos, como na #168.
- O aviso aparece em qualquer mudança da Url, e não aparece com a Url salva com
  espaço nas pontas.
- O aviso fica dentro do campo de credencial, acima da caixa, no mesmo lugar e na
  mesma forma do aviso de troca de tipo da #168.
- Nenhum quadro traz o motivo de segurança.

## Decisões do dono, já fechadas

1. **A regra é a Url inteira** (`../design.md`, D1): qualquer mudança, só sem os
   espaços das pontas.
2. **Os textos, por tipo, como estão nos quadros** (`../design.md`, D6):
   - aviso: "Mudou a Url do servidor MCP. Informe a credencial de novo: a credencial
     salva não é reaproveitada com outra Url." e, no Token em header customizado,
     "Mudou a Url do servidor MCP. Informe o token de novo: o token salvo não é
     reaproveitado com outra Url.";
   - erro ao salvar em branco: "Informe a credencial de novo para salvar esta
     alteração." / "Informe o token de novo para salvar esta alteração.";
   - nota do teste desabilitado: "Para testar esta alteração, informe a
     credencial." / "Para testar esta alteração, informe o token.";
   - 400 da API: "A Url do servidor MCP mudou. Informe a credencial de novo: a
     credencial salva não é reaproveitada com outra Url." (não aparece em quadro:
     com a mesma regra nos dois lados, a tela avisa antes).
3. **O aviso dentro do campo de credencial.**
4. **A precedência do aviso de troca de tipo:** quando o tipo e a Url mudam juntos,
   só o aviso de troca de tipo aparece.
5. **O aviso continua visível depois de a credencial ser digitada**, com o
   asterisco; o erro some, e o "Testar conexão" é habilitado.

**O que o protótipo assumiu e o design decide:** a comparação do quadro
(`url.trim() !== savedUrl`) apara só o valor digitado e usa o `trim()` nativo. O
design apara os dois lados com uma lista explícita (`../design.md`, D2 e V10). Nos
exemplos do quadro, o resultado é o mesmo.

## Regras de uso (as da #168, com o escopo desta change)

1. **Fonte e cópia.** Esta pasta.
2. **O protótipo define composição e comportamento, não a identidade visual.**
   Cor, tipografia, raio, sombra e espaçamento vêm de `apps/frontend/src/theme.ts`
   e dos componentes Mantine. Os hex e px dos `.dc.html` são aproximações. Nenhum
   valor é copiado do protótipo para o código.
3. **Componentes reais, nunca imitação.** O aviso é o mesmo `Alert` do aviso de
   troca de tipo de hoje (`McpServerForm.tsx`, `typeChangeWarning`), no mesmo
   `inputContainer`.
4. **A validação não é duplicada no frontend.** A tela decide o aviso com o
   `urlChanged` do D2, e a recusa é da API.
5. **O que é simulação no protótipo não vira produto:** os botões "Exemplos para o
   protótipo", "Conexão bem-sucedida (simulada no protótipo)", "Alterações salvas
   (protótipo: nada é gravado)", o alerta de resumo no topo do formulário, os nomes
   e URLs de exemplo, e o ajuste `tipoSalvo`.
6. **Divergência é decisão registrada.** Tabela "Divergências do protótipo" no
   `../design.md`.
7. **Conferência visual quadro a quadro**, nos dois esquemas, iterativa (tarefa
   3.6, convenção 14). O protótipo só tem o tema claro; o escuro se confere por
   contraste e pelo `theme.ts`.
8. **Escopo:** os três tipos de hoje, só no formulário de edição. Nada da #161 nem
   da #310.

## Comportamento lido no `Main.dc.html` (referência para a conferência)

| situação | o que o quadro faz |
|---|---|
| Url salva (ou salva com espaço no fim), tipo mantido, credencial em branco | placeholder e descrição "Deixe em branco para manter a credencial atual"; nota "Sem digitar a credencial, o teste usa a configuração salva deste servidor" (com `CustomHeader`, mais ", inclusive o nome do header: uma alteração no nome só é testada depois de salvar.") |
| Url diferente (outro host, outra porta, outro caminho), tipo mantido | aviso dentro do campo, acima da descrição; asterisco; descrição "Enviada cifrada (AES-GCM) e nunca retorna na API."; placeholder "Credencial de acesso"; "Testar conexão" desabilitado com "Para testar esta alteração, informe a credencial." / "… informe o token." |
| Url diferente e salvar em branco | erro "Informe a credencial de novo para salvar esta alteração." / "Informe o token de novo …"; borda de erro; alerta de resumo no topo |
| Url diferente e credencial digitada | o aviso e o asterisco continuam; o erro some; "Testar conexão" habilitado |
| tipo mudou e Url diferente | só o aviso de troca de tipo ("O tipo mudou de … para …. Informe a credencial nova: …"); erro "Informe a credencial nova para o tipo …"; nota "Para testar o tipo novo, informe a credencial nova." |
| tipo `None` salvo e mantido, Url diferente | sem campo de credencial, sem aviso |
| troca para `None` (salvo com credencial) | o aviso da #168 "Ao salvar, a credencial atual (…) é apagada. Ela não fica guardada sem uso." |
| comparação | `url.trim() !== savedUrl` |
| `Erros.dc.html` | Bearer Token com outro host e Token em header customizado com outro caminho, os dois com o aviso, o asterisco, a descrição de obrigatória e o erro do campo |
| `Testes.dc.html` | outra Url com a credencial em branco (desabilitado com a nota, nos dois tipos); outra Url com a credencial digitada (habilitado); Url inalterada (nota do teste salvo, nos dois tipos) |

## Versão substituída, para registro

| arquivo | sha256 da `1795578851-f777` |
|---|---|
| `Main.dc.html` | `5693177d7b5f716c3fa9747ad770664f534aabbe914f66e0efbad31aab48c9ae` |
| `Erros.dc.html` | `cb3884ad1fc9ded34b25dcbcb0f8273fd6a0dc01e23338353086c68953f9e904` |
| `Testes.dc.html` | `4f62d8129a0049f784b7f09b63aeedf2dd50853f5db5633d81de54ec0b32bd2c` |
| `canvas.json` | `c08d1984b25bd1c92a4753bb894294ed136a7d4d5c4e296b9d4003e920684708` |
