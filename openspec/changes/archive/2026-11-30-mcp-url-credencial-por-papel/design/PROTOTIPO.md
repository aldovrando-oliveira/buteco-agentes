# Protótipo: troca da Url por papel na edição de servidor MCP (#324)

**Fonte:** canvas https://claude.ai/artifact/GWnp8cCfVLBkRSf743tJxK (o mesmo da #316).

**Versão aprovada:** `1796012808-76e5`, aprovada pelo dono em 30/11/2026. Lida em
30/11/2026 pela ação `read` do Artifact (`paths`), que informou essa versão. A versão
lida era a aprovada; nenhuma mais nova foi usada.

**Versão substituída:** `1795581103-b5ce`, a aprovada da #316 (25/11/2026), cuja cópia
está em `openspec/changes/archive/2026-11-25-mcp-edicao-servidor-url/design/`. Motivo:
a regra da troca de `Url` passou a depender do papel (#324, `../design.md`, D4 e D5).
A versão aprovada acrescenta o ajuste `papel` ao `Main`, o aviso e a nota de teste do
Admin, a frase nova do aviso do Operador, o bloco "Admin — a API recusou a troca" no
`Erros` e os dois blocos do Admin no `Testes`. Mudaram os quatro arquivos.

**Pedido:** montado pelo dono a partir de `BRIEFING-PROTOTIPO.md`, com os textos do
briefing sem alteração.

**Cópia:** os três quadros e o `canvas.json` da versão aprovada foram copiados sem
edição para esta pasta. Os sha256 abaixo foram conferidos na cópia (`shasum -a 256`) e
batem com os que o dono informou na aprovação. O `support.js` é do runtime do canvas e
não foi copiado.

| arquivo | quadro no canvas | sha256 |
|---|---|---|
| `Main.dc.html` | Formulário de edição — mudança da Url (interativo), 1280 × 1180 | `82068855b6cd276be87e603d230bf89d76c47f4b67141143cf5c3859b19712de` |
| `Erros.dc.html` | Erros ao salvar, 760 × 1180 | `c4a3c8f642e5e60c1b793d763da393d23f72fbe234ee4ff9637f5b9becbe3aa3` |
| `Testes.dc.html` | Testar conexão, 760 × 1640 | `52af43cb8caef3a9101fe920c420ca63e30376b6c50cc8d430967c64c984bdca` |
| `canvas.json` | posição e título dos quadros | `b9cd3098aef090b55e834d9bfabcabc082fa71ed97cd42d2274bae0f394b6b43` |

`Main.dc.html` é interativo. Ajustes: `papel` (`Admin`, padrão do quadro, e
`Operador`) e `tipoSalvo` (Bearer Token, Token em header customizado, Nenhuma). Url
salva `https://mcp.exemplo.com/mcp`; botões de exemplo: salva, outro host, outra porta,
outro caminho, salva com espaço no fim.

## Decisões do dono, já fechadas

1. A regra por papel do `../design.md` (D1 a D6), aprovada em 30/11/2026.
2. Os textos do briefing, sem alteração, incluindo a frase nova do aviso do Operador
   (Open Question 2 do design, fechada).
3. O aviso do Admin some quando a credencial é digitada; o do Operador continua.

## Regras de uso (as da #316)

1. O protótipo define composição e comportamento, não a identidade visual: cor,
   tipografia e espaçamento vêm do `theme.ts` e dos componentes Mantine.
2. O que é simulação não vira produto: os botões "Exemplos para o protótipo", o ajuste
   `papel`, o alerta "(protótipo: nada é gravado)" e o sucesso simulado do teste.
3. A comparação da `Url` no quadro é `url.trim() !== savedUrl`; a do produto é a de
   `utils/urlChanged.ts`, a mesma da API.
4. Divergência é decisão registrada, na tabela "Divergências do protótipo" do
   `../design.md`.

## Conferência frase a frase (convenção 17)

Ver `../design.md`, "Divergências do protótipo".
