import {
  Button,
  Checkbox,
  SegmentedControl,
  Select,
  Stack,
  Table,
  Text,
  TextInput,
} from '@mantine/core';
import { SectionLabel } from '../../../components/data/SectionLabel';
import type {
  HttpToolParameterLocation,
  HttpToolParameterSource,
  HttpToolParameterType,
} from '../types/httpToolOperation';
import {
  isSavedSecret,
  keepsSavedSecret,
  newParameterRow,
  type ParameterRow,
} from '../utils/operationParameters';

interface ParametersTableProps {
  rows: ParameterRow[];
  onChange: (rows: ParameterRow[]) => void;
  // Os erros da API por chave (`parameters[i].<campo>`), já sem o prefixo do teste.
  errors: Record<string, string>;
}

const LOCATIONS: HttpToolParameterLocation[] = ['Path', 'Query', 'Header'];
const TYPES: HttpToolParameterType[] = ['String', 'Integer', 'Number', 'Boolean'];

export const SAVED_SECRET_NOTE = 'Gravado · digite para trocar';

// A tabela de parâmetros do editor (change telas-da-operacao, D5). A linha vai à API na ordem da tabela, e o erro
// `parameters[i].<campo>` cai na célula da linha `i`. O secreto gravado aparece vazio, em `type="password"` sem botão
// de mostrar, com a nota "Gravado · digite para trocar": o valor nunca chega à tela.
export function ParametersTable({ rows, onChange, errors }: ParametersTableProps) {
  const change = (key: string, patch: Partial<ParameterRow>) =>
    onChange(rows.map((row) => (row.key === key ? { ...row, ...patch } : row)));

  return (
    <Stack gap="xs">
      {rows.length > 0 && (
        <Table.ScrollContainer minWidth={900}>
          <Table verticalSpacing="xs">
            <Table.Thead>
              <Table.Tr>
                {['Nome', 'Onde', 'Tipo', 'Quem preenche', 'Obrigatório', 'Descrição ou valor', ''].map(
                  (label, index) => (
                    <Table.Th key={index}>{label && <SectionLabel>{label}</SectionLabel>}</Table.Th>
                  ),
                )}
              </Table.Tr>
            </Table.Thead>
            <Table.Tbody>
              {rows.map((row, index) => {
                const error = (field: string) => errors[`parameters[${index}].${field}`];
                const position = index + 1;
                const alwaysRequired = row.location === 'Path' || row.source === 'Fixed';
                return (
                  <Table.Tr key={row.key} data-testid={`parameter-row-${index}`}>
                    <Table.Td>
                      <TextInput
                        aria-label={`Nome do parâmetro ${position}`}
                        value={row.name}
                        onChange={(event) => change(row.key, { name: event.currentTarget.value })}
                        error={error('name')}
                        styles={{ input: { fontFamily: 'var(--mantine-font-family-monospace)' } }}
                      />
                    </Table.Td>
                    <Table.Td>
                      <Select
                        aria-label={`Onde vai o parâmetro ${position}`}
                        data={LOCATIONS}
                        value={row.location}
                        allowDeselect={false}
                        onChange={(value) =>
                          change(row.key, { location: (value ?? row.location) as HttpToolParameterLocation })
                        }
                        error={error('location')}
                        w={110}
                      />
                    </Table.Td>
                    <Table.Td>
                      <Select
                        aria-label={`Tipo do parâmetro ${position}`}
                        data={TYPES}
                        value={row.type}
                        allowDeselect={false}
                        onChange={(value) => change(row.key, { type: (value ?? row.type) as HttpToolParameterType })}
                        error={error('type')}
                        w={110}
                      />
                    </Table.Td>
                    <Table.Td>
                      <SegmentedControl
                        aria-label={`Quem preenche o parâmetro ${position}`}
                        size="xs"
                        value={row.source}
                        onChange={(value) => change(row.key, { source: value as HttpToolParameterSource })}
                        data={[
                          { value: 'Model', label: 'Modelo' },
                          { value: 'Fixed', label: 'Fixo' },
                        ]}
                      />
                      {error('source') && (
                        <Text size="xs" c="red">
                          {error('source')}
                        </Text>
                      )}
                    </Table.Td>
                    <Table.Td>
                      <Checkbox
                        aria-label={`Parâmetro ${position} obrigatório`}
                        checked={alwaysRequired || row.required}
                        disabled={alwaysRequired}
                        onChange={(event) => change(row.key, { required: event.currentTarget.checked })}
                        error={error('required')}
                      />
                    </Table.Td>
                    <Table.Td>
                      {row.source === 'Model' ? (
                        <TextInput
                          aria-label={`Descrição do parâmetro ${position}`}
                          placeholder="Para o modelo: o que preencher aqui"
                          value={row.description}
                          onChange={(event) => change(row.key, { description: event.currentTarget.value })}
                          error={error('description')}
                        />
                      ) : (
                        <Stack gap={4}>
                          <TextInput
                            aria-label={`Valor fixo do parâmetro ${position}`}
                            type={row.secret ? 'password' : 'text'}
                            autoComplete="off"
                            value={row.fixedValue}
                            description={isSavedSecret(row) && keepsSavedSecret(row) ? SAVED_SECRET_NOTE : undefined}
                            onChange={(event) => change(row.key, { fixedValue: event.currentTarget.value })}
                            error={error('fixedValue')}
                          />
                          <Checkbox
                            size="xs"
                            label="Secreto"
                            aria-label={`Parâmetro ${position} secreto`}
                            checked={row.secret}
                            onChange={(event) => change(row.key, { secret: event.currentTarget.checked })}
                            error={error('secret')}
                          />
                        </Stack>
                      )}
                    </Table.Td>
                    <Table.Td>
                      <Button
                        variant="subtle"
                        color="red"
                        size="xs"
                        aria-label={`Remover o parâmetro ${position}`}
                        onClick={() => onChange(rows.filter((candidate) => candidate.key !== row.key))}
                      >
                        Remover
                      </Button>
                    </Table.Td>
                  </Table.Tr>
                );
              })}
            </Table.Tbody>
          </Table>
        </Table.ScrollContainer>
      )}
      <div>
        <Button variant="default" size="xs" onClick={() => onChange([...rows, newParameterRow()])}>
          + parâmetro
        </Button>
      </div>
    </Stack>
  );
}
