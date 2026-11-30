# Briefing para o protótipo: mudança de endereço na edição de servidor MCP (#316)

> **Registro do pedido.** Este briefing descreve a regra pela **origem** da URL, da
> primeira redação. O dono a revisou para a **URL inteira** (`../design.md`, D1), e o
> protótipo aprovado é a versão `1795581103-b5ce` (`PROTOTIPO.md`). Vale o design.

O que o dono precisa para montar o protótipo desta change. As decisões estão no
`../design.md` (D1 a D6); este arquivo só junta o que a tela mostra.

## Base

- **Protótipo de referência:** o aprovado da #168, canvas
  https://claude.ai/artifact/2apwGhmPQCwYWKc8i9DFEy, versão `1792295069-a164`, cópia
  em `openspec/changes/archive/2026-10-18-frontend-mcp-autenticacao-header-customizado/design/`.
  Esta change mexe **só no formulário de edição**. Ela vem antes da #161 e da #310,
  então o seletor continua com **três** tipos (Nenhuma, Bearer Token, Token em
  header customizado), como na #168.
- **Coerência com a #161:** o aviso usa a forma do aviso composto aprovado no
  protótipo da #161 (versão `1795574848-e59e`): "Mudou <lista>." seguido de
  "Informe … de novo: … não é reaproveitad… com outro servidor …". Aqui a lista tem
  um item só, "o endereço do servidor MCP". Quando a #310 trouxer o tipo OAuth, as
  duas telas falam a mesma língua.
- **Sem o texto do achado:** os quadros mostram a regra ("o endereço mudou, informe
  a credencial de novo"), nunca o motivo de segurança. O protótipo é privado, mas a
  cópia vai para o repositório no PR.

## O que é "mudou o endereço"

A origem da Url: esquema, host e porta efetiva (`../design.md`, D1 e D2). Exemplos
para os quadros, com a Url salva `https://mcp.exemplo.com/mcp`:

| Url digitada | mudou o endereço? |
|---|---|
| `https://outro.exemplo.com/mcp` | sim (host) |
| `https://mcp.exemplo.com:8443/mcp` | sim (porta) |
| `http://mcp.exemplo.com/mcp` | sim (esquema) |
| `https://mcp.exemplo.com/v2/mcp?x=1` | não (só caminho e query) |
| `https://MCP.Exemplo.com:443/mcp` | não (caixa e porta padrão) |

## Estados afetados do formulário de edição

Cada estado vale para os dois tipos com credencial. O vocabulário muda com o tipo:
"credencial" no Bearer Token, "token" no Token em header customizado.

| # | estado | Bearer Token | Token em header customizado |
|---|---|---|---|
| E1 | Url com outro endereço, tipo mantido, credencial em branco | aviso dentro do campo "Credencial" (acima da caixa, como o aviso de troca de tipo da #168); asterisco no campo; "Testar conexão" desabilitado com a nota | idem, no campo "Token" |
| E2 | E1 e o usuário clica em "Salvar alterações" | erro no campo, nenhuma requisição | idem |
| E3 | E1 e o usuário digita a credencial | o aviso continua; o asterisco continua; o erro some; "Testar conexão" habilitado, testando o que está digitado | idem |
| E4 | Url só com outro caminho ou query, tipo mantido, credencial em branco | **sem aviso**; o campo mantém "Deixe em branco para manter a credencial atual"; a nota do teste salvo de hoje | idem, com a nota de hoje do `CustomHeader` ("inclusive o nome do header…") |
| E5 | tipo mudou **e** Url com outro endereço | só o aviso de troca de tipo da #168, sem o de endereço; o resto como na #168 | idem |
| E6 | tipo `None` salvo e mantido, Url com outro endereço | nada muda (não há credencial) | — |
| E7 | a API recusa um caso que a tela não avisou (ver "Caso que a tela não pega") | o 400 aparece no campo "Credencial", com a mensagem da API | idem, no campo "Token" |

## Textos exatos

| onde | Bearer Token | Token em header customizado |
|---|---|---|
| aviso dentro do campo (E1, E3) | "Mudou o endereço do servidor MCP. Informe a credencial de novo: a credencial salva não é reaproveitada com outro servidor." | "Mudou o endereço do servidor MCP. Informe o token de novo: o token salvo não é reaproveitado com outro servidor." |
| erro do campo ao salvar em branco (E2) | "Informe a credencial de novo para salvar esta alteração." | "Informe o token de novo para salvar esta alteração." |
| nota do "Testar conexão" desabilitado (E1, E2) | "Para testar esta alteração, informe a credencial." | "Para testar esta alteração, informe o token." |
| erro vindo da API (E7) | "O endereço do servidor MCP mudou. Informe a credencial de novo: a credencial salva não é reaproveitada com outro servidor." | a mesma (a API não usa "token") |
| descrição do campo enquanto vale o aviso (E1 a E3) | "Enviada cifrada (AES-GCM) e nunca retorna na API." (a de hoje para credencial obrigatória) | idem |
| placeholder enquanto vale o aviso | "Credencial de acesso" (o de hoje para credencial obrigatória) | idem |

## Caso que a tela não pega

Uma Url com barra invertida (`https:\\outro.exemplo.com\mcp`) o navegador lê como
`https://outro.exemplo.com/mcp`, e a API não a lê como URL (`../design.md`, V3).
A tela pode não avisar, e a API recusa com o 400 do E7. Um quadro opcional, para
mostrar onde a mensagem aparece.

## O que **não** muda em relação ao protótipo da #168

- O seletor de tipo em três cartões com radio, com títulos e descrições.
- O campo "Nome do header", a caixa "Como a credencial sai em cada requisição ao
  servidor" e as regras dela.
- O aviso de troca de tipo ("O tipo mudou de … para …. Informe a credencial nova:
  …") e o aviso de troca para Nenhuma ("Ao salvar, a credencial atual (…) é
  apagada…").
- A nota "Para testar o tipo novo, informe a credencial nova." na troca de tipo.
- A nota do teste salvo ("Sem digitar a credencial, o teste usa a configuração
  salva deste servidor…").
- O cadastro, o detalhe, a tabela e os resultados do teste de conexão.
- A mudança do nome do header continua mantendo o token, sem aviso
  (`../design.md`, D7).

## Quadros sugeridos

1. **Formulário de edição, interativo:** os ajustes `tipoSalvo` (Bearer Token, Token
   em header customizado, Nenhuma) e a Url editável, cobrindo E1 a E6.
2. **Erros ao salvar:** E2 e E7, para os dois tipos.
3. **Teste de conexão:** E1 (desabilitado com a nota), E3 (habilitado) e E4 (nota
   do teste salvo), para os dois tipos.
