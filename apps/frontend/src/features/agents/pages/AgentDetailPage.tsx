import { Alert, Badge, Button, Group, Loader, Modal, Stack, Tabs, Text } from '@mantine/core';
import { AfetaN, AgentApplicationsCard } from '../../applications/components/AgentApplicationsCard';
import { useAgentApplications } from '../../applications/useAgentApplications';
import { DetailHeader } from '../../../components/layout/DetailHeader';
import { useDisclosure } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { Link, useParams, useSearchParams } from 'react-router';
import {
  useActivateAgentMutation,
  useAgentQuery,
  useAgentsQuery,
  useDeactivateAgentMutation,
} from '../api/useAgents';
import { useMcpServersQuery } from '../../mcp-servers/api/useMcpServers';
import { useKnowledgeBasesQuery } from '../../knowledge-bases/api/useKnowledgeBases';
import { AgentDelegationsTab } from '../components/AgentDelegationsTab';
import { AgentKnowledgeTab } from '../components/AgentKnowledgeTab';
import { AgentOverviewTab } from '../components/AgentOverviewTab';
import { AgentToolsTab } from '../components/AgentToolsTab';
import { AgentInsightsTab } from '../../insights/components/AgentInsightsTab';
import { parsePeriod, type InsightsPeriod } from '../../insights/utils/insightsWindow';
import { ApiError } from '../api/agentsApi';
import { AccessDenied } from '../../../components/feedback/AccessDenied';
import { is403 } from '../../../utils/failureNotice';
import { notifyFailure } from '../../../utils/notifyFailure';
import { usePermissoes } from '../../../auth/session';
import { useProvidersQuery } from '../api/useProviders';
import { modelNotEnabled } from '../utils/modelAvailability';
import { MODEL_NOT_ENABLED_BADGE } from '../utils/modelAvailabilityTexts';

const OVERVIEW_TAB = 'visao-geral';
const TOOLS_TAB = 'ferramentas';
const KNOWLEDGE_TAB = 'conhecimento';
const DELEGATIONS_TAB = 'delegacoes';
const INSIGHTS_TAB = 'insights';

type AgentDetailTab =
  | typeof OVERVIEW_TAB
  | typeof TOOLS_TAB
  | typeof KNOWLEDGE_TAB
  | typeof DELEGATIONS_TAB
  | typeof INSIGHTS_TAB;

// Ausência do parâmetro é a forma canônica da visão geral, e valor
// desconhecido cai nela também — sem reescrever o endereço, que só poluiria
// o histórico (Decision 1 do design.md da change
// frontend-agente-detalhe-abas).
function parseTab(value: string | null): AgentDetailTab {
  return value === TOOLS_TAB ||
    value === KNOWLEDGE_TAB ||
    value === DELEGATIONS_TAB ||
    value === INSIGHTS_TAB
    ? value
    : OVERVIEW_TAB;
}

function TabCounter({ count }: { count: number }) {
  if (count === 0) {
    return null;
  }
  return (
    <Badge size="sm" variant="default" circle>
      {count}
    </Badge>
  );
}

