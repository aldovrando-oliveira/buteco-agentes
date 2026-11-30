# Protótipo: tipo de autenticação OAuth (client credentials) (#161, #310)

**Fonte:** canvas https://claude.ai/artifact/LRznsvYJ5CspQVpxMts3PK.

**Versão aprovada:** `1796015944-5763`, aprovada pelo dono em 30/11/2026. Lida em
30/11/2026 pela ação `read` do Artifact (`paths`), que informou a versão
`1796015983-04ff`, posterior à aprovada. Os cinco arquivos lidos têm exatamente os
sha256 que o dono informou na aprovação da `1796015944-5763`: o conteúdo copiado é o
aprovado, e a diferença de número de versão fica registrada para o dono conferir.

**Quinta versão, substituída:** `1796010478-7690`, aprovada e substituída em
30/11/2026. Motivo: a D-1 passou a depender do papel (#324; `../design.md`, D6). A
versão aprovada acrescenta ao `Main` o ajuste `papel` (Admin, padrão, e Operador, com
efeito em `Editar` de um servidor OAuth salvo), o aviso do Admin (que some quando o
secret é digitado), o secret opcional e a nota de teste do Admin, e a frase final nova
no aviso do Operador; o `Erros` (856 × 1760) passa a ser o formulário do Operador, com a
frase nova, e ganha o bloco "Admin — a API recusou a troca". Mudaram `Main.dc.html`,
`Erros.dc.html` e `canvas.json` (só a altura do quadro de erros).

**Quarta versão, substituída:** `1795581104-4050`, aprovada em 25/11/2026 e
substituída em 30/11/2026. Motivo: as três decisões do dono sobre a revisão contra
o S2 (`../design.md`, D8 e D12) mudaram texto de tela. A versão aprovada acrescenta
o quadro de `TokenEndpointBlocked` (o sexto motivo), um segundo quadro de
`TokenEndpointUnavailable` com causa de rede no vocabulário do S2 (DNS), o quadro de
`RedirectRefused` para o servidor MCP de um servidor OAuth, o detalhe de
`HostUnreachable` com o texto fixo do S2, e passa as linhas de detalhe de todos os
motivos ao formato das mensagens aprovadas (host, status e código registrado, sem
descrição). No `Main.dc.html`, o resultado simulado "URL de token bloqueada" e as
linhas simuladas no mesmo formato. Mudaram `Main.dc.html`, `Testes.dc.html` e
`canvas.json` (só a altura do quadro de testes).

**Terceira versão, substituída:** `1795574848-e59e`, aprovada em 24/11/2026 e
substituída em 25/11/2026. Ela exigia o secret de novo quando mudava a **origem** do
servidor MCP. O dono revisou a regra da correção do S1 para a **Url inteira**, e a
D-1 a segue (`../design.md`, D6): a versão aprovada passa o item do aviso composto de
"o endereço do servidor MCP" para "a Url do servidor MCP", disparado por qualquer
mudança da Url, e a frase final para "o secret salvo não é reaproveitado com outra
Url de servidor, outra URL de token ou outro cliente.". Só `Main.dc.html` e
`Erros.dc.html` mudaram.

**Segunda versão, substituída:** `1795571781-0783`, aprovada e substituída em
24/11/2026. A conferência dela levantou a divergência P10: com o tipo OAuth, mudar
só a `Url` do servidor MCP mantinha o secret, e o access token obtido com ele iria
para o host novo. O dono aprovou a D-1 (`../design.md`, D6), e a versão aprovada
passou a exigir o secret de novo quando muda a origem do servidor MCP, com o aviso
composto. Só `Main.dc.html` e `Erros.dc.html` mudaram.

**Primeira versão, substituída:** `1795569546-6977`, aprovada pelo dono em
24/11/2026 e substituída no mesmo dia. A primeira conferência do design contra ela
levantou as divergências P1 a P9: o nome e o texto do motivo de indisponibilidade,
a falta do quadro de `TokenResponseInvalid`, a orientação de `TokenRequestRejected`
que afirmava que o cliente fora aceito, a nota do `resource` sempre enviado, a
frase de renovação que valia só com `expires_in`, a falta dos campos Audiência e
envio do `resource`, e as orientações e a nota do teste salvo sem os campos novos
(`../design.md`, "Divergências do protótipo"). Os sha256 dela estão no fim deste
arquivo.

**Cópia:** os quatro quadros e o `canvas.json` da versão aprovada foram copiados
sem edição para esta pasta, substituindo os da versão anterior (`Erros.dc.html` e
`Detalhe.dc.html` são idênticos byte a byte aos de antes). Os sha256 abaixo
foram conferidos na cópia (`shasum -a 256`) e batem com os que o dono informou na
aprovação. Esta cópia é o que sobrevive ao archive; o canvas pode mudar depois. O
`support.js` que os `.dc.html` carregam é do runtime do canvas, não do protótipo,
e **não** foi copiado: abertos fora do canvas, os quadros não renderizam a parte
interativa.

| arquivo | quadro no canvas | sha256 |
|---|---|---|
| `Main.dc.html` | Formulário — tipo OAuth (interativo), 1280 × 1720 | `55efc475c4cad6cdbb48328bea252444acb67d56cee3599742b8c570562c616a` |
| `Erros.dc.html` | Erros ao salvar — OAuth, 856 × 1760 | `70f274fc561802d399381f649d9861513062bcf927ddbc3fc3a79bbbb1f72bc1` |
| `Testes.dc.html` | Teste de conexão — resultados do tipo OAuth, 720 × 2120 | `6ddca9adf410a5a08322121bd7f5f5a14b94797e12af661addcbf0ac2a7bd75e` |
| `Detalhe.dc.html` | Detalhe e tabela — tipo OAuth, 620 × 880 | `0022b1e957ecaf71a63739643dbaff047a87f55274d16c9c91e22bfcb6c1c018` |
| `canvas.json` | posição e título dos quadros | `7222f4716f565bbf39ebdfbcd09377e3a644a581cb730e7cf268312676a32fb0` |

`Main.dc.html` é interativo. Os ajustes são:

- `modo` (`Criar`/`Editar`);
- `papel` (`Admin`/`Operador`, seção "Edição"), com efeito em `Editar` de um servidor
  OAuth salvo (D-1 por papel);
- `tipoSalvo` (`OAuthClientCredentials`/`BearerToken`/`CustomHeader`/`None`,
  seção "Edição"), que simula a edição de um servidor salvo com aquele tipo;
- `resultadoDoTeste` (seção "Teste de conexão (simulado)"), que escolhe o
  resultado do "Testar conexão": Sucesso, URL de token bloqueada, Endpoint de token
  indisponível, Cliente recusado, Pedido de token recusado, Pedido recusado por causa do resource,
  Resposta de token inválida ou Token recusado pelo servidor MCP.

Em `Criar`, o tipo inicial é "OAuth (client credentials)".

## Requisitos de entrada (da #310)

- Quatro tipos de autenticação em **cartões com radio, em duas colunas (2 × 2)**:
  Nenhuma, Bearer Token, Token em header customizado e OAuth (client credentials),
  cada um com título e descrição curta. Muda o "três lado a lado" aprovado na #168.
- Com OAuth, os campos nesta ordem: URL de token, Client ID, Client secret,
  Escopo, **Audiência**, a forma de autenticação do cliente (dois cartões) e a
  caixa de seleção **"Enviar o parâmetro resource no pedido de token"**, ligada por
  padrão.
- A caixa "como o token é obtido e enviado", só no tipo OAuth, em dois passos, com
  a nota do `resource` conforme a caixa de seleção.
- Edição: secret em branco mantém o atual. Mudar a `Url` do servidor MCP (qualquer
  mudança), a URL de token ou o client id: para o Admin, o secret continua opcional,
  com o aviso do Admin (que some quando o secret é digitado) e o "Testar conexão"
  desabilitado com a nota do Admin; para o Operador, o secret fica obrigatório, com o
  aviso composto e a frase sobre o Admin, e o teste desabilitado até ele ser
  informado.
- Um resultado de teste por motivo de falha, com código, orientação, detalhe da
  API e a linha "Nenhuma requisição foi feita ao servidor MCP." nas falhas do
  token (em `TokenEndpointBlocked`, "Nenhuma requisição foi feita."), mais o segundo
  quadro de `TokenRequestRejected` para o erro que aponta o `resource`, o segundo de
  `TokenEndpointUnavailable` para a causa de rede, e os quadros de `HostUnreachable`
  e `RedirectRefused` do servidor MCP.
- Detalhe e tabela com o rótulo "OAuth (client credentials)", e o detalhe com URL
  de token, Client ID, Escopo, Audiência, Parâmetro resource e Autenticação do
  cliente em claro, mais o secret mascarado.
- A janela do backend (D13 do `design.md`): rótulo vazio, formulário que não salva
  o tipo e motivos sem explicação, fechada pela #310.

## Decisões do dono, já fechadas

1. **Rótulo do tipo: "OAuth (client credentials)"**, nos cartões, na tabela e no
   detalhe. O nome no fio continua `OAuthClientCredentials` (D1).
2. **Quatro tipos em cartões com radio, em duas colunas (2 × 2).** Muda o "três lado
   a lado" aprovado na #168.
3. **Campos do tipo, nesta ordem:** URL de token (obrigatória, monoespaçada),
   Client ID (obrigatório, monoespaçado), Client secret (write-only), Escopo
   (opcional, separado por espaço), **Audiência** (opcional, monoespaçado), forma de
   autenticação do cliente (dois cartões: "Header Authorization: Basic", padrão, e
   "Corpo do pedido") e **"Enviar o parâmetro resource no pedido de token"**
   (caixa de seleção, ligada por padrão).
4. **Client ID é configuração, não segredo:** volta na API e aparece em claro no
   detalhe, junto da URL de token, do escopo, da audiência, do envio do `resource`
   e da forma de autenticação. O secret aparece como "•••••••• cifrado, nunca
   devolvido pela API".
5. **Edição, por papel (D-1 de 30/11/2026):** secret em branco mantém o atual. Se
   mudar a `Url` do servidor MCP (qualquer mudança, comparada como texto), a URL de
   token ou o client id:
   - Admin: o secret continua opcional, com "Mudou <lista>. Ao salvar, o client secret
     salvo passa a ser usado com os valores novos. Para usar outro secret, informe-o
     abaixo.", que some quando o secret é digitado, e o "Testar conexão" desabilitado
     com "Com o client secret salvo, estas alterações só são testadas depois de salvar.
     Para testar agora, informe o client secret.";
   - Operador: o secret volta a ser obrigatório, com "Mudou <lista>. Informe o client
     secret de novo: o secret salvo não é reaproveitado com outra Url de servidor,
     outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca
     mantendo o salvo.", que continua depois de digitar, e o "Testar conexão"
     desabilitado até ele ser informado.
6. **Teste com secret em branco e nada disso alterado:** usa a configuração salva,
   com a nota de que alteração no escopo, na audiência, no envio do `resource` e
   na forma de autenticação só é testada depois de salvar.
7. **URL de token só https**, sem userinfo e sem fragmento (confirma o D7). Um
   servidor de autorização interno em http não é atendido (limite conhecido, D7).
8. **Caixa "como o token é obtido e enviado"** só no tipo OAuth, em dois passos
   (pedido ao servidor de autorização; `Authorization: Bearer` ao servidor MCP),
   com a nota sobre o `resource` ("é a Url do servidor MCP, sem a query" ou "não é
   enviado"), o token em memória "renovado antes de vencer quando o servidor de
   autorização informa a validade, e trocado quando o servidor MCP o recusa" e o
   token novo a cada teste.
9. **Resultado do teste:** um quadro por motivo de falha, com o código, a
   orientação ao operador, o detalhe da API e a linha "nenhuma requisição foi feita
   ao servidor MCP" quando a falha é no endpoint de token. **As orientações ao
   operador são as do quadro `Testes`**, e é o que a tela da #310 mostra. **Desde a
   `1796010478-7690`, as linhas de detalhe são texto de produto**: cada uma é a
   `message` real da API, conferida no `design.md` ("Divergências do protótipo",
   conferência da `1796010478-7690`).
12. **`TokenEndpointBlocked`** (decisão do dono, 30/11/2026): orientação "URL de token
    bloqueada — a URL de token aponta para um endereço que esta instalação não
    acessa. Use o endereço do servidor de autorização que a plataforma pode
    alcançar." e `message` "O destino da URL de token não é permitido nesta
    instalação. Nenhuma requisição foi feita.".
13. **Mensagens do endpoint de token** (decisão do dono, 30/11/2026): host, status e
    o `error` só quando registrado; nunca a `error_description`. Causa de rede de
    `TokenEndpointUnavailable` com os textos de categoria do S2.
10. **Forma de autenticação padrão: "Header Authorization: Basic"**, com o motivo
    registrado no D3 (era a Open Question 3).
11. **Rótulos:** "Audiência", "Enviar o parâmetro resource no pedido de token",
    "Parâmetro resource", com os valores "Enviado" e "Não enviado".

**O que o protótipo assumiu e o design decide:** a regra de validação do escopo,
que é a mesma nos dois. A `message` de cada falha é do `design.md` (D12), e as
linhas de detalhe da versão aprovada a reproduzem. Em caso de dúvida, vale o
`design.md`.

## Regras de uso (as da #168, com o escopo ajustado)

1. **Fonte e cópia.** Esta pasta.
2. **O protótipo define composição e comportamento, não a identidade visual.**
   Cor, tipografia, raio, sombra e espaçamento vêm de `apps/frontend/src/theme.ts`
   e dos componentes Mantine. Os hex e px dos `.dc.html` são aproximações. Nenhum
   valor é copiado do protótipo para o código.
3. **Componentes reais, nunca imitação.** Os cartões (de tipo e de forma de
   autenticação) usam o `Radio.Card` do Mantine instalado, como os da #168, e a
   caixa de seleção do `resource` usa o `Checkbox` do Mantine.
4. **A validação não é duplicada no frontend.** O `checkTokenUrl` e as mensagens
   do `Main.dc.html` existem para ilustrar, e as mensagens viraram as do 400 da API
   (D7). A validação local é só de obrigatoriedade; o resto vem do 400 da API.
5. **O que é simulação no protótipo não vira produto:** "(simulada no protótipo)",
   "protótipo: nada é gravado", o ajuste `resultadoDoTeste`, os nomes, URLs,
   client ids e audiências de exemplo, as datas fixas do detalhe, e o alerta de
   resumo no topo do formulário quando ele mostra sucesso simulado.
6. **Divergência é decisão registrada.** Tabela "Divergências do protótipo" no
   `design.md`.
7. **Conferência visual quadro a quadro**, nos dois esquemas, iterativa, na #310
   (convenção 14). O protótipo só tem o tema claro; o escuro se confere por
   contraste e pelo `theme.ts`.
8. **Escopo:** os quatro tipos (`None`, `BearerToken`, `CustomHeader` e
   `OAuthClientCredentials`). O que muda nos três tipos existentes é só o leiaute
   2 × 2 e o quarto cartão; o comportamento deles é o da #168.

## Comportamento lido no `Main.dc.html` (referência para a conferência)

| situação | o que o quadro faz |
|---|---|
| tipo OAuth, criação | URL de token, Client ID, Client secret (obrigatório), Escopo, Audiência, forma de autenticação (Basic marcado), "Enviar o parâmetro resource no pedido de token" (marcada); caixa de dois passos |
| URL de token sem `https://` | "A URL de token precisa começar com https://." |
| URL de token com `#` | "A URL de token não pode ter fragmento (#)." |
| URL de token com `usuario@` | "A URL de token não pode ter usuário e senha. Informe o client id e o secret nos campos abaixo." |
| URL de token vazia ao salvar | "Informe a URL de token do servidor de autorização." |
| client id vazio ao salvar | "Informe o client id emitido pelo serviço." |
| escopo com aspas | "O escopo só pode ter caracteres visíveis, sem aspas nem barra invertida, separados por um espaço." (quadro `Erros`) |
| Audiência | descrição "Opcional. Vai no parâmetro audience do pedido de token. Preencha se o servidor de autorização exigir."; placeholder `https://api.exemplo.com`; sem validação ilustrada |
| caixa de seleção do `resource` | "Ligado por padrão, como pede a especificação MCP. Desligue se o servidor de autorização recusar o parâmetro." |
| caixa, passo 1 | `POST <url de token>`; com Basic, `Authorization: Basic ••••••••`; corpo `grant_type=client_credentials`, mais `&client_id=…&client_secret=••••••••` no modo corpo, `&scope=` com os escopos unidos por `+`, `&audience=` se preenchida, e `&resource=<Url do MCP sem query e sem fragmento>` só com a caixa marcada |
| caixa, passo 2 | `Authorization: Bearer <token obtido>` |
| caixa, nota | "O parâmetro resource é a Url do servidor MCP, sem a query." ou "O parâmetro resource não é enviado.", seguida de "O token não é digitado nem gravado no banco. Na execução dos agentes ele fica em memória: é renovado antes de vencer quando o servidor de autorização informa a validade, e trocado quando o servidor MCP o recusa. Cada teste de conexão pede um token novo." |
| edição, OAuth mantido, secret em branco | placeholder e descrição "Deixe em branco para manter o client secret atual"; nota do teste com a configuração salva, "inclusive o escopo, a audiência, o envio do resource e a forma de autenticação do cliente: uma alteração neles só é testada depois de salvar." |
| edição, `Url` do MCP, URL de token ou client id mudou, Admin | com o secret em branco, aviso amarelo "Mudou <lista>." (lista entre "a Url do servidor MCP", "a URL de token" e "o client id"; dois itens unidos por "e", três por vírgula e "e") seguido de "Ao salvar, o client secret salvo passa a ser usado com os valores novos. Para usar outro secret, informe-o abaixo."; o aviso some com o secret digitado; secret opcional; "Testar conexão" desabilitado com "Com o client secret salvo, estas alterações só são testadas depois de salvar. Para testar agora, informe o client secret."; salvar em branco funciona |
| edição, o mesmo, Operador | aviso "Mudou <lista>." seguido de "Informe o client secret de novo: o secret salvo não é reaproveitado com outra Url de servidor, outra URL de token ou outro cliente. Sem o secret, um Admin pode fazer esta troca mantendo o salvo.", que continua depois de digitar; secret obrigatório; "Testar conexão" desabilitado com "Para testar esta alteração, informe o client secret." |
| edição, comparação da `Url` do MCP | `url.trim() !== savedUrl`, sem normalização |
| edição, troca para OAuth de outro tipo | o aviso de troca de tipo da #168 ("O tipo mudou de … para …"); secret obrigatório |
| testar com URL de token inválida ou client id vazio | "Corrija a URL de token e o client id antes de testar. Nenhuma requisição foi feita." |
| testar, resultados simulados | sucesso, `TokenEndpointBlocked`, `TokenEndpointUnavailable`, `OAuthClientRejected`, `TokenRequestRejected` (dois quadros), `TokenResponseInvalid`, `AccessTokenRejected`, com as orientações do quadro `Testes` e as linhas de detalhe no formato da `message` real, com o host da URL de token digitada |

## Versões substituídas, para registro

| arquivo | sha256 da `1796010478-7690` |
|---|---|
| `Main.dc.html` | `7cb334f47bfeea3dedf52c007111a8018c9fc0d2fe4e4f68a739da6df395dc40` |
| `Erros.dc.html` | `100d87f3b6a435457283c41bbbd57476fa3e59a11c0e4305319bb299e4c516ac` |
| `Testes.dc.html` | `6ddca9adf410a5a08322121bd7f5f5a14b94797e12af661addcbf0ac2a7bd75e` |
| `Detalhe.dc.html` | `0022b1e957ecaf71a63739643dbaff047a87f55274d16c9c91e22bfcb6c1c018` |
| `canvas.json` | `1ff3064d6664858295988b53fe91de78f2d47eac5ff3014120e3b1e2cecda10a` |

| arquivo | sha256 da `1795581104-4050` |
|---|---|
| `Main.dc.html` | `3c8cd2ff6003f3f7ce74b1be80b085200b60b5eff8316149225a142600161500` |
| `Erros.dc.html` | `100d87f3b6a435457283c41bbbd57476fa3e59a11c0e4305319bb299e4c516ac` |
| `Testes.dc.html` | `963484f1c1cce07f18a653adced64c266ee1e5413430d3d7e1b87fdd6bbe7664` |
| `Detalhe.dc.html` | `0022b1e957ecaf71a63739643dbaff047a87f55274d16c9c91e22bfcb6c1c018` |
| `canvas.json` | `9c16239a9628c3460c15334b44e73f1af212388f20ddf629d46e0b90d6ad7dec` |

| arquivo | sha256 da `1795574848-e59e` |
|---|---|
| `Main.dc.html` | `30819b0d1a5628aeb07825cb8b620847aced89b7f327ebcd4cf3d50db2879c94` |
| `Erros.dc.html` | `b9c86f13671566587f07bbd5bcd5f44e4b53c8ca62e7e21d234d4feb94386ff4` |
| `Testes.dc.html` | `963484f1c1cce07f18a653adced64c266ee1e5413430d3d7e1b87fdd6bbe7664` |
| `Detalhe.dc.html` | `0022b1e957ecaf71a63739643dbaff047a87f55274d16c9c91e22bfcb6c1c018` |
| `canvas.json` | `9c16239a9628c3460c15334b44e73f1af212388f20ddf629d46e0b90d6ad7dec` |

| arquivo | sha256 da `1795571781-0783` |
|---|---|
| `Main.dc.html` | `42b8ab2d09f2776c05ac490ffa2f9ea8a527eef4883a3d3c40a878487ee9f498` |
| `Erros.dc.html` | `559b9fa176af3b5a64c3e75641d26d91f016a8f46897e6fe5ca6c1a1112ef105` |
| `Testes.dc.html` | `963484f1c1cce07f18a653adced64c266ee1e5413430d3d7e1b87fdd6bbe7664` |
| `Detalhe.dc.html` | `0022b1e957ecaf71a63739643dbaff047a87f55274d16c9c91e22bfcb6c1c018` |
| `canvas.json` | `9c16239a9628c3460c15334b44e73f1af212388f20ddf629d46e0b90d6ad7dec` |

| arquivo | sha256 da `1795569546-6977` |
|---|---|
| `Main.dc.html` | `02f02d4c781e626b2f9f4070c319872623b369b05b4d6e69a880937017fa936b` |
| `Erros.dc.html` | `6ca546285dc37af8034a6678e5bca8c4c77a0c1b2e298718fd91d580422f435d` |
| `Testes.dc.html` | `8669fe00d88890cdcd454c024591048b9d3b4336370e567727724770351857ed` |
| `Detalhe.dc.html` | `6e19af3af7024bde892d5454ad6d2525d5fa5d57865e538ef9bdc9f1106674d0` |
| `canvas.json` | `0133bc86873affa59ef25aa8e15b83057dabba1a2848e6cf8af287005a5e5462` |
