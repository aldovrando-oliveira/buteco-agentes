namespace Buteco.Api.HttpTools.Connectivity;

/// <summary>
/// O resultado do teste de token: sem o token, sem <c>expires_in</c> e sem nada da resposta do
/// servidor de autorização além do que a mensagem do cliente traz (host, status e código registrado).
/// </summary>
public sealed record HttpToolTokenTestResult(bool Success, HttpToolTokenTestFailureReason? FailureReason, string? Message)
{
    public static HttpToolTokenTestResult Successful() => new(true, null, null);

    public static HttpToolTokenTestResult Failed(HttpToolTokenTestFailureReason reason, string message) => new(false, reason, message);
}
