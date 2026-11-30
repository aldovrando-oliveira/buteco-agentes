# Briefing para o protótipo: troca da Url por papel na edição de servidor MCP (#324)

O que o dono precisa para montar a nova versão do protótipo desta change. As decisões
estão no `../design.md` (D4, D5 e D11); este arquivo só junta o que a tela mostra. Os
textos abaixo são a proposta: os que valem são os da versão aprovada.

## Base

- **Protótipo que muda:** o aprovado da #316, canvas
  https://claude.ai/artifact/GWnp8cCfVLBkRSf743tJxK, versão `1795581103-b5ce`, cópia
  em `openspec/changes/archive/2026-11-25-mcp-edicao-servidor-url/design/` (quadros
  `Main`, `Erros` e `Testes`).
- **Só o formulário de edição muda.** O seletor continua com três tipos (Nenhuma,
  Bearer Token, Token em header customizado). O tipo OAuth fica para a #161, que
  aplica a mesma regra depois desta change e pede a versão do protótipo dela.
- **Ajuste novo no `Main`:** `papel` (`Admin` / `Operador`), ao lado do `tipoSalvo`
  que já existe. A Url salva continua `https://mcp.exemplo.com/mcp`, e os botões de
  exemplo da Url continuam (salva, outro host, outra porta, outro caminho, salva com
  espaço no fim).
- **Sem o texto do achado:** os quadros mostram a regra, nunca o motivo de segurança.

## O que é "mudou a Url"

Não muda: a Url inteira, comparada como texto, só sem os espaços das pontas. Com a Url
salva com espaço no fim, nenhum aviso aparece, para os dois papéis.

## Estados por papel, com o tipo salvo mantido

### Admin, Bearer Token

| situação | campo "Credencial" | aviso (amarelo, dentro do campo, acima da caixa) | "Testar conexão" e nota |
|---|---|---|---|
| Url salva, credencial em branco | opcional; "Deixe em branco para manter a credencial atual." | nenhum | habilitado; "Sem digitar a credencial, o teste usa a configuração salva deste servidor." |
| **outra Url, credencial em branco** | **opcional**; "Deixe em branco para manter a credencial atual." | **"Mudou a Url do servidor MCP. Ao salvar, a credencial salva passa a ser usada na Url nova. Para usar outra credencial, informe-a abaixo."** | **desabilitado; "Com a credencial salva, a Url nova só é testada depois de salvar. Para testar agora, informe a credencial."** |
| outra Url, credencial digitada | opcional | **nenhum** (o aviso some ao digitar) | habilitado; testa o que está digitado, sem nota |
| outra Url, salvar em branco | — | o mesmo aviso | salva; a tela vai para o detalhe |

### Admin, Token em header customizado

| situação | campo "Token" | aviso | "Testar conexão" e nota |
|---|---|---|---|
| Url salva, token em branco | opcional; "Deixe em branco para manter a credencial atual." | nenhum | habilitado; "Sem digitar a credencial, o teste usa a configuração salva deste servidor, inclusive o nome do header: uma alteração no nome só é testada depois de salvar." |
| **outra Url, token em branco** | **opcional** | **"Mudou a Url do servidor MCP. Ao salvar, o token salvo passa a ser usado na Url nova. Para usar outro token, informe-o abaixo."** | **desabilitado; "Com o token salvo, a Url nova só é testada depois de salvar. Para testar agora, informe o token."** |
| outra Url, token digitado | opcional | **nenhum** | habilitado; testa o que está digitado |
| outra Url, salvar em branco | — | o mesmo aviso | salva; a tela vai para o detalhe |

### Operador, Bearer Token

| situação | campo "Credencial" | aviso | "Testar conexão" e nota |
|---|---|---|---|
| Url salva, credencial em branco | opcional (como hoje) | nenhum | habilitado; nota do teste salvo (como hoje) |
| **outra Url, credencial em branco** | obrigatório (como hoje) | **"Mudou a Url do servidor MCP. Informe a credencial de novo: a credencial salva não é reaproveitada com outra Url. Sem a credencial, um Admin pode fazer esta troca mantendo a salva."** | desabilitado; "Para testar esta alteração, informe a credencial." (como hoje) |
| outra Url, credencial digitada | obrigatório | **o mesmo aviso, que continua** (como hoje) | habilitado; testa o que está digitado (como hoje) |
| outra Url, salvar em branco | erro no campo: "Informe a credencial de novo para salvar esta alteração." (como hoje) | o mesmo aviso | não salva (como hoje) |

### Operador, Token em header customizado

| situação | campo "Token" | aviso | "Testar conexão" e nota |
|---|---|---|---|
| **outra Url, token em branco** | obrigatório (como hoje) | **"Mudou a Url do servidor MCP. Informe o token de novo: o token salvo não é reaproveitado com outra Url. Sem o token, um Admin pode fazer esta troca mantendo o salvo."** | desabilitado; "Para testar esta alteração, informe o token." (como hoje) |
| outra Url, token digitado | obrigatório | o mesmo aviso, que continua | habilitado |
| outra Url, salvar em branco | erro no campo: "Informe o token de novo para salvar esta alteração." (como hoje) | o mesmo aviso | não salva |

Em negrito, o que muda em relação à `1795581103-b5ce`.

## Erro raro: a tela tratou como Admin e a API recusou

Um Admin rebaixado vê a tela do Admin até a sessão renovar (`../design.md`, D4). Se ele
salvar a troca de Url em branco, a API responde 400 em `credential`, e a tela mostra no
campo a mensagem da API, que não muda:

> "A Url do servidor MCP mudou. Informe a credencial de novo: a credencial salva não é
> reaproveitada com outra Url."

Sugestão de quadro: um bloco novo no `Erros`, "Admin — a API recusou a troca", com o
aviso do Admin e a mensagem acima como erro do campo.

## O que não muda

- A troca de **tipo**, para os dois papéis: o aviso "O tipo mudou de … para …. Informe a
  credencial nova: a credencial salva era do tipo anterior e não é reaproveitada.", a
  credencial obrigatória e o teste desabilitado com "Para testar o tipo novo, informe a
  credencial nova.". Com o tipo e a Url trocados juntos, só o aviso de tipo.
- A troca para Nenhuma: "Ao salvar, a credencial atual (…) é apagada. Ela não fica
  guardada sem uso.".
- A Url salva com espaço nas pontas: nenhum aviso.
- O cadastro, o detalhe, a lista e os resultados do teste de conexão.
- A caixa "Como a credencial sai em cada requisição ao servidor", do Token em header
  customizado.

## Quadros sugeridos

- `Main` (interativo): o ajuste `papel`, com os quatro estados de cada tabela acima.
- `Erros`: os dois blocos de hoje (Operador, Bearer e Token, salvar em branco com outra
  Url), com a frase nova do aviso, e o bloco novo do Admin recusado pela API.
- `Testes`: os blocos de hoje (que passam a ser do Operador), mais "Admin — outra Url,
  credencial em branco" e "Admin — outra Url, token em branco", com as notas do Admin.

## O que fica para a #161

O protótipo da #161 (canvas https://claude.ai/artifact/LRznsvYJ5CspQVpxMts3PK, versão
`1796010478-7690`) também muda com esta regra: o aviso composto da edição, o client
secret obrigatório e o "Testar conexão" desabilitado quando muda a Url do servidor, a
URL de token ou o client id (`Main` e `Erros`). Os textos dele são decididos na #161,
quando ela reescrever a D-1 pela regra por papel (portão 0.11 da #161).
