namespace Buteco.Api.OutboundAuth;

/// <summary>
/// O resultado do pedido de token: o token, ou a falha já classificada num dos motivos de
/// <see cref="OAuthTokenFailureReason"/>, com a mensagem pronta (sem secret, sem
/// <c>error_description</c>, sem endereço resolvido), já com o fecho de quem chamou
/// (<see cref="OAuthTokenCaller.AfterFailure"/>).
/// </summary>
public sealed record OAuthTokenResult(string? AccessToken, int? ExpiresInSeconds, OAuthTokenFailureReason? FailureReason, string? Message)
{
    public bool Succeeded => AccessToken is not null;

    public static OAuthTokenResult Token(string accessToken, int? expiresInSeconds) => new(accessToken, expiresInSeconds, null, null);

    public static OAuthTokenResult Failed(OAuthTokenFailureReason reason, string message) => new(null, null, reason, message);
}
