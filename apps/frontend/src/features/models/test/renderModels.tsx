import { render } from '@testing-library/react';
import { MantineProvider } from '@mantine/core';
import { Notifications } from '@mantine/notifications';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { RouterProvider, createMemoryRouter } from 'react-router';
import { theme } from '../../../theme';
import { ModelsPage } from '../pages/ModelsPage';
import { AgentCreatePage } from '../../agents/pages/AgentCreatePage';

/**
 * A página Modelos num router de memória, com o formulário de novo agente na mesma sessão (para o
 * caso de ponta a ponta da spec `agent-catalog-ui`) e o QueryClient de teste, devolvido para o caso
 * ler o cache.
 */
export function renderModels(path = '/models') {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const router = createMemoryRouter(
    [
      { path: '/models', element: <ModelsPage /> },
      { path: '/agents/new', element: <AgentCreatePage /> },
    ],
    { initialEntries: [path] },
  );
  const result = render(
    <MantineProvider theme={theme}>
      <Notifications />
      <QueryClientProvider client={queryClient}>
        <RouterProvider router={router} />
      </QueryClientProvider>
    </MantineProvider>,
  );
  return { ...result, router, queryClient };
}
