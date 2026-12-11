import { Stack, Text } from '@mantine/core';
import { SectionedCard } from '../../../components/data/SectionedCard';
import {
  ConfigRow,
  OutboundAuthConfigRows,
} from '../../../components/outbound-auth/OutboundAuthConfigRows';
import type { McpServer } from '../types/mcpServer';

interface McpServerConfigCardProps {
  mcpServer: McpServer;
}

export function McpServerConfigCard({ mcpServer }: McpServerConfigCardProps) {
  return (
    <SectionedCard title="Configuração">
      <Stack gap="sm" px="md" py="sm">
        <ConfigRow label="Url">
          <Text size="sm" ff="monospace" ta="right" style={{ wordBreak: 'break-all' }}>
            {mcpServer.url}
          </Text>
        </ConfigRow>

        <OutboundAuthConfigRows auth={mcpServer} />

        <ConfigRow label="Criado em">
          <Text size="sm" ta="right">
            {new Date(mcpServer.createdAt).toLocaleString('pt-BR')}
          </Text>
        </ConfigRow>

        <ConfigRow label="Atualizado em">
          <Text size="sm" ta="right">
            {new Date(mcpServer.updatedAt).toLocaleString('pt-BR')}
          </Text>
        </ConfigRow>
      </Stack>
    </SectionedCard>
  );
}
