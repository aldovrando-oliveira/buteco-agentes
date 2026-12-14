import { member, stringifyOrderedJson, type OrderedJson } from './orderedJson';

// A árvore do body é o estado do editor, e o JSON Schema do subconjunto da API é a saída (change
// telas-da-operacao, D4). A tela não confere as regras do subconjunto (níveis, quantidade, nome): é a API, com o
// 400 em `body`.

export type BodyFieldKind =
  | 'string'
  | 'integer'
  | 'number'
  | 'boolean'
  | 'enum'
  | 'object'
  | 'array-object'
  | 'array-string';

export interface BodyField {
  id: string;
  name: string;
  kind: BodyFieldKind;
  required: boolean;
  description: string;
  // Só no enum.
  enumValues: string[];
  // Só no integer e no number; texto, como digitado.
  minimum: string;
  // Só na string; texto, como digitado.
  maxLength: string;
  // Só no object e no array de objeto.
  children: BodyField[];
}

let nextId = 0;
export function newBodyField(overrides: Partial<BodyField> = {}): BodyField {
  nextId += 1;
  return {
    id: `campo-${nextId}`,
    name: '',
    kind: 'string',
    required: false,
    description: '',
    enumValues: [],
    minimum: '',
    maxLength: '',
    children: [],
    ...overrides,
  };
}

export const hasChildren = (kind: BodyFieldKind) => kind === 'object' || kind === 'array-object';

const JSON_NUMBER = /^-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?$/;

const str = (value: string): OrderedJson => ({ kind: 'string', value });
// O número digitado vai como número quando é número JSON; senão, como texto, e a API recusa no `body`.
const num = (value: string): OrderedJson =>
  JSON_NUMBER.test(value.trim()) ? { kind: 'number', raw: value.trim() } : str(value);

function objectSchema(fields: BodyField[]): [string, OrderedJson][] {
  const entries: [string, OrderedJson][] = [['type', str('object')]];
  entries.push(['properties', { kind: 'object', entries: fields.map((field) => [field.name, fieldSchema(field)]) }]);
  const required = fields.filter((field) => field.required).map((field) => str(field.name));
  if (required.length > 0) entries.push(['required', { kind: 'array', items: required }]);
  return entries;
}

function fieldSchema(field: BodyField): OrderedJson {
  const entries: [string, OrderedJson][] = [];
  const description: [string, OrderedJson][] = field.description.trim()
    ? [['description', str(field.description.trim())]]
    : [];
  switch (field.kind) {
    case 'string':
      entries.push(['type', str('string')], ...description);
      if (field.maxLength.trim()) entries.push(['maxLength', num(field.maxLength)]);
      break;
    case 'integer':
    case 'number':
      entries.push(['type', str(field.kind)], ...description);
      if (field.minimum.trim()) entries.push(['minimum', num(field.minimum)]);
      break;
    case 'boolean':
      entries.push(['type', str('boolean')], ...description);
      break;
    case 'enum':
      entries.push(['type', str('string')], ...description, [
        'enum',
        { kind: 'array', items: field.enumValues.map(str) },
      ]);
      break;
    case 'object': {
      const [type, ...rest] = objectSchema(field.children);
      entries.push(type, ...description, ...rest);
      break;
    }
    case 'array-object':
      entries.push(['type', str('array')], ...description, [
        'items',
        { kind: 'object', entries: objectSchema(field.children) },
      ]);
      break;
    case 'array-string':
      entries.push(['type', str('array')], ...description, [
        'items',
        { kind: 'object', entries: [['type', str('string')]] },
      ]);
      break;
  }
  return { kind: 'object', entries };
}

/** A árvore como JSON Schema, na ordem dela em todos os níveis; nulo sem campo (o body não é enviado). */
export function treeToSchema(fields: BodyField[]): OrderedJson | null {
  if (fields.length === 0) return null;
  return { kind: 'object', entries: objectSchema(fields) };
}

