namespace Buteco.Api.HttpTools.Entities;

/// <summary>
/// Uma operação da Ferramenta (#340; change operacoes-de-ferramenta, D1). Na tela, "Endpoint"; para o
/// modelo, "Função". Pertence a uma <see cref="HttpTool"/> por FK em <c>Restrict</c>. Tem exclusão real
/// (D10): a execução (#345) registra a chamada pelo nome da função e pela Ferramenta, nunca pelo id da
/// operação.
/// </summary>
public class HttpToolOperation
{
    public Guid Id { get; private set; }

    public Guid HttpToolId { get; private set; }

    // GET, POST, PUT ou PATCH, em maiúsculas: o mesmo texto no banco, no fio e na requisição da #345.
    public string Method { get; private set; } = null!;

    public string PathTemplate { get; private set; } = null!;

    public string FunctionName { get; private set; } = null!;

    public string FunctionDescription { get; private set; } = null!;

    public bool AskConfirmation { get; private set; }

    // Nulo: vale o da Ferramenta.
    public int? TimeoutSeconds { get; private set; }

    // Nulo: vale o da Ferramenta.
    public int? ResponseMaxCharacters { get; private set; }

    public IReadOnlyList<HttpToolOperationParameter> Parameters { get; private set; } = [];

    // O JSON Schema do body como veio, compacto; nulo sem body (D7).
    public string? BodySchema { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    private HttpToolOperation()
    {
    }

    public HttpToolOperation(Guid httpToolId, HttpToolOperationDetails details)
    {
        Id = Guid.NewGuid();
        HttpToolId = httpToolId;
        Apply(details);
        CreatedAt = DateTimeOffset.UtcNow;
        UpdatedAt = CreatedAt;
    }

    public void Update(HttpToolOperationDetails details)
    {
        Apply(details);
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    private void Apply(HttpToolOperationDetails details)
    {
        Method = details.Method;
        PathTemplate = details.PathTemplate;
        FunctionName = details.FunctionName;
        FunctionDescription = details.FunctionDescription;
        AskConfirmation = details.AskConfirmation;
        TimeoutSeconds = details.TimeoutSeconds;
        ResponseMaxCharacters = details.ResponseMaxCharacters;
        Parameters = details.Parameters;
        BodySchema = details.BodySchema;
    }
}

/// <summary>Os campos validados de uma operação, com os valores secretos já cifrados.</summary>
public sealed record HttpToolOperationDetails(
    string Method,
    string PathTemplate,
    string FunctionName,
    string FunctionDescription,
    bool AskConfirmation,
    int? TimeoutSeconds,
    int? ResponseMaxCharacters,
    IReadOnlyList<HttpToolOperationParameter> Parameters,
    string? BodySchema);
