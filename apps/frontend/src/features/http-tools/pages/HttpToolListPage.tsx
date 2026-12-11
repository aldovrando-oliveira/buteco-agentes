import { Alert, Button, Group, Loader, Stack, Text, Title } from '@mantine/core';
import { Link } from 'react-router';
import { usePermissoes } from '../../../auth/session';
import { AccessDenied } from '../../../components/feedback/AccessDenied';
import { is403 } from '../../../utils/failureNotice';
import { useAgentsQuery } from '../../agents/api/useAgents';
import { useHttpToolsQuery } from '../api/useHttpTools';
import { HttpToolTable } from '../components/HttpToolTable';

// A lista do catálogo de Ferramentas (change telas-catalogo-de-ferramentas, D7). Sem quadros de contagem e
// sem busca (o protótipo aprovado não os tem). "Nova ferramenta" só para quem cadastra: o Admin (D2).
export function HttpToolListPage() {
  const pode = usePermissoes();
  const { data, isLoading, isError, error } = useHttpToolsQuery();
  // Só para a coluna "Agentes"; uma falha aqui não impede a lista.
  const agentsQuery = useAgentsQuery();
  const httpTools = data ?? [];

  return (
    <Stack>
      <Group justify="space-between" align="flex-start">
        <Stack gap={2}>
          <Title order={2}>Ferramentas</Title>
          <Text size="sm" c="dimmed">
            APIs REST que os agentes chamam como funções.
          </Text>
        </Stack>
        {pode.alterarDestinoFerramenta && (
          <Button component={Link} to="/http-tools/new">
            Nova ferramenta
          </Button>
        )}
      </Group>

      {isLoading && (
        <Group>
          <Loader size="sm" />
          <Text>Carregando ferramentas...</Text>
        </Group>
      )}

      {isError &&
        (is403(error) ? (
          <AccessDenied />
        ) : (
          <Alert color="red">Não foi possível carregar as ferramentas.</Alert>
        ))}

      {!isLoading && !isError && httpTools.length === 0 && (
        <Text c="dimmed">Nenhuma ferramenta cadastrada.</Text>
      )}

      {httpTools.length > 0 && <HttpToolTable httpTools={httpTools} agents={agentsQuery.data} />}
    </Stack>
  );
}
