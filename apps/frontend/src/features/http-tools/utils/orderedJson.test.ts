import { describe, expect, it } from 'vitest';
import {
  Ordered,
  fromPlain,
  keysOf,
  member,
  parseOrderedJson,
  stringifyOrderedJson,
  toPlain,
} from './orderedJson';

describe('orderedJson', () => {
  it('mantém a ordem das chaves numéricas, que o JSON.parse reordena', () => {
    const text = '{"zeta":1,"10":2,"alfa":{"b":true,"2":null,"a":"x"}}';

    const tree = parseOrderedJson(text);

    expect(keysOf(tree)).toEqual(['zeta', '10', 'alfa']);
    expect(keysOf(member(tree, 'alfa'))).toEqual(['b', '2', 'a']);
    expect(stringifyOrderedJson(tree)).toBe(text);
    // A premissa do D3: o JSON.parse põe "10" na frente.
    expect(Object.keys(JSON.parse(text) as object)).toEqual(['10', 'zeta', 'alfa']);
  });

  it('escapes e unicode, ida e volta', () => {
    const text = String.raw`{"t":"a\"b\\c\/d\b\f\n\r\té☃ ☃ 😀"}`;

    const tree = parseOrderedJson(text);

    expect(toPlain(tree)).toEqual(JSON.parse(text));
    expect(JSON.parse(stringifyOrderedJson(tree))).toEqual(JSON.parse(text));
  });

  it('números com o texto lido', () => {
    const tree = parseOrderedJson('[0, -1, 1.0, 2.50, 1e3, -3.2E-4, 12345678901234567890]');

    expect(stringifyOrderedJson(tree)).toBe('[0,-1,1.0,2.50,1e3,-3.2E-4,12345678901234567890]');
    expect(toPlain(tree)).toEqual([0, -1, 1, 2.5, 1000, -0.00032, Number('12345678901234567890')]);
  });

  it('aninhamento e vazios, iguais ao JSON.parse fora das chaves numéricas', () => {
    const samples = [
      '{}',
      '[]',
      '{"a":[{"b":[[],{}]},null,false,true,"s"],"c":{"d":{"e":{"f":1}}}}',
      ' \n\t{ "a" : [ 1 , 2 ] }\r\n',
      '"só texto"',
      'null',
    ];
    for (const sample of samples) {
      const tree = parseOrderedJson(sample);
      expect(toPlain(tree)).toEqual(JSON.parse(sample));
      expect(stringifyOrderedJson(tree)).toBe(JSON.stringify(JSON.parse(sample)));
      expect(stringifyOrderedJson(tree, 2)).toBe(JSON.stringify(JSON.parse(sample), null, 2));
    }
  });

  it.each([
    '',
    '{',
    '{"a":1,}',
    '[1,]',
    '{"a" 1}',
    "{'a':1}",
    '01',
    '1.',
    '"a\\x"',
    '"\u0001"',
    'tru',
    '{} x',
    '"\\u12"',
  ])('recusa o inválido %j como o JSON.parse', (sample) => {
    expect(() => JSON.parse(sample)).toThrow(SyntaxError);
    expect(() => parseOrderedJson(sample)).toThrow(SyntaxError);
  });

  it('fromPlain usa a Ordered como está e tira o undefined', () => {
    const body = parseOrderedJson('{"10":1,"a":2}');

    const tree = fromPlain({ method: 'POST', timeoutSeconds: null, skip: undefined, body: new Ordered(body) });

    expect(stringifyOrderedJson(tree)).toBe('{"method":"POST","timeoutSeconds":null,"body":{"10":1,"a":2}}');
  });

  it('member e keysOf fora de um objeto', () => {
    const tree = parseOrderedJson('[1]');
    expect(member(tree, 'a')).toBeUndefined();
    expect(keysOf(tree)).toEqual([]);
    expect(member(undefined, 'a')).toBeUndefined();
  });
});
