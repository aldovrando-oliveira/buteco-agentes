import { Box, Button, Fieldset, Select, Stack, TagsInput, Text, TextInput } from '@mantine/core';
import { member, type OrderedJson } from '../utils/orderedJson';
import {
  arrayItems,
  isObjectSchema,
  propertiesOf,
  scalarText,
  schemaText,
  type ArgNode,
  type ArgState,
} from '../utils/argumentsState';

// O formulário de argumentos do "Testar" (change telas-da-operacao, D7): montado de `function.parameters` da
// prévia, que é o que o modelo veria, e não da árvore do editor. Um campo por propriedade, na ordem da função; o
// body aninhado; lista de textos no array de string e "+ item" no array de objeto. O estado guarda o que foi
// digitado; os argumentos saem na ordem do schema.

interface ArgumentsFormProps {
  // `function.parameters` da prévia.
  schema: OrderedJson;
  state: ArgState;
  onChange: (state: ArgState) => void;
  // Os `problems` do InvalidArguments, pelo caminho (`id`, `body.nome`, `body.itens[0].x`).
  problems: Record<string, string>;
}

export function ArgumentsForm({ schema, state, onChange, problems }: ArgumentsFormProps) {
  if (propertiesOf(schema).length === 0) {
    return (
      <Text size="sm" c="dimmed">
        Esta função não tem argumentos.
      </Text>
    );
  }
  return <Fields schema={schema} state={state} onChange={onChange} problems={problems} path="" />;
}

function Fields({
  schema,
  state,
  onChange,
  problems,
  path,
}: ArgumentsFormProps & { path: string }) {
  const required = member(schema, 'required');
  const requiredNames = required?.kind === 'array' ? required.items.map(schemaText) : [];
  return (
    <Stack gap="xs">
      {propertiesOf(schema).map(([name, property]) => (
        <Field
          key={name}
          name={name}
          path={path ? `${path}.${name}` : name}
          schema={property}
          required={requiredNames.includes(name)}
          node={state[name]}
          onChange={(node) => onChange({ ...state, [name]: node })}
          problems={problems}
        />
      ))}
    </Stack>
  );
}

interface FieldProps {
  name: string;
  path: string;
  schema: OrderedJson;
  required: boolean;
  node: ArgNode | undefined;
  onChange: (node: ArgNode) => void;
  problems: Record<string, string>;
}

function Field({ name, path, schema, required, node, onChange, problems }: FieldProps) {
  const description = schemaText(member(schema, 'description'));
  const type = schemaText(member(schema, 'type'));
  const error = problems[path];
  const common = { label: name, description, required, error, 'aria-label': `Argumento ${path}` };

  if (isObjectSchema(schema)) {
    return (
      <Fieldset legend={name} data-testid={`argument-${path}`}>
        {error && (
          <Text size="xs" c="red">
            {error}
          </Text>
        )}
        <Fields
          schema={schema}
          state={(node as ArgState) ?? {}}
          onChange={onChange}
          problems={problems}
          path={path}
        />
      </Fieldset>
    );
  }

  const items = arrayItems(schema);
  if (items && isObjectSchema(items)) {
    const list = (node as ArgState[]) ?? [];
    return (
      <Fieldset legend={name} data-testid={`argument-${path}`}>
        <Stack gap="xs">
          {error && (
            <Text size="xs" c="red">
              {error}
            </Text>
          )}
          {list.map((item, index) => (
            <Box key={index}>
              <Fields
                schema={items}
                state={item}
                onChange={(next) => onChange(list.map((current, at) => (at === index ? next : current)))}
                problems={problems}
                path={`${path}[${index}]`}
              />
              <Button
                variant="subtle"
                color="red"
                size="xs"
                onClick={() => onChange(list.filter((_, at) => at !== index))}
              >
                Remover item
              </Button>
            </Box>
          ))}
          <div>
            <Button variant="default" size="xs" onClick={() => onChange([...list, {}])}>
              + item
            </Button>
          </div>
        </Stack>
      </Fieldset>
    );
  }

  if (items) {
    return (
      <TagsInput {...common} value={(node as string[]) ?? []} onChange={(values) => onChange(values)} />
    );
  }

  const enumNode = member(schema, 'enum');
  if (type === 'boolean' || enumNode?.kind === 'array') {
    const options =
      type === 'boolean'
        ? ['true', 'false']
        : (enumNode as Extract<OrderedJson, { kind: 'array' }>).items.map(scalarText);
    return (
      <Select
        {...common}
        data={options}
        value={(node as string) || null}
        clearable
        onChange={(value) => onChange(value ?? '')}
      />
    );
  }

  return (
    <TextInput
      {...common}
      inputMode={type === 'integer' || type === 'number' ? 'decimal' : undefined}
      value={(node as string) ?? ''}
      onChange={(event) => onChange(event.currentTarget.value)}
    />
  );
}
