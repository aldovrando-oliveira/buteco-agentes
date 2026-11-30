# Protótipo: motivos de falha de conexão a servidor MCP (#320)

**Fonte:** canvas https://claude.ai/artifact/2ZZxw4t8QWD8xn4LfehU1t.

**Versão aprovada:** `1795996961-3745`, aprovada pelo dono em 30/11/2026. Lida em
30/11/2026 pela ação `read` do Artifact (`paths`, em `project/`), que informou essa
versão. A versão lida era a aprovada; nenhuma mais nova foi usada.

**Pedido:** o protótipo foi montado pelo dono a partir de `BRIEFING-PROTOTIPO.md`,
que fica nesta pasta como registro do pedido, com as duas respostas do dono de
29/11/2026 (sem orientação própria para a Url salva fora do formato, sem atalho no
redirect recusado).

**Cópia:** os quatro quadros e o `canvas.json` da versão aprovada foram copiados sem
edição para esta pasta. Os sha256 abaixo foram conferidos na cópia
(`shasum -a 256 -c`) e batem com os que o dono informou na aprovação. Esta cópia é o
que sobrevive ao archive; o canvas pode mudar depois. O `support.js` que os
`.dc.html` carregam é do runtime do canvas, não do protótipo, e **não** foi copiado:
abertos fora do canvas, os quadros perdem a fonte e o estilo do runtime.

| arquivo | quadro no canvas | sha256 |
|---|---|---|
| `Main.dc.html` | Formulário — resultado do teste de conexão, 760 × 1280 | `f8beef931279d076e317a1453f6869b0aa42cef5be2710257b9277cc87fcbd55` |
| `Detalhe.dc.html` | Detalhe — re-teste e catálogo de tools, 820 × 940 | `4138e5c2673d6173c758b2980caa811a878c6c379e079db2e24eff496e700f13` |
| `Agente.dc.html` | Agente — aba Tools, 820 × 560 | `c2b4d14eee615ffb5bd205675d94ce5fcd0ce05d30b809585609af70c4892648` |
| `Url.dc.html` | Cadastro — erro do campo Url, 620 × 520 | `0074275d2a70a8cfd2b722219c2b66c7e627de4f671f8a57c01ab3ab1e719994` |
| `canvas.json` | posição e título dos quadros | `0d3c41f74e8640c4c5706876c0d504a323ca5741c9b639f75348ba78ebd42bbb` |

Todos os quadros são estáticos: cada estado aparece desenhado, sem interação.

## Requisitos de entrada

- Os textos de produto são os das duas tabelas do briefing, letra por letra.
- Nenhum quadro explica o motivo de segurança da política, lista faixas de
  endereço, mostra conteúdo vindo do servidor MCP ou os endereços para os quais o
  nome resolve.
- Sem atalho para editar a Url no redirect recusado, e sem orientação própria para a
  Url salva fora do formato.

## O que cada quadro mostra

| quadro | estados |
|---|---|
| `Main.dc.html` | o alerta "Falha na conexão" do formulário com os três motivos novos; `UnexpectedResponse` com status (500) e com o handshake recusado; `HostUnreachable` com a mensagem de DNS e a de tempo esgotado, com a orientação de hoje; `Unknown` com a Url salva fora do formato (só na edição) |
| `Detalhe.dc.html` | o re-teste com `DestinationBlocked` e `RedirectRefused`; o catálogo de tools com `RedirectRefused` e `UnexpectedResponse`, só a mensagem, com "Tentar novamente" |
| `Agente.dc.html` | a linha de um servidor com as tools abertas e `DestinationBlocked`, só a mensagem, com "Tentar novamente"; o erro ao salvar o vínculo (502) com o título de hoje e o corpo do redirect recusado |
| `Url.dc.html` | o erro do campo Url no cadastro, para `ftp:` e para usuário e senha |

## O que é ilustração e não vira produto

- As legendas de cada estado ("Destino bloqueado (novo)", "Re-teste — …",
  "Catálogo de tools — … (só a mensagem)").
- O cabeçalho do detalhe e a linha do servidor na aba do agente são composições
  simplificadas das telas de hoje (`McpServerDetailPage`, `AgentMcpServerRow`);
  vale o componente real.
- A Url de exemplo `http://localhost:8080/mcp` na linha do servidor com destino
  bloqueado, os nomes de exemplo ("Ferramentas internas", "Arquivos"), o horário
  "21:14:03" e o id de exemplo no título do 502.

## Texto que entrou depois da aprovação

"O servidor MCP aceitou a conexão, mas recusou a listagem de tools." é a `message` da
descoberta de tools e do 502 do vínculo quando o erro JSON-RPC vem do `tools/list`, com o
handshake já aceito. **Não aparece em nenhum quadro** desta versão: o quadro do
formulário mostra o teste de conexão, em que o erro de protocolo só pode vir do handshake,
e os quadros do catálogo e da aba do agente não mostram erro de protocolo. Entrou por
decisão do dono de 30/11/2026, sem nova versão do protótipo.

## Regras de uso (as da #168 e do S1)

1. **Fonte e cópia.** Esta pasta.
2. **O protótipo define composição e texto, não a identidade visual.** Cor,
   tipografia, raio e espaçamento vêm de `apps/frontend/src/theme.ts` e dos
   componentes Mantine. Os hex e px dos `.dc.html` são aproximações, e nenhum valor é
   copiado para o código.
3. **Componentes reais, nunca imitação.** As orientações entram no
   `failureExplanations` do `ConnectionTestResultAlert`; o catálogo, a linha do
   servidor e o erro do vínculo continuam os componentes de hoje, com a `message` da
   API.
4. **Divergência é decisão registrada.** Tabela "Divergências do protótipo" no
   `../design.md` (nenhuma, na conferência de 30/11/2026).
5. **Conferência visual** na homologação depois do merge (tarefa 4.4).
