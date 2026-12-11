import { describe, expect, it } from 'vitest';
import { urlChanged } from './urlChanged';

// A mesma tabela de casos de apps/api (McpServerUrlChangeTests.Cases), escrita a
// partir do design (change mcp-edicao-servidor-url, D2 e V10) e não do código: a
// tela e a API precisam dar o mesmo resultado em cada linha. O U+0085 e o U+FEFF
// são os dois em que o trim() nativo do navegador e o Trim() do .NET discordam;
// trocar a lista explícita por trim() reprova as duas linhas deles.
const SAVED = 'https://mcp.exemplo.com/mcp';

const keeps: [string, string][] = [
  ['a mesma URL', SAVED],
  ['espaço nas pontas', ' ' + SAVED + ' '],
  ['tab e quebra de linha nas pontas', '\t' + SAVED + '\n'],
  ['espaço não separável e ideográfico', '\u00A0' + SAVED + '\u3000'],
  ['separador de linha e espaço matemático', '\u2028' + SAVED + '\u205F'],
];

const changes: [string, string][] = [
  ['U+0085 no fim', SAVED + '\u0085'],
  ['U+FEFF no início', '\uFEFF' + SAVED],
  ['caixa do host', 'https://MCP.exemplo.com/mcp'],
  ['caixa do esquema', 'HTTPS://mcp.exemplo.com/mcp'],
  ['porta padrão explícita', 'https://mcp.exemplo.com:443/mcp'],
  ['barra final', 'https://mcp.exemplo.com/mcp/'],
  ['outro caminho', 'https://mcp.exemplo.com/v2/mcp'],
  ['query', 'https://mcp.exemplo.com/mcp?x=1'],
  ['outro host', 'https://outro.exemplo.com/mcp'],
  ['outra porta', 'https://mcp.exemplo.com:8443/mcp'],
  ['outro esquema', 'http://mcp.exemplo.com/mcp'],
];

describe('urlChanged', () => {
  it.each(keeps)('%s não conta como mudança', (_, url) => {
    expect(urlChanged(SAVED, url)).toBe(false);
  });

  it.each(changes)('%s conta como mudança', (_, url) => {
    expect(urlChanged(SAVED, url)).toBe(true);
  });

  it('apara também a URL salva, que o cadastro grava como recebeu', () => {
    expect(urlChanged(' ' + SAVED, SAVED)).toBe(false);
  });
});
