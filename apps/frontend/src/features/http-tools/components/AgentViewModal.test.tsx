import { describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import { BEARER_TOOL, renderPlain } from '../test/fixtures';
import { parseOrderedJson, stringifyOrderedJson } from '../utils/orderedJson';
import { AGENT_VIEW_NOTE, AgentViewModal } from './AgentViewModal';

const FUNCTION_TEXT =
  '{"name":"criar_pedido","description":"Cria.","parameters":{"type":"object","properties":{"body":{"type":"object",' +
  '"properties":{"zeta":{"type":"string"},"10":{"type":"integer"}}}},"required":["body"],"additionalProperties":false}}';

const PREVIEW = {
  function: parseOrderedJson(FUNCTION_TEXT),
  request: {
    method: 'POST',
    url: 'https://pedidos.exemplo.test/api/pedidos',
    fixedValues: [
      { name: 'api_key', location: 'Query' as const, value: '********', secret: true },
      { name: 'canal', location: 'Header' as const, value: 'wa', secret: false },
    ],
    timeoutSeconds: 20,
    responseMaxCharacters: 12000,
  },
};

describe('AgentViewModal', () => {
  it('o JSON da função na ordem da resposta, só indentado', () => {
    renderPlain(<AgentViewModal tool={BEARER_TOOL} preview={PREVIEW} onClose={vi.fn()} />);

    const shown = screen.getByTestId('agent-view-function').textContent!;
    expect(shown).toBe(stringifyOrderedJson(parseOrderedJson(FUNCTION_TEXT), 2));
    expect(shown.indexOf('"zeta"')).toBeLessThan(shown.indexOf('"10"'));
  });

  it('o resumo, o que fica na ferramenta e a nota', () => {
    renderPlain(<AgentViewModal tool={BEARER_TOOL} preview={PREVIEW} onClose={vi.fn()} />);

    const summary = screen.getByTestId('agent-view-summary');
    expect(summary).toHaveTextContent('Parâmetros do modelo0');
    expect(summary).toHaveTextContent('Valores fixos2');
    expect(summary).toHaveTextContent('Campos no body2');
    expect(summary).toHaveTextContent(`${FUNCTION_TEXT.length} caracteres`);
    const stays = screen.getByTestId('agent-view-stays');
    expect(stays).toHaveTextContent('POST');
    expect(stays).toHaveTextContent('https://pedidos.exemplo.test/api/pedidos');
    expect(stays).toHaveTextContent('Timeout: 20 s · Limite da resposta: 12.000 caracteres');
    expect(screen.getAllByTestId('agent-view-fixed-value').map((cell) => cell.textContent)).toEqual(['********', 'wa']);
    expect(screen.getByTestId('agent-view-credential')).toHaveTextContent('Bearer Token');
    expect(screen.getByTestId('agent-view-note')).toHaveTextContent(AGENT_VIEW_NOTE);
  });

  it('Ferramenta sem autenticação', () => {
    renderPlain(<AgentViewModal tool={{ ...BEARER_TOOL, authType: 'None' }} preview={PREVIEW} onClose={vi.fn()} />);
    expect(screen.getByTestId('agent-view-credential')).toHaveTextContent('Autenticação: Nenhuma');
  });

  it('sem prévia, fechado', () => {
    renderPlain(<AgentViewModal tool={BEARER_TOOL} preview={null} onClose={vi.fn()} />);
    expect(screen.queryByTestId('agent-view-function')).not.toBeInTheDocument();
  });
});
