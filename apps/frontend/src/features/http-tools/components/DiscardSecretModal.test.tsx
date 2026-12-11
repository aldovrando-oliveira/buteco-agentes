import { describe, expect, it, vi } from 'vitest';
import { screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { renderPlain } from '../test/fixtures';
import { DiscardSecretModal } from './DiscardSecretModal';

describe('DiscardSecretModal', () => {
  it('lista os secretos, avisa que não volta, e separa Voltar de Descartar e salvar', async () => {
    const user = userEvent.setup();
    const onBack = vi.fn();
    const onConfirm = vi.fn();
    renderPlain(
      <DiscardSecretModal
        secrets={[
          { name: 'api_key', location: 'Query' },
          { name: 'X-Token', location: 'Header' },
        ]}
        onBack={onBack}
        onConfirm={onConfirm}
      />,
    );

    expect(screen.getByText('Descartar valor secreto?')).toBeInTheDocument();
    expect(screen.getByTestId('discarded-secrets')).toHaveTextContent('api_key (Query)');
    expect(screen.getByTestId('discarded-secrets')).toHaveTextContent('X-Token (Header)');
    expect(screen.getByText('O valor gravado será apagado ao salvar e não volta.')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Voltar' }));
    expect(onBack).toHaveBeenCalled();
    expect(onConfirm).not.toHaveBeenCalled();
    await user.click(screen.getByRole('button', { name: 'Descartar e salvar' }));
    expect(onConfirm).toHaveBeenCalled();
  });

  it('sem secreto, fechado', () => {
    renderPlain(<DiscardSecretModal secrets={[]} onBack={vi.fn()} onConfirm={vi.fn()} />);
    expect(screen.queryByText('Descartar valor secreto?')).not.toBeInTheDocument();
  });
});
