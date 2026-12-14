import { describe, expect, it } from 'vitest';
import {
  addField,
  countFields,
  newBodyField,
  removeField,
  schemaToTree,
  treeToSchema,
  updateField,
  type BodyField,
} from './bodySchema';
import { parseOrderedJson, stringifyOrderedJson } from './orderedJson';

const field = (name: string, overrides: Partial<BodyField> = {}) => newBodyField({ name, ...overrides });

describe('treeToSchema', () => {
  // GUARDA G113: reprova com os campos escritos em ordem alfabética.
  it('os campos na ordem da árvore em todos os níveis, e o required na mesma ordem', () => {
    const tree = [
      field('zeta', { required: true }),
      field('10', { kind: 'integer', required: true, minimum: '1' }),
      field('alfa', { kind: 'object', children: [field('b', { required: true }), field('a', { required: true })] }),
    ];

    expect(stringifyOrderedJson(treeToSchema(tree)!)).toBe(
      '{"type":"object","properties":{"zeta":{"type":"string"},"10":{"type":"integer","minimum":1},' +
        '"alfa":{"type":"object","properties":{"b":{"type":"string"},"a":{"type":"string"}},"required":["b","a"]}},' +
        '"required":["zeta","10"]}',
    );
  });

  it('cada tipo, com descrição e restrições', () => {
    const tree = [
      field('s', { description: ' nome ', maxLength: '10' }),
      field('n', { kind: 'number', minimum: '0.5' }),
      field('b', { kind: 'boolean' }),
      field('e', { kind: 'enum', enumValues: ['a', 'b'] }),
      field('ao', { kind: 'array-object', children: [field('x')] }),
      field('as', { kind: 'array-string', description: 'tags' }),
    ];

    expect(JSON.parse(stringifyOrderedJson(treeToSchema(tree)!))).toEqual({
      type: 'object',
      properties: {
        s: { type: 'string', description: 'nome', maxLength: 10 },
        n: { type: 'number', minimum: 0.5 },
        b: { type: 'boolean' },
        e: { type: 'string', enum: ['a', 'b'] },
        ao: { type: 'array', items: { type: 'object', properties: { x: { type: 'string' } } } },
        as: { type: 'array', description: 'tags', items: { type: 'string' } },
      },
    });
  });

  it('número que não é número vai como texto, para a API recusar', () => {
    const schema = treeToSchema([field('n', { kind: 'integer', minimum: 'abc' })])!;
    expect(stringifyOrderedJson(schema)).toContain('"minimum":"abc"');
  });

  it('sem campo, nulo', () => {
    expect(treeToSchema([])).toBeNull();
  });
});

describe('schemaToTree', () => {
  it('ida e volta, com a ordem lida e a chave numérica', () => {
    const text =
      '{"type":"object","properties":{"zeta":{"type":"string","description":"z","maxLength":5},' +
      '"10":{"type":"integer","minimum":1},"alfa":{"type":"array","items":{"type":"object",' +
      '"properties":{"b":{"type":"string","enum":["x","y"]},"a":{"type":"boolean"}},"required":["a"]}},' +
      '"tags":{"type":"array","items":{"type":"string"}}},"required":["zeta","10"]}';

    const tree = schemaToTree(parseOrderedJson(text));

    expect(tree!.map((item) => item.name)).toEqual(['zeta', '10', 'alfa', 'tags']);
    expect(tree![2].children.map((item) => item.name)).toEqual(['b', 'a']);
    expect(tree![2].children[0].enumValues).toEqual(['x', 'y']);
  });

  it('o required em outra ordem não é reescrito em silêncio', () => {
    const text =
      '{"type":"object","properties":{"a":{"type":"string"},"b":{"type":"string"}},"required":["b","a"]}';
    expect(schemaToTree(parseOrderedJson(text))).toBeNull();
  });

  it.each([
    '{"type":"object","properties":{"a":{"type":"string","format":"email"}}}',
    '{"type":"object","properties":{"a":{"type":"null"}}}',
    '{"type":"object","properties":{"a":{"type":"array","items":{"type":"integer"}}}}',
    '{"type":"object","properties":{"a":{"type":"string","enum":[1,2]}}}',
    '{"type":"array"}',
    '{"type":"object","properties":{}}',
  ])('o que a árvore não representa: %s', (text) => {
    expect(schemaToTree(parseOrderedJson(text))).toBeNull();
  });
});

describe('edição da árvore', () => {
  // GUARDA G122: reprova removendo o object sem os filhos.
  it('remover um object remove os campos dentro dele', () => {
    const parent = field('pai', { kind: 'object', children: [field('a'), field('b')] });
    const tree = [field('x'), parent];

    const after = removeField(tree, parent.id);

    expect(after.map((item) => item.name)).toEqual(['x']);
    expect(countFields(after)).toBe(1);
    expect(treeToSchema(after) && stringifyOrderedJson(treeToSchema(after)!)).not.toContain('"a"');
  });

  it('acrescentar dentro e trocar em qualquer nível', () => {
    const parent = field('pai', { kind: 'object' });
    let tree = addField([parent], parent.id);
    const child = tree[0].children[0];
    tree = updateField(tree, child.id, (item) => ({ ...item, name: 'filho' }));
    tree = addField(tree);

    expect(tree[0].children[0].name).toBe('filho');
    expect(tree).toHaveLength(2);
    expect(countFields(tree)).toBe(3);
  });
});
