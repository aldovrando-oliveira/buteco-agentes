import { describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import { BEARER_TOOL, renderPlain } from '../test/fixtures';
import { emptyDraft, type OperationDraft } from '../utils/operationDraft';
import { OperationForm } from './OperationForm';

function renderForm(draft: Partial<OperationDraft> = {}) {
  return renderPlain(
    <OperationForm
      tool={BEARER_TOOL}
      draft={{ ...emptyDraft(), ...draft }}
      onChange={vi.fn()}
      errors={{}}
      alert={null}
      submitLabel="Cadastrar"
      submitting={false}
      onSubmit={vi.fn()}
      onCancel={vi.fn()}
    />,
  );
}

const sections = () => screen.getAllByTestId(/^section-/).map((section) => section.dataset.testid);

describe('OperationForm', () => {
  it('as cinco seções na ordem num POST, e sem Body num GET', () => {
    const post = renderForm({ method: 'POST' });
    expect(sections()).toEqual([
      'section-request',
      'section-function',
      'section-parameters',
      'section-body',
      'section-limits',
    ]);
    post.unmount();

    renderForm({ method: 'GET' });
    expect(sections()).not.toContain('section-body');
  });

  it('as ajudas do nome, da descrição, da confirmação e dos limites', () => {
    renderForm();

    expect(screen.getByText('Letra ou _ no início; letras, dígitos, _ e -; sem "__"; até 64 caracteres.')).toBeInTheDocument();
    expect(
      screen.getByText('Diga do que trata e do que não trata: é o que o modelo lê para decidir quando chamar.'),
    ).toBeInTheDocument();
    expect(screen.getByText('O modelo pode ignorar; não é uma trava.')).toBeInTheDocument();
    expect(screen.getByText('De 1 a 30 s.')).toBeInTheDocument();
    expect(screen.getByText('De 1.000 a 20.000.')).toBeInTheDocument();
    expect(screen.getByLabelText('Timeout (segundos)')).toHaveAttribute('placeholder', 'Padrão da ferramenta: 15 s');
    expect(document.body.textContent?.toLowerCase()).not.toMatch(/segur/);
  });

  it('as ações no fim: Cadastrar e Cancelar, nesta ordem', () => {
    renderForm();
    const submit = screen.getByRole('button', { name: 'Cadastrar' });
    expect([...submit.parentElement!.querySelectorAll('button')].map((button) => button.textContent)).toEqual([
      'Cadastrar',
      'Cancelar',
    ]);
  });

  it('o erro da API no campo', () => {
    renderPlain(
      <OperationForm
        tool={BEARER_TOOL}
        draft={emptyDraft()}
        onChange={vi.fn()}
        errors={{ path: 'O path é inválido.', timeoutSeconds: 'O timeout vai de 1 a 30 s.' }}
        alert={null}
        submitLabel="Salvar"
        submitting={false}
        onSubmit={vi.fn()}
        onCancel={vi.fn()}
      />,
    );
    expect(screen.getByText('O path é inválido.')).toBeInTheDocument();
    expect(screen.getByText('O timeout vai de 1 a 30 s.')).toBeInTheDocument();
  });
});
