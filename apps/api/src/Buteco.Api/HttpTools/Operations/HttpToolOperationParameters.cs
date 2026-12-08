using Buteco.Api.HttpTools.Entities;
using Buteco.Api.HttpTools.Security;
using Buteco.Api.HttpTools.Validation;
using Buteco.HttpToolContract;

namespace Buteco.Api.HttpTools.Operations;

/// <summary>
/// O rascunho validado → o elemento do jsonb (change operacoes-de-ferramenta, D6): o valor secreto é cifrado
/// com a cifra da credencial da Ferramenta e gravado só cifrado; o não secreto vai em claro.
/// </summary>
public static class HttpToolOperationParameters
{
    /// <param name="keptEncryptedValue">Na edição, o valor cifrado mantido do parâmetro gravado com o mesmo
    /// lugar e o mesmo nome, quando o secreto vem sem valor.</param>
    public static HttpToolOperationParameter ToEntity(HttpToolOperationParameterDraft draft, IHttpToolCredentialCipher cipher, string? keptEncryptedValue = null)
    {
        if (draft.Source != HttpToolParameterSource.Fixed)
        {
            return new(draft.Name, draft.Location, draft.Type, draft.Source, draft.Required, draft.Description, null, false, null);
        }

        if (!draft.Secret)
        {
            return new(draft.Name, draft.Location, draft.Type, draft.Source, true, draft.Description, draft.FixedValue, false, null);
        }

        var encrypted = draft.FixedValue is null ? keptEncryptedValue : cipher.Encrypt(draft.FixedValue);
        return new(draft.Name, draft.Location, draft.Type, draft.Source, true, draft.Description, null, true,
            encrypted ?? throw new InvalidOperationException("Valor secreto sem valor novo nem valor gravado para manter."));
    }

    /// <summary>
    /// O valor cifrado gravado que um secreto sem valor mantém: o do parâmetro com o mesmo lugar e o mesmo
    /// nome, se ele também era fixo e secreto (D6). Nulo quando não há o que manter.
    /// </summary>
    public static string? KeptEncryptedValue(IReadOnlyList<HttpToolOperationParameter> stored, HttpToolOperationParameterDraft draft) =>
        stored.FirstOrDefault(parameter =>
            parameter.IsFixedSecret &&
            parameter.Location == draft.Location &&
            string.Equals(parameter.Name, draft.Name, StringComparison.Ordinal))?.EncryptedFixedValue;
}
