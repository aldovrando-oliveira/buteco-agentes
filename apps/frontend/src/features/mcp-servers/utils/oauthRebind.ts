import {
  destinationRebind,
  type DestinationRebind,
  type DestinationRebindInput,
} from '../../../components/outbound-auth/destinationRebind';
import { mcpAuthTexts } from './mcpAuthTexts';

// O rebind do servidor MCP: a regra compartilhada com os itens do MCP ("a Url do servidor MCP", "a URL
// de token", "o client id"). A regra saiu daqui para components/outbound-auth/destinationRebind.ts
// quando a Ferramenta virou o segundo consumidor (change telas-catalogo-de-ferramentas, D1); o nome e a
// forma deste módulo ficaram, e o teste dele não mudou.
export type OAuthRebindInput = DestinationRebindInput;
export type OAuthRebind = DestinationRebind;

export function oauthRebind(input: OAuthRebindInput): OAuthRebind {
  return destinationRebind(input, mcpAuthTexts.rebindLabels);
}
