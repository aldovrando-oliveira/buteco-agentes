# Briefing para o protótipo: edição do tipo OAuth por papel (#161, depois da #324)

O que o dono precisa para montar a nova versão do protótipo desta change, com a regra
por papel da D-1 (`../design.md`, D6, redação de 30/11/2026). Os textos abaixo são a
proposta: os que valem são os da versão aprovada. Os quadros **não** foram editados.

## Base

- **Protótipo que muda:** o aprovado desta change, canvas
  https://claude.ai/artifact/LRznsvYJ5CspQVpxMts3PK, versão `1796010478-7690`, cópia
  nesta pasta (`PROTOTIPO.md`).
- **Quadros que mudam:** `Main` (o formulário interativo, em `Editar`) e `Erros`.
  `Testes`, `Detalhe` e o `canvas.json` (salvo a altura, se o `Erros` crescer) não mudam.
- **Mesmo padrão da #324** (protótipo `1796012808-76e5` do canvas
  https://claude.ai/artifact/GWnp8cCfVLBkRSf743tJxK): o aviso do Admin some quando o
  secret é digitado; o do Operador fica.
- **Ajuste novo no `Main`:** `papel` (`Admin`, padrão do quadro, e `Operador`), ao lado do
  `modo` e do `tipoSalvo` que já existem. Só tem efeito em `Editar` com `tipoSalvo`
  `OAuthClientCredentials`.
- **Sem o texto do achado:** os quadros mostram a regra, nunca o motivo dela.

## O que é "mudou"

Não muda: a `Url` do servidor MCP, a URL de token e o client id, cada um comparado como
texto, só sem os espaços das pontas. A lista do aviso é a de hoje: "a Url do servidor
MCP", "a URL de token" e "o client id"; dois itens unidos por "e", três por vírgula e
"e". Escopo, audiência, envio do `resource` e forma de autenticação não entram na lista
e mantêm o secret, para os dois papéis.

## Estados, com o tipo salvo `OAuthClientCredentials` mantido

### Admin

| situação | campo "Client secret" | aviso (amarelo, dentro do campo) | "Testar conexão" e nota |
|---|---|---|---|
| nada da lista mudou, secret em branco | opcional; "Deixe em branco para manter o client secret atual" | nenhum | habilitado; a nota do teste salvo de hoje (sem mudança) |
| **algo da lista mudou, secret em branco** | **opcional**; "Deixe em branco para manter o client secret atual" | **"Mudou <lista>. Ao salvar, o client secret salvo passa a ser usado com os valores novos. Para usar outro secret, informe-o abaixo."** | **desabilitado; "Com o client secret salvo, estas alterações só são testadas depois de salvar. Para testar agora, informe o client secret."** |
| algo da lista mudou, secret digitado | opcional | **nenhum** (o aviso some ao digitar) | habilitado; testa o que está digitado |
| algo da lista mudou, salvar em branco | — | o mesmo aviso | **salva** |

### Operador

| situação | campo "Client secret" | aviso | "Testar conexão" e nota |
|---|---|---|---|
| nada da lista mudou, secret em branco | opcional (como hoje) | nenhum | habilitado; a nota do teste salvo (como hoje) |
| **algo da lista mudou, secret em branco** | obrigatório (como hoje) | **"Mudou <lista>. Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca mantendo o salvo."** | desabilitado; "Para testar esta alteração, informe o client secret." (como hoje) |
| algo da lista mudou, secret digitado | obrigatório | **o mesmo aviso, que continua** | habilitado; testa o que está digitado (como hoje) |
| algo da lista mudou, salvar em branco | erro no campo: "Informe o client secret de novo para salvar esta alteração." (como hoje) | o mesmo aviso | não salva (como hoje) |

Em negrito, o que muda em relação à `1796010478-7690`. Para o Operador, muda só a frase
final do aviso.

## Erro raro: a tela tratou como Admin e a API recusou

Um Admin rebaixado vê a tela do Admin até a sessão renovar. Se ele salvar com algo da
lista mudado e o secret em branco, a API responde 400 em `credential`, e a tela mostra
no campo a mensagem da API (proposta, `../design.md`, D-1):

> "Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de
> servidor, outra URL de token ou outro cliente."

## Quadros sugeridos

- `Main`: o ajuste `papel`, com os estados das duas tabelas.
- `Erros`: o bloco de hoje ("Mudou a URL de token e o client id…") passa a ser do
  Operador, com a frase nova; um bloco novo "Admin — a API recusou a troca", com o aviso
  do Admin e a mensagem acima como erro do campo. Os demais erros do quadro (URL de token
  sem https, client id vazio, escopo com aspas) não mudam.

## O que não muda

- A troca de **tipo** para OAuth, para os dois papéis: o aviso de troca de tipo da #168,
  o secret obrigatório e o teste desabilitado.
- O modo `Criar`, os campos, a caixa "como o token é obtido e enviado", as orientações e
  as linhas de detalhe do `Testes`, e o `Detalhe`.
- A nota do teste salvo, quando nada da lista mudou.
