import { Stack, Text } from '@mantine/core';
import { SectionedCard } from '../../../components/data/SectionedCard';
import {
  ConfigRow,
  OutboundAuthConfigRows,
} from '../../../components/outbound-auth/OutboundAuthConfigRows';
import type { HttpTool } from '../types/httpTool';

// O quadro de configuração do detalhe (change telas-catalogo-de-ferramentas, D7): o destino, os limites, a
// quantidade de endpoints e as linhas de autenticação, as mesmas do servidor MCP. Nenhum valor de credencial.
export function HttpToolConfigCard({ httpTool }: { httpTool: HttpTool }) {
  return (
    <SectionedCard title="Configuração">
      <Stack gap="sm" px="md" py="sm">
        <ConfigRow label="URL base">
          <Text size="sm" ff="monospace" ta="right" style={{ wordBreak: 'break-all' }}>
            {httpTool.baseUrl}
          </Text>
        </ConfigRow>

        <ConfigRow label="Timeout">
          <Text size="sm" ta="right">
            {httpTool.defaultTimeoutSeconds} s
          </Text>
        </ConfigRow>

        <ConfigRow label="Limite da resposta">
          <Text size="sm" ta="right">
            {httpTool.responseMaxCharacters.toLocaleString('pt-BR')} caracteres
          </Text>
        </ConfigRow>

        <ConfigRow label="Endpoints">
          <Text size="sm" ta="right" data-testid="operation-count-row">
            {httpTool.operationCount}
          </Text>
        </ConfigRow>

        <OutboundAuthConfigRows auth={httpTool} />

        <ConfigRow label="Criada em">
          <Text size="sm" ta="right">
            {new Date(httpTool.createdAt).toLocaleString('pt-BR')}
          </Text>
        </ConfigRow>

        <ConfigRow label="Atualizada em">
          <Text size="sm" ta="right">
            {new Date(httpTool.updatedAt).toLocaleString('pt-BR')}
          </Text>
        </ConfigRow>
      </Stack>
    </SectionedCard>
  );
}
