import { Alert, Text } from '@mantine/core';
import { ActionDenied } from '../../../components/feedback/ActionDenied';
import { PRAZO_DO_PAPEL } from '../../../components/feedback/accessTexts';
import { ApiError } from '../api/httpToolsApi';

// O 403 de uma ação no lugar onde ela mostra a falha (spec panel-roles, "O 403 na carga e na ação"): sem
// corpo, o aviso do quadro AcessoNegado; com `title` (o destino da Ferramenta, "Só o Admin altera a URL base e
// a URL de token de uma Ferramenta."), o `title` da API com o texto do prazo.
export function HttpToolActionError({ error }: { error: unknown }) {
  if (!(error instanceof ApiError) || error.status !== 403) {
    return null;
  }
  if (!error.title) {
    return <ActionDenied />;
  }
  return (
    <Alert color="red" role="alert" title={error.title} data-testid="http-tool-action-denied">
      <Text size="sm">{PRAZO_DO_PAPEL}</Text>
    </Alert>
  );
}
