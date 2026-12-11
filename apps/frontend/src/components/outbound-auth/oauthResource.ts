import { trimUrlLikeApi } from './urlChanged';

// O parâmetro `resource` como a API o envia, para a caixa do formulário (change
// telas-mcp-oauth-client-credentials, DP1 decidida (b) em 30/11/2026). A API faz
// `new Uri(url).GetComponents(SchemeAndServer | Path, UriEscaped)` sobre a Url gravada, que é a
// digitada sem os espaços das pontas (apps/api/src/Buteco.Api/McpServers/OAuth/McpOAuthResource.cs:11-15
// e McpServerEndpoints, TrimEdges): esquema e host em minúsculas, sem a porta padrão, sem query e
// sem fragmento. Aqui, o `URL` do navegador (origin + pathname) dá o mesmo resultado nos casos
// medidos (design.md, DP1-a), e só neles: a Url, até o primeiro `?` ou `#`, precisa ter apenas
// os caracteres ASCII em que os dois concordam. Fora disso (caractere fora do ASCII, `%`, `|`,
// barra invertida), e com a Url vazia ou inválida, devolve `null`, e a caixa mostra o marcador.
// Nenhuma regra além da medida: um caractere novo só entra na lista depois de medido nos dois.
//
// GATILHO: McpOAuthResource mudar a forma do `resource` torna a caixa falsa; o teste desta
// função usa a mesma tabela de McpOAuthResourceAndRedactionTests.cs.
const AGREEING_HEAD = /^[A-Za-z0-9\-._~:/[\]@!$&'()*+,;={}^`]*$/;

export function resourceLikeApi(url: string): string | null {
  const trimmed = trimUrlLikeApi(url);
  if (!trimmed) return null;

  const head = trimmed.split(/[?#]/, 1)[0];
  if (!AGREEING_HEAD.test(head)) return null;

  let parsed: URL;
  try {
    parsed = new URL(trimmed);
  } catch {
    return null;
  }
  if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') return null;

  return parsed.origin + parsed.pathname;
}
