import { useMemo, useState } from 'react';
import { Alert, Button, Stack, Text } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useNavigate } from 'react-router';
import { DetailHeader } from '../../../components/layout/DetailHeader';
import { is403 } from '../../../utils/failureNotice';
import { notifyFailure } from '../../../utils/notifyFailure';
import { useAgentsQuery } from '../../agents/api/useAgents';
import {
  useCreateHttpToolOperationMutation,
  useDeleteHttpToolOperationMutation,
  usePreviewHttpToolOperationMutation,
  useTestHttpToolOperationMutation,
  useUpdateHttpToolOperationMutation,
} from '../api/useHttpToolOperations';
import { HttpToolActionError } from './HttpToolActionError';
import type { HttpTool } from '../types/httpTool';
import type {
  HttpToolOperation,
  HttpToolOperationInput,
  HttpToolOperationPreview,
} from '../types/httpToolOperation';
import { agentsUsingOperation } from '../utils/agentUsage';
import {
  draftFromOperation,
  draftToInput,
  emptyDraft,
  requiredFieldErrors,
  type OperationDraft,
} from '../utils/operationDraft';
import { operationErrorsFrom, type OperationErrors } from '../utils/operationErrors';
import { discardedSecrets, type DiscardedSecret } from '../utils/operationParameters';
import { AgentViewModal } from '../components/AgentViewModal';
import { DeleteOperationModal } from '../components/DeleteOperationModal';
import { DiscardSecretModal } from '../components/DiscardSecretModal';
import { OperationForm } from '../components/OperationForm';
import { OperationTestModal } from '../components/OperationTestModal';

interface OperationEditorProps {
  tool: HttpTool;
  // A operação gravada na edição; ausente no cadastro.
  operation?: HttpToolOperation;
}

// De onde veio o erro mostrado no editor: muda o fim do aviso.
type ErrorSource = 'save' | 'preview' | 'test';
const ALERT_TEXT: Record<ErrorSource, string> = {
  save: 'Corrija os campos destacados.',
  preview: 'Corrija os campos destacados. A prévia não foi gerada.',
  test: 'Corrija os campos destacados. O teste não foi executado.',
};

