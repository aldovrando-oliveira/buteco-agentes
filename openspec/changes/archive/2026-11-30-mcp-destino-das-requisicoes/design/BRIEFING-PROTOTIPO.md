# Briefing do protótipo: motivos de falha de conexão a servidor MCP (#320)

Pedido ao dono para montar o protótipo desta change. O apply do frontend espera a
versão aprovada (portão 0.3 do `tasks.md`). Respostas do dono de 29/11/2026 já
incorporadas: a Url salva fora do formato não ganha orientação própria, e o
redirect recusado não ganha atalho para editar a Url.

## O que muda na tela

1. **Três motivos novos** no alerta do resultado do teste (`ConnectionTestResultAlert`),
   no teste do formulário e no re-teste do detalhe: o código do motivo à esquerda, a
   orientação ao lado e a `message` da API como linha secundária, em cinza, como os
   quatro motivos de hoje.
2. **A `message` da API passa a ser um texto fixo**, sem o conteúdo da resposta do
   servidor. Ela aparece nos cinco lugares abaixo. Em três deles (o catálogo de
   tools, a linha do servidor na aba do agente e o erro do vínculo), a `message` é o
   único texto, por isso cada uma diz o que fazer.
3. **O erro de formato no campo Url**, no cadastro e na edição.

## Os lugares da tela

| lugar | componente | o que mostra hoje numa falha | o que passa a mostrar |
|---|---|---|---|
| teste no formulário (cadastro e edição) | `McpServerForm.tsx:495` → `ConnectionTestResultAlert.tsx` | alerta vermelho "Falha na conexão"; o código do motivo; a orientação do motivo; a `message` da API em cinza, hoje com o texto da exceção (inclusive o corpo da resposta, quando há); "testado às HH:MM:SS · resultado não é persistido" | o mesmo alerta; três orientações novas; a `message` é um texto fixo da tabela abaixo |
| re-teste no detalhe | `McpServerDetailPage.tsx:168` → `ConnectionTestResultAlert.tsx` | o mesmo do formulário | o mesmo do formulário |
| catálogo de tools no detalhe | `McpServerToolsCatalog.tsx:74-83` | alerta vermelho sem título, com só a `message` da API (ou "Não foi possível buscar as tools deste servidor.") e o botão "Tentar novamente" | o mesmo alerta; a `message` é um texto fixo |
| linha do servidor na aba de tools do agente | `AgentMcpServerRow.tsx:114-124` | o mesmo do catálogo | o mesmo do catálogo |
| erro ao salvar o vínculo na aba de tools do agente | `AgentToolsTab.tsx:162-165` (502) | alerta vermelho com o título "Não foi possível validar as tools do servidor MCP {id}." e a `message` da descoberta como corpo | o mesmo alerta; o corpo é um texto fixo |

Nos três últimos lugares o motivo não aparece, nem a orientação. Continua assim.

## Os textos

### Os motivos e a orientação (linha principal do `ConnectionTestResultAlert`)

| motivo | hoje | passa a ser |
|---|---|---|
| `HostUnreachable` | "Host inalcançável — a URL não respondeu. Verifique o endereço e se o servidor está no ar." | sem mudança |
| `CredentialRejected` | "Credencial rejeitada — o servidor recusou a credencial enviada. Gere um novo token e salve a credencial novamente." | sem mudança |
| `CredentialDecryptionFailed` | "Não foi possível decifrar a credencial — a chave de criptografia do ambiente mudou desde que ela foi salva. Salve a credencial novamente." | sem mudança |
| `Unknown` | "Falha desconhecida ao conectar ao servidor MCP." | sem mudança (inclusive para a Url salva fora do formato, decisão do dono) |
| `DestinationBlocked` (novo) | — | "Destino bloqueado — a Url aponta para um endereço que esta instalação não acessa. Use o endereço do servidor MCP que a plataforma pode alcançar." |
| `RedirectRefused` (novo) | — | "Redirecionamento recusado — o servidor respondeu com um redirecionamento, que não é seguido. Cadastre a URL final do servidor MCP." (sem atalho para editar, decisão do dono) |
| `UnexpectedResponse` (novo) | — | "Resposta inesperada — a Url respondeu, mas não aceitou a conexão MCP. Confira se ela é o endpoint MCP do servidor." |

### A `message` da API (texto fixo)

Aparece como linha secundária no formulário e no detalhe, e como texto único no
catálogo de tools, na linha do servidor da aba do agente e no corpo do erro do
vínculo. "O servidor MCP" vale para os dois métodos da API; na descoberta, a última
linha diz "…ao listar as tools do servidor MCP.".

