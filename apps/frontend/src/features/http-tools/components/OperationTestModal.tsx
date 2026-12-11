import { useState } from 'react';
import {
  Alert,
  Button,
  Checkbox,
  Group,
  Modal,
  SegmentedControl,
  Stack,
  Text,
  Textarea,
} from '@mantine/core';
import type {
  HttpToolOperationInput,
  HttpToolOperationPreview,
  HttpToolOperationTestRequest,
  HttpToolOperationTestResult,
} from '../types/httpToolOperation';
import { methodHasBody } from '../utils/operationDraft';
import { testErrorsFrom, type OperationErrors } from '../utils/operationErrors';
import { member, parseOrderedJson, stringifyOrderedJson, type OrderedJson } from '../utils/orderedJson';
import { buildArguments, stateFromArguments, type ArgState } from '../utils/argumentsState';
import { ArgumentsForm } from './ArgumentsForm';
import { OperationTestResult } from './OperationTestResult';

interface OperationTestModalProps {
  // A chamada ao teste, da página: no cadastro, /test; na edição, /{operationId}/test, para o segredo não
  // redigitado valer o gravado (#346).
  onExecute: (request: HttpToolOperationTestRequest) => Promise<HttpToolOperationTestResult>;
  // O rascunho do editor no momento da abertura, e a prévia dele (o formulário sai de `function.parameters`).
  input: HttpToolOperationInput;
  preview: HttpToolOperationPreview;
  onClose: () => void;
  // Um 400 em `operation.*`: o modal fecha e os erros vão aos campos do editor, sem o prefixo.
  onEditorErrors: (errors: OperationErrors) => void;
}

export const SIDE_EFFECTS_CONFIRMATION = 'Entendo que esta chamada cria ou altera dados de verdade';
const TEST_FAILURE = 'Não foi possível executar o teste. Tente novamente.';

// "Testar" (change telas-da-operacao, D7). O editor monta este modal com uma `key` nova a cada abertura: a caixa
// de efeito colateral começa desmarcada sempre. Num POST, PUT ou PATCH sem a caixa, "Executar" fica desabilitado e
// a chamada nem é feita. O pedido leva só `operation`, `arguments` e `confirmSideEffects`.
export function OperationTestModal({
  onExecute,
  input,
  preview,
  onClose,
  onEditorErrors,
}: OperationTestModalProps) {
  const [running, setRunning] = useState(false);
  const schema: OrderedJson = member(preview.function, 'parameters') ?? { kind: 'object', entries: [] };
  const hasSideEffects = methodHasBody(input.method);
  const [mode, setMode] = useState<'form' | 'json'>('form');
  const [argState, setArgState] = useState<ArgState>({});
  const [jsonText, setJsonText] = useState('{}');
  const [jsonError, setJsonError] = useState<string>();
  const [confirmed, setConfirmed] = useState(false);
  const [result, setResult] = useState<HttpToolOperationTestResult>();
  const [failure, setFailure] = useState<string[]>([]);

  // O resultado deixa de aparecer quando os argumentos ou a caixa mudam.
  const clearResult = () => {
    setResult(undefined);
    setFailure([]);
  };

  const switchMode = (next: string) => {
    if (next === 'json') {
      setJsonText(stringifyOrderedJson(buildArguments(schema, argState), 2));
      setJsonError(undefined);
      setMode('json');
      return;
    }
    try {
      setArgState(stateFromArguments(schema, parseOrderedJson(jsonText)));
      setJsonError(undefined);
      setMode('form');
    } catch (error) {
      setJsonError(`Corrija o JSON para voltar ao formulário. ${(error as Error).message}`);
    }
  };

  const execute = () => {
    if (hasSideEffects && !confirmed) return;
    let args: OrderedJson;
    if (mode === 'json') {
      try {
        args = parseOrderedJson(jsonText);
      } catch (error) {
        setJsonError((error as Error).message);
        return;
      }
    } else {
      args = buildArguments(schema, argState);
    }
    clearResult();
    setRunning(true);
    onExecute({ operation: input, arguments: args, confirmSideEffects: hasSideEffects ? confirmed : false })
      .then(setResult, (error: unknown) => {
        const errors = testErrorsFrom(error);
        if (errors?.editor) {
          onEditorErrors(errors.editor);
          return;
        }
        setFailure(errors && errors.modal.length > 0 ? errors.modal : [TEST_FAILURE]);
      })
      .finally(() => setRunning(false));
  };

  const problems = Object.fromEntries((result?.problems ?? []).map((problem) => [problem.path, problem.rule]));

  return (
    <Modal opened onClose={onClose} title="Testar" size="xl">
      <Stack gap="md">
        {hasSideEffects && (
          <Alert color="orange" data-testid="side-effects-warning">
            Este teste chama a API de verdade com o verbo {input.method}. Ela pode criar, alterar ou apagar dados.
          </Alert>
        )}

        <SegmentedControl
          value={mode}
          onChange={switchMode}
          data={[
            { value: 'form', label: 'Formulário' },
            { value: 'json', label: 'JSON' },
          ]}
          w="fit-content"
        />

        {mode === 'form' ? (
          <ArgumentsForm
            schema={schema}
            state={argState}
            onChange={(next) => {
              setArgState(next);
              clearResult();
            }}
            problems={problems}
          />
        ) : (
          <Textarea
            label="Argumentos em JSON"
            description="O objeto como o modelo mandaria."
            value={jsonText}
            onChange={(event) => {
              setJsonText(event.currentTarget.value);
              setJsonError(undefined);
              clearResult();
            }}
            rows={5}
            styles={{ input: { fontFamily: 'var(--mantine-font-family-monospace)' } }}
          />
        )}
        {jsonError && (
          <Text size="sm" c="red" data-testid="arguments-json-error">
            {jsonError}
          </Text>
        )}

        {hasSideEffects && (
          <Checkbox
            label={SIDE_EFFECTS_CONFIRMATION}
            checked={confirmed}
            onChange={(event) => {
              setConfirmed(event.currentTarget.checked);
              clearResult();
            }}
          />
        )}

        <Group>
          <Button
            variant="outline"
            onClick={execute}
            disabled={hasSideEffects && !confirmed}
            loading={running}
          >
            Executar
          </Button>
        </Group>

        {failure.length > 0 && (
          <Alert color="red" data-testid="operation-test-failure">
            {failure.map((message, index) => (
              <Text key={index} size="sm">
                {message}
              </Text>
            ))}
          </Alert>
        )}
        {result && <OperationTestResult result={result} />}
      </Stack>
    </Modal>
  );
}