export function AgentDetailPage() {
  // O que o papel da sessão pode (spec `panel-roles`; change papeis-no-painel, D2).
  const pode = usePermissoes();
  const { id } = useParams<{ id: string }>();
  const [searchParams, setSearchParams] = useSearchParams();
  const activeTab = parseTab(searchParams.get('tab'));

  // O PERÍODO DA ABA DE INSIGHTS É LIDO AQUI, E NÃO LÁ DENTRO (#85, D4).
  //
  // Esta página é quem o router monta, então o endereço é dela — e com UM leitor e
  // UM escritor por busca, o `handleTabChange` abaixo não precisa conhecer a chave
  // do período para não a apagar: ele mexe só em `tab`.
  //
  // `parsePeriod` carrega o mesmo contrato de `parseTab`: ausência é a forma
  // canônica, desconhecido cai nela, e o endereço NÃO é reescrito em nenhum dos
  // dois casos. As duas chaves deste endereço têm a mesma disciplina de propósito —
  // uma tolerante e uma que grita seriam duas regras sobre a mesma barra de
  // endereços.
  //
  // LIDO SEM `enabled` NEM CONDIÇÃO DE ABA: `parsePeriod` é puro e barato, e a
  // consulta que consome isto só existe quando a aba está montada
  // (`keepMounted={false}`).
  const insightsPeriod = parsePeriod(searchParams.get('period'));

  const { data, isLoading, error } = useAgentQuery(id!);
  const agentsQuery = useAgentsQuery();
  // Para o selo e o aviso de modelo não habilitado, sem segurar a página (design.md da change
  // telas-curadoria-modelos, D5): enquanto não responde, nenhum dos dois aparece.
  const providersQuery = useProvidersQuery();
  const mcpServersQuery = useMcpServersQuery({ enabled: activeTab === TOOLS_TAB });
  // Catálogo de bases buscado só com a aba de conhecimento ativa, no mesmo
  // molde acima. São 100+ bases declaradas pelo handoff, e é uma requisição que
  // as outras três abas não precisam (design.md, D7).
  const knowledgeBasesQuery = useKnowledgeBasesQuery({ enabled: activeTab === KNOWLEDGE_TAB });
  const activateMutation = useActivateAgentMutation();
  const deactivateMutation = useDeactivateAgentMutation();
  const [confirmOpened, { open: openConfirm, close: closeConfirm }] = useDisclosure(false);
  // O card "Aplicações com acesso" e a frase do modal de desativar leem o mesmo N (spec
  // `agent-catalog-ui`; change aplicacoes-externas-painel, D7).
  const aplicacoes = useAgentApplications(id!);

  // O ESCRITOR MEXE SÓ NA CHAVE QUE LHE PERTENCE.
  //
  // Era `setSearchParams(next === OVERVIEW_TAB ? {} : { tab: next })`, e AS DUAS
  // PERNAS substituíam a busca inteira: `{}` esvazia, `{ tab: next }` descarta
  // tudo que não seja `tab`. Enquanto `tab` fosse a única chave daquele endereço
  // isso era equivalente a atualizar — e deixou de ser no instante em que o
  // período entrou (D5 do design.md da change insights-periodo-entre-telas).
  //
  // O QUE SE PERDIA: quem chegava à aba em 90 dias pelo ranking, ia para outra
  // aba e voltava, voltava em 30 — o MESMO sintoma que a #85 existe para fechar,
  // reintroduzido por outro caminho. E ele é silencioso: nada quebra, nada
  // reprova, e o número passa a responder outra pergunta.
  //
  // `prev` É COPIADO, NUNCA MUTADO: é a instância que o router entrega, e escrever
  // nela seria mexer em estado que não é nosso. A forma de atualizador funcional
  // foi conferida no pacote instalado — `react-router@8.3.0`,
  // `node_modules/react-router/dist/development/lib/dom/lib.d.ts:1567` —, não
  // suposta de memória (convenção 6).
  //
  // A VISÃO GERAL CONTINUA SENDO A AUSÊNCIA DE `tab`, não `tab=visao-geral`: o
  // contrato de `parseTab` acima fica intacto, e é por isso que esta perna é
  // `delete` e não `set`.
  const handleTabChange = (value: string | null) => {
    const next = parseTab(value);
    setSearchParams((prev) => {
      const proximo = new URLSearchParams(prev);
      if (next === OVERVIEW_TAB) {
        proximo.delete('tab');
      } else {
        proximo.set('tab', next);
      }
      return proximo;
    });
  };

  // A MESMA DISCIPLINA DO ESCRITOR DE `tab`: copiar a busca e mexer só na chave
  // própria. Aqui ela já é obrigatória, não preventiva — `setSearchParams({ period })`
  // apagaria `tab` e jogaria o operador de volta na visão geral a cada troca de
  // período, com a aba de Insights desaparecendo debaixo do clique.
  const handlePeriodChange = (next: InsightsPeriod) => {
    setSearchParams((prev) => {
      const proximo = new URLSearchParams(prev);
      proximo.set('period', next);
      return proximo;
    });
  };

  const handleActivate = () => {
    activateMutation.mutate(id!, {
      onSuccess: (agent) => {
        notifications.show({
          color: 'green',
          title: 'Agente ativado',
          message: `"${agent.name}" foi ativado com sucesso.`,
        });
      },
      onError: (error) => {
        notifyFailure(error, {
          title: 'Erro ao ativar agente',
          message: 'Não foi possível ativar o agente. Tente novamente.',
        });
      },
    });
  };

  const handleConfirmDeactivate = () => {
    deactivateMutation.mutate(id!, {
      onSuccess: (agent) => {
        closeConfirm();
        notifications.show({
          color: 'green',
          title: 'Agente desativado',
          message: `"${agent.name}" foi desativado com sucesso.`,
        });
      },
      onError: (error) => {
        closeConfirm();
        notifyFailure(error, {
          title: 'Erro ao desativar agente',
          message: 'Não foi possível desativar o agente. Tente novamente.',
        });
      },
    });
  };

  if (isLoading || agentsQuery.isLoading) {
    return (
      <Group>
        <Loader size="sm" />
        <Text>Carregando agente...</Text>
      </Group>
    );
  }

  if (error instanceof ApiError && error.status === 404) {
    return <Alert color="red">Agente não encontrado.</Alert>;
  }

  // O `403` da consulta principal é o papel (spec `panel-roles`, "O 403 na carga e na ação").
  if (is403(error)) return <AccessDenied />;

  if (error || !data) {
    return <Alert color="red">Não foi possível carregar o agente.</Alert>;
  }

  const needsReconfiguration = data.provider === null || data.model === null;
  const isModelNotEnabled = modelNotEnabled(data, providersQuery.data);

  return (
    <Stack gap="md" pb={80}>
      <DetailHeader
        backTo="/agents"
        backLabel="Agentes"
        title={data.name}
        status={
          <>
            {needsReconfiguration && <Badge color="yellow">Precisa de reconfiguração</Badge>}
            {isModelNotEnabled && <Badge color="yellow">{MODEL_NOT_ENABLED_BADGE}</Badge>}
            <Badge color={data.isActive ? 'green' : 'gray'}>
              {data.isActive ? 'Ativo' : 'Inativo'}
            </Badge>
          </>
        }
        description={data.description ?? undefined}
        actions={
          pode.escrever && (
            <>
              <Button component={Link} to={`/agents/${data.id}/edit`} variant="default">
                Editar
              </Button>
              {data.isActive ? (
                <Button color="red" variant="outline" onClick={openConfirm}>
                  Desativar
                </Button>
              ) : (
                <Button
                  color="green"
                  variant="outline"
                  onClick={handleActivate}
                  loading={activateMutation.isPending}
                >
                  Ativar
                </Button>
              )}
            </>
          )
        }
      />

      {/* keepMounted={false} é o que sustenta o modelo de rascunho: só a aba
          ativa existe no DOM, então no máximo uma guarda de navegação está
          armada por vez (Decision 2 do design.md). */}
      <Tabs value={activeTab} onChange={handleTabChange} keepMounted={false}>
        <Tabs.List>
          <Tabs.Tab value={OVERVIEW_TAB}>Visão geral</Tabs.Tab>
          {/* V4 da #340: cadastros, não funções nem tools. `httpTools` só traz Ferramenta com operação vinculada,
              então a soma já é "cadastros vinculados"; ausente vale vazio (change aba-ferramentas-do-agente, D10). */}
          <Tabs.Tab
            value={TOOLS_TAB}
            rightSection={
              <TabCounter count={data.mcpServers.length + (data.httpTools ?? []).length} />
            }
          >
            Ferramentas
          </Tabs.Tab>
          <Tabs.Tab
            value={KNOWLEDGE_TAB}
            rightSection={<TabCounter count={data.knowledgeBases.length} />}
          >
            Conhecimento
          </Tabs.Tab>
          <Tabs.Tab
            value={DELEGATIONS_TAB}
            rightSection={<TabCounter count={data.delegatesTo.length} />}
          >
            Delegações
          </Tabs.Tab>
          {/* SEM CONTADOR, e é decisão: a aba não representa um vínculo, e um
              número ao lado do rótulo afirmaria uma quantidade que ela não
              tem. As outras três contam itens vinculados; esta mede. */}
          <Tabs.Tab value={INSIGHTS_TAB}>Insights</Tabs.Tab>
        </Tabs.List>

        <Tabs.Panel value={OVERVIEW_TAB} pt="md">
          <AgentOverviewTab
            agent={data}
            modelNotEnabled={isModelNotEnabled}
            applicationsCard={<AgentApplicationsCard estado={aplicacoes} />}
          />
        </Tabs.Panel>

        <Tabs.Panel value={TOOLS_TAB} pt="md">
          {mcpServersQuery.isLoading ? (
            <Group>
              <Loader size="sm" />
              <Text>Carregando servidores MCP...</Text>
            </Group>
          ) : mcpServersQuery.isError ? (
            <Alert color="red">Não foi possível carregar os servidores MCP.</Alert>
          ) : (
            <AgentToolsTab agent={data} mcpServers={mcpServersQuery.data ?? []} />
          )}
        </Tabs.Panel>

        <Tabs.Panel value={KNOWLEDGE_TAB} pt="md">
          {knowledgeBasesQuery.isLoading ? (
            <Group>
              <Loader size="sm" />
              <Text>Carregando bases de conhecimento...</Text>
            </Group>
          ) : knowledgeBasesQuery.isError ? (
            // Sem o catálogo não há descrição nem estado, então a aba não
            // renderiza a lista pela metade: informar a falha é mais honesto que
            // uma tela que parece funcionar com metade do conteúdo faltando.
            <Alert color="red">Não foi possível carregar as bases de conhecimento.</Alert>
          ) : (
            <AgentKnowledgeTab agent={data} catalog={knowledgeBasesQuery.data ?? []} />
          )}
        </Tabs.Panel>

        <Tabs.Panel value={DELEGATIONS_TAB} pt="md">
          {agentsQuery.isError ? (
            <Alert color="red">
              Não foi possível carregar o catálogo de agentes para gerenciar delegações.
            </Alert>
          ) : (
            <AgentDelegationsTab agent={data} agentsCatalog={agentsQuery.data ?? []} />
          )}
        </Tabs.Panel>

        {/* A ABA DE INSIGHTS NÃO TEM GUARDA DE CARREGAMENTO NEM DE ERRO AQUI, e
            é diferente das três acima de propósito. As outras dependem de um
            catálogo SEM o qual não conseguem renderizar a lista; esta consulta
            os próprios números, e o catálogo serve só para dar NOME aos
            agentes das duas seções de delegação. Segurar a aba inteira pelo
            catálogo faria uma consulta lenta esconder números que já
            chegaram — e a falha dele derrubaria a aba toda por causa de uma
            etiqueta.

            `agentsQuery.data` entra como `undefined` quando ainda não
            respondeu ou falhou, e o cruzamento trata os dois: as linhas
            continuam todas, com o identificador no lugar do nome.

            E a consulta de métricas só dispara aqui porque
            `keepMounted={false}` desmonta as abas inativas — não há `enabled:`
            a declarar. */}
        <Tabs.Panel value={INSIGHTS_TAB} pt="md">
          <AgentInsightsTab
            agentId={data.id}
            registeredTargets={data.delegatesTo}
            agentsCatalog={agentsQuery.data}
            period={insightsPeriod}
            onPeriodChange={handlePeriodChange}
          />
        </Tabs.Panel>
      </Tabs>

      <Modal opened={confirmOpened} onClose={closeConfirm} title="Confirmar desativação">
        <Text size="sm">
          Mensagens enviadas a este agente enquanto ele estiver inativo serão rejeitadas. Tem
          certeza que deseja desativar "{data.name}"?
        </Text>
        {aplicacoes.ativas !== null && aplicacoes.ativas > 0 && (
          <Text size="sm" mt="sm">
            <AfetaN n={aplicacoes.ativas} />
          </Text>
        )}
        <Group justify="flex-end" mt="md">
          <Button variant="default" onClick={closeConfirm}>
            Cancelar
          </Button>
          <Button
            color="red"
            onClick={handleConfirmDeactivate}
            loading={deactivateMutation.isPending}
          >
            Confirmar desativação
          </Button>
        </Group>
      </Modal>
    </Stack>
  );
}