const text = (node: OrderedJson | undefined) => (node?.kind === 'string' ? node.value : undefined);
const raw = (node: OrderedJson | undefined) =>
  node?.kind === 'number' ? node.raw : node?.kind === 'string' ? node.value : '';

function fieldsOf(schema: OrderedJson | undefined): BodyField[] | null {
  const properties = member(schema, 'properties');
  if (properties?.kind !== 'object') return null;
  const required = member(schema, 'required');
  const requiredNames =
    required?.kind === 'array' ? required.items.map((item) => text(item)).filter(Boolean) : [];
  const fields: BodyField[] = [];
  for (const [name, node] of properties.entries) {
    const field = fieldOf(name, node, requiredNames.includes(name));
    if (!field) return null;
    fields.push(field);
  }
  return fields;
}

function fieldOf(name: string, node: OrderedJson, required: boolean): BodyField | null {
  const type = text(member(node, 'type'));
  const base = { name, required, description: text(member(node, 'description')) ?? '' };
  const enumNode = member(node, 'enum');
  if (type === 'string' && enumNode) {
    if (enumNode.kind !== 'array' || enumNode.items.some((item) => item.kind !== 'string')) return null;
    return newBodyField({ ...base, kind: 'enum', enumValues: enumNode.items.map((item) => text(item)!) });
  }
  if (type === 'string') return newBodyField({ ...base, kind: 'string', maxLength: raw(member(node, 'maxLength')) });
  if (type === 'integer' || type === 'number') {
    return newBodyField({ ...base, kind: type, minimum: raw(member(node, 'minimum')) });
  }
  if (type === 'boolean') return newBodyField({ ...base, kind: 'boolean' });
  if (type === 'object') {
    const children = fieldsOf(node);
    return children ? newBodyField({ ...base, kind: 'object', children }) : null;
  }
  if (type === 'array') {
    const items = member(node, 'items');
    const itemType = text(member(items, 'type'));
    if (itemType === 'string') return newBodyField({ ...base, kind: 'array-string' });
    if (itemType === 'object') {
      const children = fieldsOf(items);
      return children ? newBodyField({ ...base, kind: 'array-object', children }) : null;
    }
  }
  return null;
}

/**
 * O JSON Schema lido da API como árvore, ou nulo quando a árvore não o representa exatamente. A conferência é a
 * ida e a volta: se a árvore, escrita de novo, não dá o mesmo texto, o editor não reescreve o body em silêncio
 * (mostra a nota e envia o body como leu).
 */
export function schemaToTree(schema: OrderedJson): BodyField[] | null {
  if (text(member(schema, 'type')) !== 'object') return null;
  const fields = fieldsOf(schema);
  if (!fields || fields.length === 0) return null;
  const back = treeToSchema(fields);
  return back && stringifyOrderedJson(back) === stringifyOrderedJson(schema) ? fields : null;
}

/** Remove o campo `id` e tudo dentro dele. */
export function removeField(fields: BodyField[], id: string): BodyField[] {
  return fields
    .filter((field) => field.id !== id)
    .map((field) => ({ ...field, children: removeField(field.children, id) }));
}

/** Troca o campo `id` pelo resultado de `change`, em qualquer nível. */
export function updateField(fields: BodyField[], id: string, change: (field: BodyField) => BodyField): BodyField[] {
  return fields.map((field) =>
    field.id === id ? change(field) : { ...field, children: updateField(field.children, id, change) },
  );
}

/** Acrescenta um campo vazio dentro do campo `parentId`, ou na raiz sem ele. */
export function addField(fields: BodyField[], parentId?: string): BodyField[] {
  if (!parentId) return [...fields, newBodyField()];
  return updateField(fields, parentId, (field) => ({ ...field, children: [...field.children, newBodyField()] }));
}

/** Quantos campos a árvore tem, em todos os níveis. */
export function countFields(fields: BodyField[]): number {
  return fields.reduce((total, field) => total + 1 + countFields(field.children), 0);
}
