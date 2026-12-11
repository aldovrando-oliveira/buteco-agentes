import { Alert, Box, Button, Checkbox, Group, Select, Stack, TagsInput, Text, TextInput } from '@mantine/core';
import {
  addField,
  hasChildren,
  removeField,
  updateField,
  type BodyField,
  type BodyFieldKind,
} from '../utils/bodySchema';

interface BodyTreeEditorProps {
  fields: BodyField[];
  onChange: (fields: BodyField[]) => void;
  // O 400 em `body` da API, com a mensagem dela (que cita o caminho do campo).
  error?: string;
  // O body lido não cabe na árvore: o editor não o reescreve (D4).
  unrepresentable: boolean;
}

const KINDS: { value: BodyFieldKind; label: string }[] = [
  { value: 'string', label: 'string' },
  { value: 'integer', label: 'integer' },
  { value: 'number', label: 'number' },
  { value: 'boolean', label: 'boolean' },
  { value: 'enum', label: 'enum' },
  { value: 'object', label: 'object' },
  { value: 'array-object', label: 'array de objeto' },
  { value: 'array-string', label: 'array de string' },
];

export const UNREPRESENTABLE_BODY_NOTE = 'Este body tem uma forma que o editor não representa. Edite pela API.';

// A árvore do body (change telas-da-operacao, D4). A tela não confere as regras do subconjunto: o 400 em `body`
// aparece no alto. As restrições ficam no schema que o modelo lê; nada aqui diz que o modelo as respeita.
export function BodyTreeEditor({ fields, onChange, error, unrepresentable }: BodyTreeEditorProps) {
  if (unrepresentable) {
    return (
      <Stack gap="xs">
        {error && (
          <Alert color="red" data-testid="body-error">
            {error}
          </Alert>
        )}
        <Text size="sm" c="dimmed" data-testid="body-unrepresentable">
          {UNREPRESENTABLE_BODY_NOTE}
        </Text>
      </Stack>
    );
  }

  return (
    <Stack gap="xs">
      {error && (
        <Alert color="red" data-testid="body-error">
          {error}
        </Alert>
      )}
      {fields.length === 0 && (
        <Text size="sm" c="dimmed">
          Sem campos: nenhum body é enviado.
        </Text>
      )}
      <FieldList fields={fields} all={fields} onChange={onChange} depth={0} path="" />
      <div>
        <Button variant="default" size="xs" onClick={() => onChange(addField(fields))}>
          + campo
        </Button>
      </div>
    </Stack>
  );
}

interface FieldListProps {
  fields: BodyField[];
  all: BodyField[];
  onChange: (fields: BodyField[]) => void;
  depth: number;
  path: string;
}

function FieldList({ fields, all, onChange, depth, path }: FieldListProps) {
  return (
    <>
      {fields.map((field, index) => {
        const label = path ? `${path}.${field.name || `campo ${index + 1}`}` : field.name || `campo ${index + 1}`;
        const update = (patch: Partial<BodyField>) =>
          onChange(updateField(all, field.id, (current) => ({ ...current, ...patch })));
        return (
          <Box
            key={field.id}
            pl={depth * 24}
            data-testid="body-field"
            data-name={field.name}
            style={depth > 0 ? { borderLeft: '2px solid var(--mantine-color-default-border)' } : undefined}
          >
            <Group gap="xs" align="flex-start" wrap="wrap">
              <TextInput
                aria-label={`Nome do campo ${label}`}
                value={field.name}
                onChange={(event) => update({ name: event.currentTarget.value })}
                styles={{ input: { fontFamily: 'var(--mantine-font-family-monospace)' } }}
                w={160}
              />
              <Select
                aria-label={`Tipo do campo ${label}`}
                data={KINDS}
                value={field.kind}
                allowDeselect={false}
                onChange={(value) => update({ kind: (value ?? field.kind) as BodyFieldKind })}
                w={160}
              />
              <Checkbox
                mt={8}
                label="obrigatório"
                aria-label={`Campo ${label} obrigatório`}
                checked={field.required}
                onChange={(event) => update({ required: event.currentTarget.checked })}
              />
              <TextInput
                aria-label={`Descrição do campo ${label}`}
                placeholder="Descrição para o modelo"
                value={field.description}
                onChange={(event) => update({ description: event.currentTarget.value })}
                style={{ flex: 1, minWidth: 180 }}
              />
              {field.kind === 'enum' && (
                <TagsInput
                  aria-label={`Valores do campo ${label}`}
                  placeholder="Valores aceitos"
                  value={field.enumValues}
                  onChange={(enumValues) => update({ enumValues })}
                  w={220}
                />
              )}
              {(field.kind === 'integer' || field.kind === 'number') && (
                <TextInput
                  aria-label={`Mínimo do campo ${label}`}
                  placeholder="Mínimo"
                  value={field.minimum}
                  onChange={(event) => update({ minimum: event.currentTarget.value })}
                  w={100}
                />
              )}
              {field.kind === 'string' && (
                <TextInput
                  aria-label={`Tamanho máximo do campo ${label}`}
                  placeholder="Tamanho máximo"
                  value={field.maxLength}
                  onChange={(event) => update({ maxLength: event.currentTarget.value })}
                  w={130}
                />
              )}
              {hasChildren(field.kind) && (
                <Button variant="default" size="xs" mt={4} onClick={() => onChange(addField(all, field.id))}>
                  + campo dentro
                </Button>
              )}
              <Button
                variant="subtle"
                color="red"
                size="xs"
                mt={4}
                aria-label={`Remover o campo ${label}`}
                onClick={() => onChange(removeField(all, field.id))}
              >
                Remover
              </Button>
            </Group>
            {hasChildren(field.kind) && field.children.length > 0 && (
              <Stack gap="xs" mt="xs">
                <FieldList fields={field.children} all={all} onChange={onChange} depth={depth + 1} path={label} />
              </Stack>
            )}
          </Box>
        );
      })}
    </>
  );
}
