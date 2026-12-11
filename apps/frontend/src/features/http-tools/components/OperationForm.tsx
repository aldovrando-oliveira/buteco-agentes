import type { ReactNode } from 'react';
import {
  Badge,
  Button,
  Checkbox,
  Group,
  Select,
  SimpleGrid,
  Stack,
  Textarea,
  TextInput,
} from '@mantine/core';
import { SectionedCard } from '../../../components/data/SectionedCard';
import type { HttpTool } from '../types/httpTool';
import type { HttpToolMethod } from '../types/httpToolOperation';
import { METHODS, methodHasBody, type OperationDraft } from '../utils/operationDraft';
import { pathVariableLabels } from '../utils/pathVariables';
import { BodyTreeEditor } from './BodyTreeEditor';
import { ParametersTable } from './ParametersTable';

interface OperationFormProps {
  tool: HttpTool;
  draft: OperationDraft;
  onChange: (draft: OperationDraft) => void;
  // Os erros por campo (da API, ou o vazio barrado no cliente).
  errors: Record<string, string>;
  // O aviso do fim do formulário ("Corrija os campos destacados.", o 409, as chaves sem campo); nulo sem aviso.
  alert: ReactNode;
  submitLabel: 'Cadastrar' | 'Salvar';
  submitting: boolean;
  onSubmit: () => void;
  onCancel: () => void;
}

const thousands = (value: number) => value.toLocaleString('pt-BR');

// O formulário do endpoint (change telas-da-operacao): as cinco seções, nesta ordem, e as ações no fim, à
// esquerda ("Cadastrar" ou "Salvar", e "Cancelar"). A tela antecipa só o trivial (o vazio do path, do nome e da
// descrição); toda outra regra é da API, e o erro dela vai ao campo.
export function OperationForm({
  tool,
  draft,
  onChange,
  errors,
  alert,
  submitLabel,
  submitting,
  onSubmit,
  onCancel,
}: OperationFormProps) {
  const set = <K extends keyof OperationDraft>(key: K, value: OperationDraft[K]) =>
    onChange({ ...draft, [key]: value });
  const labels = pathVariableLabels(draft.path, draft.rows);
  const mono = { input: { fontFamily: 'var(--mantine-font-family-monospace)' } };

  return (
    <form
      noValidate
      onSubmit={(event) => {
        event.preventDefault();
        onSubmit();
      }}
    >
      <Stack gap="md">
        <SectionedCard title="Requisição" data-testid="section-request">
          <SectionedCard.Row>
            <Stack gap="xs">
              <Group align="flex-start" gap="sm" wrap="nowrap">
                <Select
                  label="Verbo"
                  data={METHODS}
                  value={draft.method}
                  allowDeselect={false}
                  onChange={(value) => set('method', (value ?? draft.method) as HttpToolMethod)}
                  error={errors.method}
                  w={120}
                />
                <TextInput
                  label="Path"
                  placeholder="/pedidos/{id}"
                  value={draft.path}
                  onChange={(event) => set('path', event.currentTarget.value)}
                  error={errors.path}
                  styles={mono}
                  style={{ flex: 1 }}
                />
              </Group>
              {labels.length > 0 && (
                <Group gap={6} data-testid="path-variables">
                  {labels.map((label) => (
                    <Badge
                      key={label.name}
                      variant="light"
                      color={label.declared ? 'green' : 'orange'}
                      tt="none"
                      ff="monospace"
                    >
                      {label.declared ? `{${label.name}} declarado` : `{${label.name}} sem parâmetro`}
                    </Badge>
                  ))}
                </Group>
              )}
            </Stack>
          </SectionedCard.Row>
        </SectionedCard>

        <SectionedCard title="Função" data-testid="section-function">
          <SectionedCard.Row>
            <Stack gap="sm">
              <TextInput
                label="Nome da função"
                description={'Letra ou _ no início; letras, dígitos, _ e -; sem "__"; até 64 caracteres.'}
                value={draft.functionName}
                onChange={(event) => set('functionName', event.currentTarget.value)}
                error={errors.functionName}
                styles={mono}
                required
              />
              <Textarea
                label="Descrição para o modelo"
                description="Diga do que trata e do que não trata: é o que o modelo lê para decidir quando chamar."
                value={draft.functionDescription}
                onChange={(event) => set('functionDescription', event.currentTarget.value)}
                error={errors.functionDescription}
                rows={3}
                required
              />
            </Stack>
          </SectionedCard.Row>
        </SectionedCard>

        <SectionedCard title="Parâmetros" data-testid="section-parameters">
          <SectionedCard.Row>
            <ParametersTable rows={draft.rows} onChange={(rows) => set('rows', rows)} errors={errors} />
          </SectionedCard.Row>
        </SectionedCard>

        {methodHasBody(draft.method) && (
          <SectionedCard title="Body" data-testid="section-body">
            <SectionedCard.Row>
              <BodyTreeEditor
                fields={draft.bodyFields}
                onChange={(bodyFields) => set('bodyFields', bodyFields)}
                error={errors.body}
                unrepresentable={draft.rawBody !== null}
              />
            </SectionedCard.Row>
          </SectionedCard>
        )}

        <SectionedCard title="Efeitos e limites" data-testid="section-limits">
          <SectionedCard.Row>
            <Stack gap="sm">
              <Checkbox
                label="Incluir na descrição: pedir confirmação ao contato antes de chamar"
                description="O modelo pode ignorar; não é uma trava."
                checked={draft.askConfirmation}
                onChange={(event) => set('askConfirmation', event.currentTarget.checked)}
                error={errors.askConfirmation}
              />
              <SimpleGrid cols={{ base: 1, sm: 2 }}>
                <TextInput
                  label="Timeout (segundos)"
                  placeholder={`Padrão da ferramenta: ${tool.defaultTimeoutSeconds} s`}
                  description="De 1 a 30 s."
                  inputMode="numeric"
                  value={draft.timeoutSeconds}
                  onChange={(event) => set('timeoutSeconds', event.currentTarget.value)}
                  error={errors.timeoutSeconds}
                />
                <TextInput
                  label="Limite da resposta (caracteres)"
                  placeholder={`Padrão da ferramenta: ${thousands(tool.responseMaxCharacters)}`}
                  description={`De ${thousands(1000)} a ${thousands(20000)}.`}
                  inputMode="numeric"
                  value={draft.responseMaxCharacters}
                  onChange={(event) => set('responseMaxCharacters', event.currentTarget.value)}
                  error={errors.responseMaxCharacters}
                />
              </SimpleGrid>
            </Stack>
          </SectionedCard.Row>
        </SectionedCard>

        {alert}

        <Group gap="sm">
          <Button type="submit" loading={submitting}>
            {submitLabel}
          </Button>
          <Button variant="default" onClick={onCancel}>
            Cancelar
          </Button>
        </Group>
      </Stack>
    </form>
  );
}
