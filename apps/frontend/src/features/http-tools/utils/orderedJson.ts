// JSON com a ordem das chaves preservada (change telas-da-operacao, D3).
//
// O `JSON.parse` do navegador põe na frente, em ordem numérica, as chaves que parecem índice de array ("10",
// "2"). O nome de um campo do body pode ser só dígitos, e a ordem do body é a que o modelo vê (#343 guarda o
// body numa coluna `json` justamente para não reordenar). Por isso o body da operação, o `function` da prévia e o
// body do pedido do teste são lidos por este parser, para uma árvore com as propriedades em lista, e escritos da
// mesma árvore, sem passar por objeto JS.

export type OrderedJson =
  | { kind: 'object'; entries: [string, OrderedJson][] }
  | { kind: 'array'; items: OrderedJson[] }
  | { kind: 'string'; value: string }
  // O número fica com o texto lido: reescrever pelo `Number` mudaria `1.0` para `1` e perderia dígitos.
  | { kind: 'number'; raw: string }
  | { kind: 'boolean'; value: boolean }
  | { kind: 'null' };

const NUMBER = /-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?/y;
const ESCAPES: Record<string, string> = {
  '"': '"',
  '\\': '\\',
  '/': '/',
  b: '\b',
  f: '\f',
  n: '\n',
  r: '\r',
  t: '\t',
};

class Parser {
  private index = 0;

  private readonly text: string;

  constructor(text: string) {
    this.text = text;
  }

  parse(): OrderedJson {
    const value = this.value();
    this.whitespace();
    if (this.index !== this.text.length) this.fail('texto depois do fim do JSON');
    return value;
  }

  private fail(reason: string): never {
    throw new SyntaxError(`JSON inválido na posição ${this.index}: ${reason}.`);
  }

  private whitespace() {
    while (this.index < this.text.length && ' \t\n\r'.includes(this.text[this.index])) this.index++;
  }

  private value(): OrderedJson {
    this.whitespace();
    const char = this.text[this.index];
    if (char === '{') return this.object();
    if (char === '[') return this.array();
    if (char === '"') return { kind: 'string', value: this.string() };
    if (this.text.startsWith('true', this.index)) {
      this.index += 4;
      return { kind: 'boolean', value: true };
    }
    if (this.text.startsWith('false', this.index)) {
      this.index += 5;
      return { kind: 'boolean', value: false };
    }
    if (this.text.startsWith('null', this.index)) {
      this.index += 4;
      return { kind: 'null' };
    }
    NUMBER.lastIndex = this.index;
    const match = NUMBER.exec(this.text);
    if (match && match[0].length > 0) {
      this.index += match[0].length;
      return { kind: 'number', raw: match[0] };
    }
    return this.fail(char === undefined ? 'fim inesperado' : `caractere inesperado '${char}'`);
  }

  private object(): OrderedJson {
    this.index++;
    const entries: [string, OrderedJson][] = [];
    this.whitespace();
    if (this.text[this.index] === '}') {
      this.index++;
      return { kind: 'object', entries };
    }
    for (;;) {
      this.whitespace();
      if (this.text[this.index] !== '"') this.fail('esperava o nome de uma propriedade');
      const key = this.string();
      this.whitespace();
      if (this.text[this.index] !== ':') this.fail("esperava ':'");
      this.index++;
      entries.push([key, this.value()]);
      this.whitespace();
      const next = this.text[this.index++];
      if (next === '}') return { kind: 'object', entries };
      if (next !== ',') this.fail("esperava ',' ou '}'");
    }
  }

  private array(): OrderedJson {
    this.index++;
    const items: OrderedJson[] = [];
    this.whitespace();
    if (this.text[this.index] === ']') {
      this.index++;
      return { kind: 'array', items };
    }
    for (;;) {
      items.push(this.value());
      this.whitespace();
      const next = this.text[this.index++];
      if (next === ']') return { kind: 'array', items };
      if (next !== ',') this.fail("esperava ',' ou ']'");
    }
  }