// O editor de endpoint, no cadastro e na edição (change telas-da-operacao, D1, D2, D5, D6 e D7): a peça de página
// que grava e chama a prévia e o teste, e repassa aos componentes (convenção do frontend). Guarda o rascunho, que vai
// igual ao salvar, à prévia e ao teste. Cabeçalho com as ações à direita ("O que o agente vê", "Testar" e,
// na edição, "Excluir"); o formulário com as ações no fim. A tela não recalcula o que a API faz: o erro que vale é o
// dela, no campo.
export function OperationEditor({ tool, operation }: OperationEditorProps) {
  const navigate = useNavigate();
  const isEditing = operation !== undefined;
  const backTo = `/http-tools/${tool.id}`;
  const initialDraft = useMemo(() => (operation ? draftFromOperation(operation) : emptyDraft()), [operation]);
  const [draft, setDraft] = useState<OperationDraft>(initialDraft);
  const [errors, setErrors] = useState<{ source: ErrorSource; value: OperationErrors }>();
  const [actionError, setActionError] = useState<unknown>();
  const [pendingDiscard, setPendingDiscard] = useState<DiscardedSecret[]>([]);
  const [agentView, setAgentView] = useState<HttpToolOperationPreview | null>(null);
  const [test, setTest] = useState<{ key: number; input: HttpToolOperationInput; preview: HttpToolOperationPreview }>();
  const [deleteOpened, setDeleteOpened] = useState(false);

  const createMutation = useCreateHttpToolOperationMutation(tool.id);
  const updateMutation = useUpdateHttpToolOperationMutation(tool.id, operation?.id ?? '');
  const deleteMutation = useDeleteHttpToolOperationMutation(tool.id, operation?.id ?? '');
  const previewMutation = usePreviewHttpToolOperationMutation(tool.id);
  const testMutation = useTestHttpToolOperationMutation(tool.id, operation?.id);
  const agentsQuery = useAgentsQuery();

  // O vazio do path, do nome e da descrição é a única coisa barrada antes de enviar.
  const passesRequired = (source: ErrorSource) => {
    const fields = requiredFieldErrors(draft);
    if (Object.keys(fields).length === 0) return true;
    setErrors({ source, value: { fields, others: [] } });
    return false;
  };

  const onFailure = (source: ErrorSource, failure: unknown, fallback: { title: string; message: string }) => {
    if (is403(failure)) {
      setActionError(failure);
      return;
    }
    const value = operationErrorsFrom(failure);
    if (value) {
      setErrors({ source, value });
      return;
    }
    notifyFailure(failure, fallback);
  };

  const send = () => {
    setPendingDiscard([]);
    setErrors(undefined);
    setActionError(undefined);
    const input = draftToInput(draft);
    const onSuccess = () => {
      notifications.show({
        color: 'green',
        title: isEditing ? 'Endpoint salvo' : 'Endpoint cadastrado',
        message: `A função "${input.functionName}" foi ${isEditing ? 'salva' : 'cadastrada'}.`,
      });
      navigate(backTo);
    };
    const onError = (failure: unknown) =>
      onFailure('save', failure, {
        title: isEditing ? 'Erro ao salvar o endpoint' : 'Erro ao cadastrar o endpoint',
        message: 'Não foi possível gravar o endpoint. Tente novamente.',
      });
    if (isEditing) updateMutation.mutate(input, { onSuccess, onError });
    else createMutation.mutate(input, { onSuccess, onError });
  };

  const save = () => {
    if (!passesRequired('save')) return;
    // O salvar que descarta um secreto gravado pede o aviso antes do PUT (D5).
    const discarded = isEditing ? discardedSecrets(initialDraft.rows, draft.rows) : [];
    if (discarded.length > 0) {
      setPendingDiscard(discarded);
      return;
    }
    send();
  };

  // "O que o agente vê" e "Testar" pedem a prévia do rascunho; um 400 vai aos campos, e o modal não abre.
  const preview = (purpose: 'view' | 'test') => {
    if (!passesRequired('preview')) return;
    setErrors(undefined);
    setActionError(undefined);
    const input = draftToInput(draft);
    previewMutation.mutate(input, {
      onSuccess: (result) => {
        if (purpose === 'view') setAgentView(result);
        else setTest((current) => ({ key: (current?.key ?? 0) + 1, input, preview: result }));
      },
      onError: (failure) =>
        onFailure('preview', failure, {
          title: 'Erro ao gerar a prévia',
          message: 'Não foi possível gerar a prévia do endpoint. Tente novamente.',
        }),
    });
  };

  const confirmDelete = () => {
    deleteMutation.mutate(undefined, {
      onSuccess: () => {
        setDeleteOpened(false);
        notifications.show({
          color: 'green',
          title: 'Endpoint excluído',
          message: `A função "${operation!.functionName}" foi excluída.`,
        });
        navigate(backTo);
      },
      onError: (failure) => {
        setDeleteOpened(false);
        if (is403(failure)) {
          setActionError(failure);
          return;
        }
        notifyFailure(failure, {
          title: 'Erro ao excluir o endpoint',
          message: 'Não foi possível excluir o endpoint. Tente novamente.',
        });
      },
    });
  };

  const fieldErrors = errors?.value.fields ?? {};
  const alert = errors && (
    <Alert color="red" data-testid="operation-form-alert">
      <Stack gap={4}>
        {errors.value.conflict && <Text size="sm">{errors.value.conflict}</Text>}
        {Object.keys(errors.value.fields).length > 0 && <Text size="sm">{ALERT_TEXT[errors.source]}</Text>}
        {errors.value.others.map((message, index) => (
          <Text key={index} size="sm">
            {message}
          </Text>
        ))}
      </Stack>
    </Alert>
  );

  return (
    <Stack gap="md">
      <DetailHeader
        backTo={backTo}
        backLabel={tool.name}
        title={operation ? operation.functionName : 'Novo endpoint'}
        actions={
          <>
            <Button variant="default" onClick={() => preview('view')} loading={previewMutation.isPending}>
              O que o agente vê
            </Button>
            <Button variant="outline" onClick={() => preview('test')}>
              Testar
            </Button>
            {isEditing && (
              <Button color="red" variant="outline" onClick={() => setDeleteOpened(true)}>
                Excluir
              </Button>
            )}
          </>
        }
      />

      <HttpToolActionError error={actionError} />

      <OperationForm
        tool={tool}
        draft={draft}
        onChange={setDraft}
        errors={fieldErrors}
        alert={alert}
        submitLabel={isEditing ? 'Salvar' : 'Cadastrar'}
        submitting={createMutation.isPending || updateMutation.isPending}
        onSubmit={save}
        onCancel={() => navigate(backTo)}
      />

      <DiscardSecretModal secrets={pendingDiscard} onBack={() => setPendingDiscard([])} onConfirm={send} />

      <AgentViewModal tool={tool} preview={agentView} onClose={() => setAgentView(null)} />

      {test && (
        <OperationTestModal
          key={test.key}
          input={test.input}
          preview={test.preview}
          onExecute={testMutation.mutateAsync}
          onClose={() => setTest(undefined)}
          onEditorErrors={(value) => {
            setTest(undefined);
            setErrors({ source: 'test', value });
          }}
        />
      )}

      {operation && (
        <DeleteOperationModal
          opened={deleteOpened}
          functionName={operation.functionName}
          agents={agentsQuery.data ? agentsUsingOperation(agentsQuery.data, tool.id, operation.id) : undefined}
          agentsLoading={agentsQuery.isLoading}
          deleting={deleteMutation.isPending}
          onCancel={() => setDeleteOpened(false)}
          onConfirm={confirmDelete}
        />
      )}
    </Stack>
  );
}