| situação | motivo | `message` |
|---|---|---|
| destino recusado pela política | `DestinationBlocked` | "O destino do servidor MCP não é permitido nesta instalação. Nenhuma requisição foi feita." |
| resposta de redirecionamento (3xx) | `RedirectRefused` | "O servidor MCP respondeu com HTTP 307, um redirecionamento, que não é seguido. Cadastre a URL final do servidor." (o número é o status recebido) |
| 401 ou 403 | `CredentialRejected` | "O servidor MCP rejeitou a credencial informada." (sem mudança) |
| outro status de erro | `UnexpectedResponse` | "O servidor MCP respondeu com HTTP 500." (o número é o status recebido) |
| erro do protocolo MCP no handshake | `UnexpectedResponse` | "O servidor MCP recusou o handshake do protocolo." |
| erro do protocolo MCP no `tools/list`, com o handshake aceito (descoberta e vínculo; acrescentado depois da aprovação, por decisão do dono de 30/11/2026, sem quadro) | `UnexpectedResponse` | "O servidor MCP aceitou a conexão, mas recusou a listagem de tools." |
| DNS | `HostUnreachable` | "O nome do servidor não foi encontrado (DNS)." |
| conexão | `HostUnreachable` | "A conexão com o servidor não foi estabelecida." |
| TLS | `HostUnreachable` | "A conexão segura (TLS) com o servidor falhou." |
| tempo esgotado | `HostUnreachable` | "O servidor não respondeu no tempo limite." |
| outra falha de rede | `HostUnreachable` | "Não foi possível conectar ao servidor MCP." |
| Url salva fora do formato | `Unknown` | "A Url salva deste servidor não é uma URL http ou https válida, sem usuário e senha. Edite o servidor." |
| qualquer outra falha | `Unknown` | "Falha inesperada ao testar o servidor MCP." / "Falha inesperada ao listar as tools do servidor MCP." |
| nome de header salvo inválido | `Unknown` | sem mudança: "O nome de header salvo para este servidor ('…') não pode ser usado em uma requisição. Edite o servidor e informe outro nome de header. Nenhuma requisição foi feita." |

### O erro do campo Url

"Informe uma URL absoluta http ou https, sem usuário e senha." No cadastro e na
edição, no mesmo lugar e forma de qualquer erro de campo do formulário hoje.

## Estados a desenhar

1. Teste no formulário: os três motivos novos; `HostUnreachable` com dois textos
   (DNS e tempo esgotado); `UnexpectedResponse` com status e com handshake recusado;
   `Unknown` com a Url salva fora do formato (só no formulário de edição).
2. Re-teste no detalhe: `DestinationBlocked` e `RedirectRefused`.
3. Catálogo de tools no detalhe: `RedirectRefused` e `UnexpectedResponse`, com
   "Tentar novamente".
4. Aba de tools do agente: a linha de um servidor com `DestinationBlocked`, e o erro
   do vínculo (502) com o texto do redirect.
5. O erro do campo Url, no cadastro.

## Requisitos de entrada

- Nenhum quadro explica o motivo de segurança da política, nem lista faixas de
  endereço.
- Nenhum quadro mostra conteúdo vindo do servidor MCP, nem os endereços para os
  quais o nome resolve.
- A orientação diz o que o operador faz, na linguagem dos motivos de hoje.
- Sem atalho para editar a Url no redirect recusado, e sem orientação própria para
  a Url salva fora do formato.

## O que não muda

- Os quatro motivos de hoje e as orientações deles.
- A forma dos cinco lugares: o alerta do teste, o alerta do catálogo com "Tentar
  novamente", a linha do servidor na aba do agente, o erro do vínculo.
- O protótipo aprovado da `mcp-edicao-servidor-url` (#316): o aviso de mudança da Url
  e o bloqueio do teste.
- Os protótipos da #168 (tipos de autenticação) e da #161 (tipo OAuth). A #161
  acrescenta os motivos dela depois desta.
- O sucesso ("Conexão bem-sucedida"), o horário do teste e "resultado não é
  persistido".

## Regras de uso (as mesmas da #168 e do S1)

O protótipo define composição e comportamento, não a identidade visual: cor,
tipografia e espaçamento vêm de `apps/frontend/src/theme.ts` e dos componentes
Mantine. Divergência é decisão registrada no `../design.md`.
