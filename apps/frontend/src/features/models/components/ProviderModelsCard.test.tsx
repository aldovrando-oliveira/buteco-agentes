import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MantineProvider } from '@mantine/core';
import { theme } from '../../../theme';
import { ProviderModelsCard, type ProviderModelsCardProps } from './ProviderModelsCard';
import { GEMINI_SEM_CHAVE, OPENAI } from '../test/fixtures';

function renderCard(props: Partial<ProviderModelsCardProps> = {}) {
  const onOpenPanel = vi.fn();
  render(
    <MantineProvider theme={theme}>
      <ProviderModelsCard
        provider={OPENAI}
        panelOpen={false}
        notice={null}
        onOpenPanel={onOpenPanel}
        table={<p>tabela</p>}
        {...props}
      />
    </MantineProvider>,
  );
  return { onOpenPanel };
}

describe('ProviderModelsCard', () => {
  it('com a chave: o nome, o selo, "Habilitar modelo" e a tabela', async () => {
    const { onOpenPanel } = renderCard();

    expect(screen.getByRole('region', { name: 'OpenAI' })).toBeInTheDocument();
    expect(screen.getByText('Chave configurada')).toBeInTheDocument();
    expect(screen.getByText('tabela')).toBeInTheDocument();
    await userEvent.click(screen.getByRole('button', { name: 'Habilitar modelo' }));
    expect(onOpenPanel).toHaveBeenCalled();
  });

  it('sem a chave: o selo, o aviso sem role de alerta, e o botão desabilitado', () => {
    renderCard({ provider: GEMINI_SEM_CHAVE });

    expect(screen.getByText('Sem chave no ambiente')).toBeInTheDocument();
    expect(screen.getByRole('note')).toHaveTextContent(/^A chave deste provedor não está no ambiente/);
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Habilitar modelo' })).toBeDisabled();
  });

  it('com o painel aberto, o botão do cabeçalho sai e o painel aparece', () => {
    renderCard({ panelOpen: true, panel: <p>painel</p> });

    expect(screen.queryByRole('button', { name: 'Habilitar modelo' })).not.toBeInTheDocument();
    expect(screen.getByText('painel')).toBeInTheDocument();
  });

  it('a faixa de aviso é status', () => {
    renderCard({ notice: 'gpt-4o habilitado. Já pode ser escolhido no formulário de agente.' });

    expect(screen.getByRole('status')).toHaveTextContent('gpt-4o habilitado.');
  });

  it('sem modelo, o texto pela chave, e não a tabela', () => {
    renderCard({ provider: { ...OPENAI, models: [] } });

    expect(screen.queryByText('tabela')).not.toBeInTheDocument();
    expect(screen.getByText(/Ele aparece no formulário de agente, mas sem modelo para escolher\.$/)).toBeInTheDocument();
  });
});
