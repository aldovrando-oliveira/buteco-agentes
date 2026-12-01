import { describe, expect, it } from 'vitest';
import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import {
  ANTHROPIC,
  CURATED,
  GEMINI_SEM_CHAVE,
  OPENAI,
  OPENAI_VENDOR,
  enableRoute,
  fakeModelsApi,
  retireRoute,
  vendorRoute,
} from '../test/fixtures';
import { renderModels } from '../test/renderModels';

// Spec `agent-catalog-ui`, "Opções de provedor e modelo refletem a curadoria sem recarregar"
// (change telas-curadoria-modelos, D5, R1; tarefa 5.4, guarda 9.1). Ponta a ponta no router de
// memória: o formulário de novo agente é visitado ANTES da curadoria, e por isso `GET /providers`
// já está no cache quando o Admin habilita e retira. Com a `Infinity` antiga e sem a invalidação,
// a volta ao formulário mostraria a lista velha.

const PROVIDERS = 'GET /providers';

async function opcoesDoModelo(provedor: string) {
  const user = userEvent.setup();
  await user.click(await screen.findByRole('combobox', { name: /provedor/i }));
  await user.click(await screen.findByRole('option', { name: provedor }));
  await user.click(screen.getByRole('combobox', { name: /modelo/i }));
  const opcoes = (await screen.findAllByRole('option')).map((o) => o.textContent);
  await user.keyboard('{Escape}');
  return opcoes;
}

describe('a curadoria chega ao formulário de agente sem recarregar', () => {
  it('habilitar aparece, e retirar some, nas opções do formulário de novo agente', async () => {
    // Um servidor falso com estado: as duas listas leem a mesma lista curada, como no apps/api.
    let openai = OPENAI.models.map((m) => m.id);
    const curada = () => [
      { ...OPENAI, models: openai.map((id) => ({ id, agentCount: 0 })) },
      ANTHROPIC,
      GEMINI_SEM_CHAVE,
    ];
    const api = fakeModelsApi({
      [PROVIDERS]: async () => ({ status: 200, body: [{ id: 'openai', models: [...openai] }] }),
      [CURATED]: async () => ({ status: 200, body: curada() }),
      [vendorRoute('openai')]: { status: 200, body: OPENAI_VENDOR },
      [enableRoute('openai')]: async () => {
        openai = ['gpt-4o', ...openai];
        return { status: 201, body: { provider: 'openai', model: 'gpt-4o' } };
      },
      [retireRoute('openai')]: async () => {
        openai = openai.filter((m) => m !== 'gpt-5.6-luna');
        return { status: 204 };
      },
    });
    const user = userEvent.setup();
    const { router } = renderModels('/agents/new');

    // 1. O formulário antes da curadoria: sem gpt-4o, e `GET /providers` no cache.
    expect(await opcoesDoModelo('openai')).not.toContain('gpt-4o');

    // 2. Habilitar gpt-4o na página Modelos.
    await act(() => router.navigate('/models'));
    await user.click(within(await screen.findByRole('region', { name: 'OpenAI' })).getByRole('button', { name: 'Habilitar modelo' }));
    await user.click(await screen.findByRole('button', { name: 'Habilitar gpt-4o' }));
    await screen.findByText(/gpt-4o habilitado/);

    // 3. De volta ao formulário: gpt-4o entre as opções.
    await act(() => router.navigate('/agents/new'));
    await waitFor(() => expect(api.calls(PROVIDERS).length).toBeGreaterThanOrEqual(2));
    expect(await opcoesDoModelo('openai')).toContain('gpt-4o');

    // 4. Retirar gpt-5.6-luna, e o formulário não o oferece mais.
    await act(() => router.navigate('/models'));
    await user.click(await screen.findByRole('button', { name: 'Retirar gpt-5.6-luna' }));
    await user.click(screen.getByRole('button', { name: 'Retirar modelo' }));
    await screen.findByText('gpt-5.6-luna retirado.');

    await act(() => router.navigate('/agents/new'));
    await waitFor(() => expect(api.calls(PROVIDERS).length).toBeGreaterThanOrEqual(3));
    expect(await opcoesDoModelo('openai')).not.toContain('gpt-5.6-luna');
  });
});
