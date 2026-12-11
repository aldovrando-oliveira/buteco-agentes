import { describe, expect, it } from 'vitest';
import { param, secretParam } from '../test/fixtures';
import {
  discardedSecrets,
  keepsSavedSecret,
  newParameterRow,
  parameterInput,
  rowsFromParameters,
  type ParameterRow,
} from './operationParameters';
import { pathVariableLabels } from './pathVariables';

const savedRows = () =>
  rowsFromParameters([
    param('id', { location: 'Path', required: true, description: 'Número.' }),
    secretParam('api_key'),
  ]);

const edit = (rows: ParameterRow[], index: number, change: Partial<ParameterRow>) =>
  rows.map((row, position) => (position === index ? { ...row, ...change } : row));

describe('parameterInput (D5)', () => {
  it('Modelo: sem valor fixo nem secret, com a descrição', () => {
    const [id] = savedRows();
    expect(parameterInput(id)).toEqual({
      name: 'id',
      location: 'Path',
      type: 'String',
      source: 'Model',
      required: true,
      description: 'Número.',
    });
  });

  it('Modelo no path vai sempre obrigatório', () => {
    const row = { ...newParameterRow(), name: 'x', location: 'Path' as const, required: false };
    expect(parameterInput(row).required).toBe(true);
  });

  it('Fixo não secreto: o valor, sem descrição', () => {
    const row = { ...newParameterRow(), name: 'canal', source: 'Fixed' as const, fixedValue: 'wa', description: 'x' };
    expect(parameterInput(row)).toEqual({
      name: 'canal',
      location: 'Query',
      type: 'String',
      source: 'Fixed',
      fixedValue: 'wa',
    });
  });

  // GUARDA G114: reprova com o secreto gravado enviado com fixedValue "" em vez de sem a chave.
  it('secreto gravado sem nada digitado: manter, sem a chave fixedValue', () => {
    const [, apiKey] = savedRows();

    const input = parameterInput(apiKey);

    expect(keepsSavedSecret(apiKey)).toBe(true);
    expect(input).toEqual({ name: 'api_key', location: 'Query', type: 'String', source: 'Fixed', secret: true });
    expect(input).not.toHaveProperty('fixedValue');
  });

  // GUARDA G131: reprova com o digitado e apagado enviado como fixedValue "".
  it('digitado e apagado volta a manter', () => {
    const typed = { ...savedRows()[1], fixedValue: 'novo' };
    const erased = { ...typed, fixedValue: '' };

    expect(parameterInput(erased)).not.toHaveProperty('fixedValue');
    expect(keepsSavedSecret(erased)).toBe(true);
  });

  it('trocar: o valor digitado', () => {
    const row = { ...savedRows()[1], fixedValue: 'segredo-novo' };
    expect(parameterInput(row)).toMatchObject({ secret: true, fixedValue: 'segredo-novo' });
    expect(keepsSavedSecret(row)).toBe(false);
  });

  it('renomeado sem valor: não mantém, mas vai sem a chave e a API recusa', () => {
    const row = { ...savedRows()[1], name: 'key' };
    expect(keepsSavedSecret(row)).toBe(false);
    expect(parameterInput(row)).not.toHaveProperty('fixedValue');
  });

  it('secreto novo sem valor também nunca vai com ""', () => {
    const row = { ...newParameterRow(), name: 'k', source: 'Fixed' as const, secret: true };
    expect(parameterInput(row)).not.toHaveProperty('fixedValue');
  });

  it('a linha lida do secreto não traz valor nenhum', () => {
    const [row] = rowsFromParameters([{ ...secretParam('api_key'), fixedValue: 'NUNCA' }]);
    expect(row.fixedValue).toBe('');
  });
});

describe('discardedSecrets (D5)', () => {
  it('sem mudança, nada', () => {
    const rows = savedRows();
    expect(discardedSecrets(rows, rows)).toEqual([]);
  });

  it.each([
    ['Secreto desmarcado', (rows: ParameterRow[]) => edit(rows, 1, { secret: false })],
    ['trocado para Modelo', (rows: ParameterRow[]) => edit(rows, 1, { source: 'Model' })],
    ['linha removida', (rows: ParameterRow[]) => rows.slice(0, 1)],
  ])('%s descarta', (_, change) => {
    const rows = savedRows();
    expect(discardedSecrets(rows, change(rows))).toEqual([{ name: 'api_key', location: 'Query' }]);
  });

  it('remarcar antes de salvar volta a manter', () => {
    const rows = savedRows();
    const unchecked = edit(rows, 1, { secret: false });
    expect(discardedSecrets(rows, edit(unchecked, 1, { secret: true }))).toEqual([]);
  });

  it('pela key da linha, e não pela posição', () => {
    const rows = savedRows();
    const reordered = [rows[1], newParameterRow(), rows[0]];
    expect(discardedSecrets(rows, reordered)).toEqual([]);
  });

  it('renomear não é descarte', () => {
    const rows = savedRows();
    expect(discardedSecrets(rows, edit(rows, 1, { name: 'key' }))).toEqual([]);
  });
});

describe('pathVariableLabels', () => {
  it('declarada e sem parâmetro, sem repetir', () => {
    const rows = rowsFromParameters([param('lojaId', { location: 'Path' }), param('id', { location: 'Query' })]);
    expect(pathVariableLabels('/lojas/{lojaId}/pedidos/{id}/{id}', rows)).toEqual([
      { name: 'lojaId', declared: true },
      { name: 'id', declared: false },
    ]);
  });

  it('sem variável, nada', () => {
    expect(pathVariableLabels('/pedidos', [])).toEqual([]);
  });
});
