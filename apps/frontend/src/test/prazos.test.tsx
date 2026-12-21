import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';

// Os pontos de apoio dos guardas dos prazos da suíte (design.md da change frontend-casos-lentos, D5). Cada caso espera
// algo que chega. O guarda troca essa espera por uma que nunca termina e prova, pelo scripts/medicao/guarda.py, que:
// - um caso que trava reprova pelo testTimeout, com o nome dele, e a suíte segue (g-trava);
// - uma espera que nunca acha o elemento reprova pelo asyncUtilTimeout, antes do testTimeout (g-espera).
describe('prazos da suíte', () => {
  it('guarda do prazo: o caso termina quando a espera dele se resolve', async () => {
    const resposta = new Promise<string>((resolve) => setTimeout(() => resolve('chegou'), 0));

    await expect(resposta).resolves.toBe('chegou');
  });

  it('guarda da espera: o findBy acha o elemento que está na tela', async () => {
    render(<div>presente</div>);

    expect(await screen.findByText('presente')).toBeInTheDocument();
  });
});
