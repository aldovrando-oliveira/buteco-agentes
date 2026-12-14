import { beforeEach, describe, expect, it, vi } from 'vitest';
import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { renderPlain } from '../test/fixtures';
import type { HttpToolOperationInput } from '../types/httpToolOperation';
import { parseOrderedJson } from '../utils/orderedJson';
import { OperationTestModal, SIDE_EFFECTS_CONFIRMATION } from './OperationTestModal';

const testHttpToolOperation = vi.fn();

const PREVIEW = {
  function: parseOrderedJson(
    '{"name":"f","description":"d","parameters":{"type":"object","properties":{"id":{"type":"string"}},"required":["id"],"additionalProperties":false}}',
  ),
  request: { method: 'POST', url: 'u', fixedValues: [], timeoutSeconds: 15, responseMaxCharacters: 8000 },
};

const input = (method: HttpToolOperationInput['method']): HttpToolOperationInput => ({
  method,
  path: '/pedidos/{id}',
  functionName: 'f',
  functionDescription: 'd',
  askConfirmation: false,
  timeoutSeconds: null,
  responseMaxCharacters: null,
  parameters: [],
});

function renderModal(method: HttpToolOperationInput['method']) {
  return renderPlain(
    <OperationTestModal onExecute={testHttpToolOperation} input={input(method)} preview={PREVIEW} onClose={vi.fn()} onEditorErrors={vi.fn()} />,
  );
}

// Colar em vez de digitar: cada tecla renderiza o editor inteiro, e o teste fica caro com a CPU limitada.
async function typeIn(user: ReturnType<typeof userEvent.setup>, element: HTMLElement, text: string) {
  await user.click(element);
  await user.paste(text);
}

beforeEach(() => {
  testHttpToolOperation.mockReset();
  testHttpToolOperation.mockResolvedValue({
    outcome: 'Delivered',
    request: null,
    response: null,
    modelText: 'ok',
    problems: [],
    message: null,
  });
});

describe('OperationTestModal', () => {
  it.each(['POST', 'PUT', 'PATCH'] as const)('%s: o aviso, a caixa desmarcada, e Executar só com ela', async (method) => {
    const user = userEvent.setup();
    renderModal(method);

    expect(screen.getByTestId('side-effects-warning')).toHaveTextContent(`com o verbo ${method}`);
    const box = screen.getByRole('checkbox', { name: SIDE_EFFECTS_CONFIRMATION });
    expect(box).not.toBeChecked();
    expect(screen.getByRole('button', { name: 'Executar' })).toBeDisabled();
    await user.click(screen.getByRole('button', { name: 'Executar' }));
    expect(testHttpToolOperation).not.toHaveBeenCalled();

    await user.click(box);
    await user.click(screen.getByRole('button', { name: 'Executar' }));

    await waitFor(() => expect(testHttpToolOperation).toHaveBeenCalled());
    expect(testHttpToolOperation.mock.calls[0][0].confirmSideEffects).toBe(true);
  });

  it('desmarcar a caixa tira o resultado', async () => {
    const user = userEvent.setup();
    renderModal('POST');
    await user.click(screen.getByRole('checkbox', { name: SIDE_EFFECTS_CONFIRMATION }));
    await user.click(screen.getByRole('button', { name: 'Executar' }));
    expect(await screen.findByTestId('operation-test-result')).toBeInTheDocument();

    await user.click(screen.getByRole('checkbox', { name: SIDE_EFFECTS_CONFIRMATION }));

    expect(screen.queryByTestId('operation-test-result')).not.toBeInTheDocument();
  });

  it('JSON inválido não é enviado', async () => {
    const user = userEvent.setup();
    renderModal('GET');
    await user.click(screen.getByText('JSON'));
    const textarea = screen.getByLabelText('Argumentos em JSON');
    await user.clear(textarea);
    await typeIn(user, textarea, '{"id": ');

    await user.click(screen.getByRole('button', { name: 'Executar' }));

    expect(await screen.findByTestId('arguments-json-error')).toBeInTheDocument();
    expect(testHttpToolOperation).not.toHaveBeenCalled();
  });
});
