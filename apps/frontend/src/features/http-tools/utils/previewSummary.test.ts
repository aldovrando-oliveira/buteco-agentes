import { describe, expect, it } from 'vitest';
import { parseOrderedJson } from './orderedJson';
import { previewSummary } from './previewSummary';

describe('previewSummary', () => {
  it('conta da resposta: parâmetros do modelo, fixos, campos do body em todos os níveis e o tamanho', () => {
    const functionText =
      '{"name":"f","description":"d","parameters":{"type":"object","properties":{"id":{"type":"string"},' +
      '"body":{"type":"object","properties":{"a":{"type":"string"},"b":{"type":"object","properties":' +
      '{"c":{"type":"string"}}},"d":{"type":"array","items":{"type":"object","properties":{"e":{"type":"string"}}}}}}},' +
      '"required":["id","body"],"additionalProperties":false}}';

    const summary = previewSummary({
      function: parseOrderedJson(functionText),
      request: {
        method: 'POST',
        url: 'u',
        fixedValues: [{ name: 'api_key', location: 'Query', value: '********', secret: true }],
        timeoutSeconds: 15,
        responseMaxCharacters: 8000,
      },
    });

    expect(summary).toEqual({ modelParameters: 1, fixedValues: 1, bodyFields: 5, functionCharacters: functionText.length });
  });
});
