import { ApiError } from '../api/httpToolsApi';

// O 400 da API como erro por campo, com o nome de fio do campo (a chave do formulário).
export function fieldErrorsFrom(error: unknown): Record<string, string> | undefined {
  if (error instanceof ApiError && error.status === 400 && error.problem?.errors) {
    return Object.fromEntries(
      Object.entries(error.problem.errors).map(([field, messages]) => [field, messages[0]]),
    );
  }
  return undefined;
}
