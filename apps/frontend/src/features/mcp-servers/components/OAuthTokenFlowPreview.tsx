import { OAuthTokenFlowBox } from '../../../components/outbound-auth/OAuthTokenFlowBox';
import type { OAuthClientAuthMethod } from '../../../components/outbound-auth/types';
import { mcpAuthTexts } from '../utils/mcpAuthTexts';

interface OAuthTokenFlowPreviewProps {
  url: string;
  tokenUrl: string;
  clientId: string;
  scope: string;
  audience: string;
  clientAuthMethod: OAuthClientAuthMethod;
  sendResource: boolean;
}

// A caixa do token do servidor MCP: a caixa compartilhada com os textos do MCP. A caixa saiu daqui para
// components/outbound-auth/OAuthTokenFlowBox.tsx quando a Ferramenta virou o segundo consumidor (change
// telas-catalogo-de-ferramentas, D1); o nome e as props deste componente ficaram, e o teste dele não mudou.
export function OAuthTokenFlowPreview(props: OAuthTokenFlowPreviewProps) {
  return <OAuthTokenFlowBox {...props} texts={mcpAuthTexts.tokenFlow} />;
}
