namespace Buteco.Api.OutboundAuth;

/// <summary>
/// Quem pede o token (change catalogo-de-ferramentas, D5 e D7): o <c>HttpClient</c> nomeado por onde
/// o pedido sai, que é a categoria de log do <c>IHttpClientFactory</c>, e o fecho das mensagens de
/// falha (exceto a do destino bloqueado, que é fixa). No MCP, o fecho diz que nenhuma requisição foi
/// feita ao servidor MCP; na Ferramenta, não há fecho: o teste de token não faz outra requisição.
/// </summary>
public sealed record OAuthTokenCaller(string HttpClientName, string AfterFailure);
