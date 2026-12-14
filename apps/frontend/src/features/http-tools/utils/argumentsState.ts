import { member, type OrderedJson } from './orderedJson';

// Os argumentos do "Testar" (change telas-da-operacao, D7): o estado do formulário, montado de
// `function.parameters` da prévia, e os argumentos que saem dele, na ordem do schema.

export type ArgState = { [name: string]: ArgNode };
export type ArgNode = string | string[] | ArgState | ArgState[];

const JSON_NUMBER = /^-?(?:0|[1-9]\d*)(?:\.\d+)?(?:[eE][+-]?\d+)?$/;

export const schemaText = (node: OrderedJson | undefined) => (node?.kind === 'string' ? node.value : undefined);

export function propertiesOf(schema: OrderedJson | undefined): [string, OrderedJson][] {
  const properties = member(schema, 'properties');
  return properties?.kind === 'object' ? properties.entries : [];
}

export const isObjectSchema = (schema: OrderedJson) => schemaText(member(schema, 'type')) === 'object';
export const arrayItems = (schema: OrderedJson) =>
  schemaText(member(schema, 'type')) === 'array' ? member(schema, 'items') : undefined;

/** Os argumentos como o modelo os mandaria, na ordem do schema; o vazio fica de fora. */
export function buildArguments(schema: OrderedJson, state: ArgState): OrderedJson {
  const entries: [string, OrderedJson][] = [];
  for (const [name, property] of propertiesOf(schema)) {
    const value = buildValue(property, state[name]);
    if (value) entries.push([name, value]);
  }
  return { kind: 'object', entries };
}

function buildValue(schema: OrderedJson, node: ArgNode | undefined): OrderedJson | undefined {
  if (node === undefined) return undefined;
  if (isObjectSchema(schema)) {
    const built = buildArguments(schema, (node as ArgState) ?? {});
    return built.kind === 'object' && built.entries.length > 0 ? built : undefined;
  }
  const items = arrayItems(schema);
  if (items) {
    if (isObjectSchema(items)) {
      const list = (node as ArgState[]).map((item) => buildArguments(items, item));
      return list.length > 0 ? { kind: 'array', items: list } : undefined;
    }
    const list = node as string[];
    return list.length > 0 ? { kind: 'array', items: list.map((value) => scalar(items, value)!) } : undefined;
  }
  return scalar(schema, node as string);
}

function scalar(schema: OrderedJson, value: string): OrderedJson | undefined {
  if (value === '') return undefined;
  const type = schemaText(member(schema, 'type'));
  if (type === 'boolean' && (value === 'true' || value === 'false')) return { kind: 'boolean', value: value === 'true' };
  if ((type === 'integer' || type === 'number') && JSON_NUMBER.test(value.trim())) {
    return { kind: 'number', raw: value.trim() };
  }
  return { kind: 'string', value };
}

/** O JSON digitado de volta ao formulário (a troca "JSON" → "Formulário"), pelo schema. */
export function stateFromArguments(schema: OrderedJson, args: OrderedJson): ArgState {
  const state: ArgState = {};
  for (const [name, property] of propertiesOf(schema)) {
    const value = member(args, name);
    if (value) state[name] = nodeFrom(property, value);
  }
  return state;
}

function nodeFrom(schema: OrderedJson, value: OrderedJson): ArgNode {
  if (isObjectSchema(schema)) return stateFromArguments(schema, value);
  const items = arrayItems(schema);
  if (items) {
    const list = value.kind === 'array' ? value.items : [];
    return isObjectSchema(items) ? list.map((item) => stateFromArguments(items, item)) : list.map(scalarText);
  }
  return scalarText(value);
}

export function scalarText(value: OrderedJson): string {
  if (value.kind === 'string') return value.value;
  if (value.kind === 'number') return value.raw;
  if (value.kind === 'boolean') return value.value ? 'true' : 'false';
  return '';
}

