import type {
  HttpToolOperationParameter,
  HttpToolOperationParameterInput,
  HttpToolParameterLocation,
  HttpToolParameterSource,
  HttpToolParameterType,
} from '../types/httpToolOperation';

// As linhas da tabela de parâmetros e o que cada uma envia (change telas-da-operacao, D5).
//
// O PUT da operação (#343) mantém o valor cifrado de um secreto que chega sem `fixedValue`, se havia um secreto
// gravado com o mesmo lugar e o mesmo nome; troca com valor; e não tem "secreto sem valor": descartar é a linha sair,
// virar Modelo ou deixar de ser secreta. A API aceita também `""` como "manter", então só a tela impede o vazio: um
// secreto nunca sai com `fixedValue: ""`.

export interface ParameterRow {
  // Identidade estável da linha, para o aviso de descarte e para o React; não vai à API.
  key: string;
  name: string;
  location: HttpToolParameterLocation;
  type: HttpToolParameterType;
  source: HttpToolParameterSource;
  required: boolean;
  description: string;
  fixedValue: string;
  secret: boolean;
  // O nome e o lugar do secreto gravado que esta linha leu da API; nulo nas outras e nas novas.
  saved: { name: string; location: HttpToolParameterLocation } | null;
}

let nextKey = 0;
const newKey = () => `parametro-${(nextKey += 1)}`;

export function newParameterRow(): ParameterRow {
  return {
    key: newKey(),
    name: '',
    location: 'Query',
    type: 'String',
    source: 'Model',
    required: false,
    description: '',
    fixedValue: '',
    secret: false,
    saved: null,
  };
}

/** As linhas da operação lida da API. O secreto chega sem valor e com a marca do gravado. */
export function rowsFromParameters(parameters: HttpToolOperationParameter[]): ParameterRow[] {
  return parameters.map((parameter) => ({
    key: newKey(),
    name: parameter.name,
    location: parameter.location,
    type: parameter.type,
    source: parameter.source,
    required: parameter.location === 'Path' || parameter.required,
    description: parameter.description ?? '',
    fixedValue: parameter.secret ? '' : (parameter.fixedValue ?? ''),
    secret: parameter.secret,
    saved: parameter.secret ? { name: parameter.name, location: parameter.location } : null,
  }));
}

/** A linha que é Fixo e Secreto e ainda é o secreto gravado (pode manter o valor sem redigitar). */
export function isSavedSecret(row: ParameterRow): boolean {
  return row.saved !== null && row.source === 'Fixed' && row.secret;
}

/** A linha que, salva como está, mantém o valor gravado: secreto gravado, campo vazio, mesmo nome e lugar. */
export function keepsSavedSecret(row: ParameterRow): boolean {
  return (
    isSavedSecret(row) &&
    row.fixedValue === '' &&
    row.name === row.saved!.name &&
    row.location === row.saved!.location
  );
}

/** O que a linha envia. O secreto com o campo vazio vai sem a chave `fixedValue` ("manter"). */
export function parameterInput(row: ParameterRow): HttpToolOperationParameterInput {
  const base = { name: row.name, location: row.location, type: row.type };
  if (row.source === 'Model') {
    const description = row.description.trim();
    return {
      ...base,
      source: 'Model',
      required: row.location === 'Path' || row.required,
      ...(description ? { description } : {}),
    };
  }
  if (!row.secret) {
    return { ...base, source: 'Fixed', fixedValue: row.fixedValue };
  }
  return {
    ...base,
    source: 'Fixed',
    secret: true,
    ...(row.fixedValue !== '' ? { fixedValue: row.fixedValue } : {}),
  };
}

export interface DiscardedSecret {
  name: string;
  location: HttpToolParameterLocation;
}

/**
 * Os secretos gravados que o salvar descarta, pela `key` da linha (não pela posição): a linha removida, trocada
 * para Modelo ou com "Secreto" desmarcado. Remarcar antes de salvar volta a manter. Renomear ou mudar o lugar sem
 * redigitar não é descarte: a API recusa no `fixedValue`.
 */
export function discardedSecrets(initial: ParameterRow[], current: ParameterRow[]): DiscardedSecret[] {
  return initial
    .filter((row) => row.saved !== null)
    .filter((row) => {
      const now = current.find((candidate) => candidate.key === row.key);
      return !now || !isSavedSecret(now);
    })
    .map((row) => ({ name: row.saved!.name, location: row.saved!.location }));
}
