import { destinationRebind } from '../../../components/outbound-auth/destinationRebind';
import type { OutboundAuthType } from '../../../components/outbound-auth/types';
import { httpToolAuthTexts } from './httpToolAuthTexts';

// Qual teste de token o formulário da Ferramenta faz (change telas-catalogo-de-ferramentas, D5):
// - `saved`: POST /http-tools/{id}/token-test, com a configuração SALVA (Admin e Operador);
// - `unsaved`: POST /http-tools/token-test, com o que está digitado (só o Admin: a API responde 403 ao
//   Operador, "Só o Admin testa o token de uma configuração não salva.");
// - `blocked`: nenhum, e o botão fica desabilitado.
// Só existe com o tipo OAuth selecionado: o botão não aparece nos outros.
//
// Função pura, como o connectionTestMode do MCP, porque a mesma pergunta decide a rota, o `disabled` e a
// nota. Não reaproveita a do MCP: ela não tem o caso do Operador, que nunca testa o não salvo.
export type TokenTestMode = 'saved' | 'unsaved' | 'blocked';

export interface TokenTestModeInput {
  isEditing: boolean;
  // O papel pode testar uma configuração não salva: só o Admin (o mesmo papel que altera o destino).
  canTestUnsaved: boolean;
  savedAuthType: OutboundAuthType;
  authType: OutboundAuthType;
  credential: string;
  savedUrl: string;
  url: string;
  savedTokenUrl: string;
  tokenUrl: string;
  savedClientId: string;
  clientId: string;
}

export function tokenTestMode(input: TokenTestModeInput): TokenTestMode {
  if (!input.isEditing) {
    return 'unsaved';
  }
  // Entrar no OAuth: a credencial salva não serve ao tipo novo, e o teste salvo usaria o tipo antigo.
  if (input.authType !== input.savedAuthType) {
    return input.canTestUnsaved && input.credential.trim() ? 'unsaved' : 'blocked';
  }
  // O Operador testa sempre a configuração salva, com a nota de que as alterações só valem depois de salvar.
  if (!input.canTestUnsaved) {
    return 'saved';
  }
  if (input.credential.trim()) {
    return 'unsaved';
  }
  const moved =
    destinationRebind(
      {
        savedUrl: input.savedUrl,
        url: input.url,
        savedTokenUrl: input.savedTokenUrl,
        tokenUrl: input.tokenUrl,
        savedClientId: input.savedClientId,
        clientId: input.clientId,
      },
      httpToolAuthTexts.rebindLabels,
    ).items.length > 0;
  return moved ? 'blocked' : 'saved';
}
