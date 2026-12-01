import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MantineProvider } from '@mantine/core';
import { theme } from '../../../theme';
import { VendorModelsPanel, type VendorModelsPanelProps } from './VendorModelsPanel';
import { OPENAI_VENDOR } from '../test/fixtures';

// O painel só apresenta o estado que a página traduziu (vendorState.ts).

function renderPanel(props: Partial<VendorModelsPanelProps> = {}) {
  const handlers = { onEnable: vi.fn(), onRetry: vi.fn(), onClose: vi.fn() };
  render(
    <MantineProvider theme={theme}>
      <VendorModelsPanel
        provider="openai"
        state={{ kind: 'lista', data: OPENAI_VENDOR }}
        enabledIds={new Set(['gpt-5.6-sol'])}
        enabling={null}
        notListed={false}
        denied={false}
        {...handlers}
        {...props}
      />
    </MantineProvider>,
  );
  return handlers;
}

describe('VendorModelsPanel', () => {
  it('o selo Habilitado sai de enabledIds, e não do enabled do item', () => {
    renderPanel();

    // `gpt-5.6-luna` vem com `enabled: true` na resposta, mas não está em `enabledIds`.
    expect(screen.getByRole('button', { name: 'Habilitar gpt-5.6-luna' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Habilitar gpt-5.6-sol' })).not.toBeInTheDocument();
    expect(screen.getAllByText('Habilitado')).toHaveLength(1);
  });

  it('Habilitar chama com o id, Fechar fecha', async () => {
    const { onEnable, onClose } = renderPanel();

    await userEvent.click(screen.getByRole('button', { name: 'Habilitar gpt-4o' }));
    await userEvent.click(screen.getByRole('button', { name: 'Fechar' }));

    expect(onEnable).toHaveBeenCalledWith('gpt-4o');
    expect(onClose).toHaveBeenCalled();
  });

  it('o alerta nao-listado acompanha a lista', () => {
    renderPanel({ notListed: true });

    expect(screen.getByRole('alert')).toHaveTextContent(
      'O fornecedor deixou de listar o modelo escolhido. Nada foi habilitado, e a lista abaixo foi atualizada.',
    );
    expect(screen.getAllByTestId('vendor-model')).toHaveLength(7);
  });

  it('a falha tem "Tentar de novo", que chama onRetry', async () => {
    const { onRetry } = renderPanel({ state: { kind: 'erro-outro', status: 503 } });

    expect(screen.getByRole('alert')).toHaveTextContent('(resposta 503)');
    await userEvent.click(screen.getByRole('button', { name: 'Tentar de novo' }));
    expect(onRetry).toHaveBeenCalled();
  });

  it('carregando não mostra lista nem busca', () => {
    renderPanel({ state: { kind: 'carregando' } });

    expect(screen.getByRole('status')).toHaveTextContent('Consultando o fornecedor… Pode levar até 30 segundos.');
    expect(screen.queryByRole('searchbox')).not.toBeInTheDocument();
  });

  it('o 403 da consulta mostra a ação recusada', () => {
    renderPanel({ state: { kind: 'negado' } });

    expect(screen.getByText('Você não tem permissão para esta ação.')).toBeInTheDocument();
  });
});
