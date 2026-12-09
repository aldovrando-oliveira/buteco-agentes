namespace Buteco.HttpToolContract;

/// <summary>
/// Um parâmetro como a montagem da requisição o lê: o mesmo do <see cref="HttpToolParameterShape"/>, mais o
/// valor fixo, já decifrado quando é secreto. Separado do shape da projeção de propósito (D8 da #343): o que
/// vai à projeção nunca tem valor fixo.
/// </summary>
public sealed record HttpToolInvocationParameter(HttpToolParameterShape Shape, string? FixedValue, bool Secret);

/// <summary>
/// A entrada da montagem da requisição (change execucao-de-ferramentas, D6): o verbo, a URL base da
/// Ferramenta, o path cadastrado, os parâmetros na ordem cadastrada, se há body, e o header da autenticação
/// <c>CustomHeader</c> da Ferramenta (nulo nos outros tipos), que nenhum parâmetro pode usar (R3).
/// </summary>
public sealed record HttpToolInvocationShape(
    string Method,
    string BaseUrl,
    string PathTemplate,
    IReadOnlyList<HttpToolInvocationParameter> Parameters,
    bool HasBody,
    string? AuthHeaderName)
{
    /// <summary>Os valores fixos secretos, para a omissão no texto ao modelo (D12).</summary>
    public IEnumerable<string> SecretValues =>
        Parameters.Where(parameter => parameter.Secret && !string.IsNullOrEmpty(parameter.FixedValue)).Select(parameter => parameter.FixedValue!);
}
