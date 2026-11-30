// A credencial salva não é reaproveitada quando a URL muda (change
// mcp-edicao-servidor-url, D1 e D2; #316). A tela usa esta função só para AVISAR
// antes do envio; quem recusa é a API (McpServer.UpdateDetails em apps/api).
//
// A regra é a mesma da API, por construção: comparação de texto, sem nenhuma
// normalização, só sem os caracteres de espaço das pontas. A lista é explícita, e
// não o `trim()` nativo, porque o `trim()` do navegador e o `Trim()` do .NET
// discordam em dois caracteres (medido, V10 do design): o U+0085, que o .NET remove
// e o navegador mantém, e o U+FEFF, ao contrário. Os dois ficam de fora nos dois
// lados, e contam como mudança. A mesma lista está em
// libs/OutboundDestinations/McpUrlRules.cs (EdgeSpaceCharacters), e o
// EdgeSpaceListAgreementTests da lib lê este arquivo e reprova se divergirem
// (change mcp-destino-das-requisicoes, D15).
const URL_EDGE_SPACES = new Set<number>([
  0x0009, 0x000a, 0x000b, 0x000c, 0x000d, 0x0020, 0x00a0, 0x1680, 0x2000, 0x2001, 0x2002, 0x2003,
  0x2004, 0x2005, 0x2006, 0x2007, 0x2008, 0x2009, 0x200a, 0x2028, 0x2029, 0x202f, 0x205f, 0x3000,
]);

export function trimUrlLikeApi(value: string): string {
  let start = 0;
  let end = value.length;
  while (start < end && URL_EDGE_SPACES.has(value.charCodeAt(start))) start += 1;
  while (end > start && URL_EDGE_SPACES.has(value.charCodeAt(end - 1))) end -= 1;
  return value.slice(start, end);
}

export function urlChanged(savedUrl: string, url: string): boolean {
  return trimUrlLikeApi(savedUrl) !== trimUrlLikeApi(url);
}
