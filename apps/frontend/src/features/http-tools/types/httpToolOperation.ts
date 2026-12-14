import type { OrderedJson } from '../utils/orderedJson';

// A operação da Ferramenta como a API a devolve (HttpToolOperationResponse em apps/api; spec
// http-tool-operation-catalog). O valor fixo secreto nunca volta: o parâmetro vem com `secret: true` e
// `fixedValue: null`. Limites nulos = "vale o da Ferramenta". O `body` é lido pelo parser ordenado (change
// telas-da-operacao, D3), porque a ordem das chaves é a que o modelo vê.

export type HttpToolMethod = 'GET' | 'POST' | 'PUT' | 'PATCH';
export type HttpToolParameterLocation = 'Path' | 'Query' | 'Header';
export type HttpToolParameterType = 'String' | 'Integer' | 'Number' | 'Boolean';
export type HttpToolParameterSource = 'Model' | 'Fixed';

export interface HttpToolOperationParameter {
  name: string;
  location: HttpToolParameterLocation;
  type: HttpToolParameterType;
  source: HttpToolParameterSource;
  required: boolean;
  description: string | null;
  fixedValue: string | null;
  secret: boolean;
}

export interface HttpToolOperation {
  id: string;
  httpToolId: string;
  method: string;
  path: string;
  functionName: string;
  functionDescription: string;
  askConfirmation: boolean;
  timeoutSeconds: number | null;
  responseMaxCharacters: number | null;
  parameters: HttpToolOperationParameter[];
  // A árvore ordenada do JSON Schema do body, ou nulo sem body.
  body: OrderedJson | null;
  createdAt: string;
  updatedAt: string;
}

// O parâmetro no corpo do cadastro, da edição, da prévia e do teste. `fixedValue` ausente no secreto gravado =
// "manter o gravado" (D5): a tela nunca manda `fixedValue: ""` num secreto.
export interface HttpToolOperationParameterInput {
  name: string;
  location: HttpToolParameterLocation;
  type: HttpToolParameterType;
  source: HttpToolParameterSource;
  required?: boolean;
  description?: string;
  fixedValue?: string;
  secret?: boolean;
}

export interface HttpToolOperationInput {
  method: HttpToolMethod;
  path: string;
  functionName: string;
  functionDescription: string;
  askConfirmation: boolean;
  // Nulo = "vale o da Ferramenta". Um texto que não é inteiro vai como texto, e a API responde 400 no campo.
  timeoutSeconds: number | string | null;
  responseMaxCharacters: number | string | null;
  parameters: HttpToolOperationParameterInput[];
  // Ausente quando não há body (GET, ou sem campo).
  body?: OrderedJson;
}

// POST /http-tools/{id}/operations/preview (HttpToolOperationPreviewResponse). `function` é a saída da lib,
// lida pelo parser ordenado e mostrada como veio. A prévia não diz nada da credencial.
export interface HttpToolOperationPreviewFixedValue {
  name: string;
  location: HttpToolParameterLocation;
  value: string;
  secret: boolean;
}

export interface HttpToolOperationPreview {
  function: OrderedJson;
  request: {
    method: string;
    url: string;
    fixedValues: HttpToolOperationPreviewFixedValue[];
    timeoutSeconds: number;
    responseMaxCharacters: number;
  };
}

// Os desfechos do "Testar", pelo nome do membro que a API escreve (HttpToolOperationTestOutcome em
// apps/api/src/Buteco.Api/HttpTools/Testing). Lista própria; o HttpToolOperationTestOutcomeWireAgreementTests do
// apps/api lê esta união e reprova se ela divergir do enum (change telas-da-operacao, D10).
export type HttpToolOperationTestOutcome =
  | 'Delivered'
  | 'DeliveredTruncated'
  | 'NotJson'
  | 'Redirect'
  | 'ServerError'
  | 'InvalidArguments'
  | 'DestinationBlocked'
  | 'AuthenticationFailed'
  | 'NetworkFailure'
  | 'Timeout'
  | 'SavedConfigurationInvalid';

export interface HttpToolOperationTestRequest {
  operation: HttpToolOperationInput;
  arguments: OrderedJson;
  confirmSideEffects: boolean;
}

export interface HttpToolOperationTestResult {
  // `string`, e não só a união: o valor vem da rede, e um desfecho desconhecido recebe o texto neutro.
  outcome: HttpToolOperationTestOutcome | string;
  request: {
    method: string;
    url: string;
    headers: { name: string; value: string }[];
    body: string | null;
  } | null;
  response: {
    status: number;
    durationMs: number;
    contentType: string | null;
    sizeBytes: number;
    sizeIsPartial: boolean;
    body: string | null;
    bodyTruncated: boolean;
    bodyIsBinary: boolean;
  } | null;
  modelText: string | null;
  problems: { path: string; rule: string }[];
  message: string | null;
}