  private string(): string {
    this.index++;
    let result = '';
    for (;;) {
      const char = this.text[this.index++];
      if (char === undefined) this.fail('texto sem fim');
      if (char === '"') return result;
      if (char < ' ') this.fail('caractere de controle no texto');
      if (char !== '\\') {
        result += char;
        continue;
      }
      const escape = this.text[this.index++];
      if (escape === 'u') {
        const hex = this.text.slice(this.index, this.index + 4);
        if (!/^[0-9a-fA-F]{4}$/.test(hex)) this.fail('escape \\u inválido');
        result += String.fromCharCode(parseInt(hex, 16));
        this.index += 4;
      } else if (escape in ESCAPES) {
        result += ESCAPES[escape];
      } else {
        this.fail('escape inválido');
      }
    }
  }
}

/** Lê o texto JSON para a árvore ordenada. Lança `SyntaxError` com JSON inválido, como o `JSON.parse`. */
export function parseOrderedJson(text: string): OrderedJson {
  return new Parser(text).parse();
}

/** Escreve a árvore na ordem dela; com `indent`, indentado como o `JSON.stringify(valor, null, indent)`. */
export function stringifyOrderedJson(value: OrderedJson, indent = 0): string {
  const pad = (depth: number) => (indent > 0 ? '\n' + ' '.repeat(indent * depth) : '');
  const colon = indent > 0 ? ': ' : ':';
  const write = (node: OrderedJson, depth: number): string => {
    switch (node.kind) {
      case 'string':
        return JSON.stringify(node.value);
      case 'number':
        return node.raw;
      case 'boolean':
        return node.value ? 'true' : 'false';
      case 'null':
        return 'null';
      case 'array':
        if (node.items.length === 0) return '[]';
        return `[${node.items.map((item) => pad(depth + 1) + write(item, depth + 1)).join(',')}${pad(depth)}]`;
      case 'object':
        if (node.entries.length === 0) return '{}';
        return `{${node.entries
          .map(([key, item]) => `${pad(depth + 1)}${JSON.stringify(key)}${colon}${write(item, depth + 1)}`)
          .join(',')}${pad(depth)}}`;
    }
  };
  return write(value, 0);
}

/**
 * Converte um valor JS na árvore, na ordem de iteração do objeto, e uma `Ordered` como está. Só para o que a tela
 * monta e não tem chave numérica (os campos do contrato); o body passa como `Ordered`. `undefined` some do objeto.
 */
export function fromPlain(value: unknown): OrderedJson {
  if (value === null || value === undefined) return { kind: 'null' };
  if (typeof value === 'string') return { kind: 'string', value };
  if (typeof value === 'number') return { kind: 'number', raw: JSON.stringify(value) };
  if (typeof value === 'boolean') return { kind: 'boolean', value };
  if (Array.isArray(value)) return { kind: 'array', items: value.map(fromPlain) };
  if (value instanceof Ordered) return value.tree;
  return {
    kind: 'object',
    entries: Object.entries(value as Record<string, unknown>)
      .filter(([, item]) => item !== undefined)
      .map(([key, item]) => [key, fromPlain(item)]),
  };
}

/** A árvore como valor JS. Perde a ordem das chaves numéricas: só para o que não depende dela. */
export function toPlain(value: OrderedJson): unknown {
  switch (value.kind) {
    case 'string':
      return value.value;
    case 'number':
      return Number(value.raw);
    case 'boolean':
      return value.value;
    case 'null':
      return null;
    case 'array':
      return value.items.map(toPlain);
    case 'object':
      return Object.fromEntries(value.entries.map(([key, item]) => [key, toPlain(item)]));
  }
}

/** A propriedade `key` de um objeto da árvore, ou indefinido. */
export function member(value: OrderedJson | undefined, key: string): OrderedJson | undefined {
  if (value?.kind !== 'object') return undefined;
  return value.entries.find(([name]) => name === key)?.[1];
}

/** As chaves de um objeto da árvore, na ordem. */
export function keysOf(value: OrderedJson | undefined): string[] {
  return value?.kind === 'object' ? value.entries.map(([key]) => key) : [];
}

/**
 * Uma árvore posta dentro de um valor JS montado pela tela (o rascunho com o body): `fromPlain` a usa como está,
 * na ordem dela, em vez de iterar um objeto.
 */
export class Ordered {
  readonly tree: OrderedJson;

  constructor(tree: OrderedJson) {
    this.tree = tree;
  }
}
