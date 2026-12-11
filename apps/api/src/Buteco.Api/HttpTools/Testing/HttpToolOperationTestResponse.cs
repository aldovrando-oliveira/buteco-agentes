namespace Buteco.Api.HttpTools.Testing;

/// <summary>O resultado do teste de uma operação (change testar-operacao, D12).</summary>
/// <param name="Request">A requisição enviada, com a credencial, o token e os segredos mascarados; nula se nada saiu.</param>
/// <param name="Response">A resposta da API; nula se não houve resposta.</param>
/// <param name="ModelText">O texto exato que voltaria ao modelo; nulo em <c>SavedConfigurationInvalid</c>.</param>
/// <param name="Problems">Os argumentos inválidos (caminho e regra do schema), para a tela apontar os campos.</param>
/// <param name="Message">A explicação de <c>SavedConfigurationInvalid</c>, sem valor; nula nos outros.</param>
public sealed record HttpToolOperationTestResponse(
    HttpToolOperationTestOutcome Outcome,
    HttpToolOperationTestSentRequest? Request,
    HttpToolOperationTestApiResponse? Response,
    string? ModelText,
    IReadOnlyList<HttpToolOperationTestProblem> Problems,
    string? Message);

public sealed record HttpToolOperationTestSentRequest(string Method, string Url, IReadOnlyList<HttpToolOperationTestHeader> Headers, string? Body);

public sealed record HttpToolOperationTestHeader(string Name, string Value);

/// <param name="SizeBytes">O <c>Content-Length</c>; sem ele, os bytes lidos (parcial se a leitura parou na janela).</param>
/// <param name="Body">O corpo com o limite e a omissão de segredo; nulo no binário e no vazio.</param>
public sealed record HttpToolOperationTestApiResponse(
    int Status,
    long DurationMs,
    string? ContentType,
    long SizeBytes,
    bool SizeIsPartial,
    string? Body,
    bool BodyTruncated,
    bool BodyIsBinary);

public sealed record HttpToolOperationTestProblem(string Path, string Rule);
