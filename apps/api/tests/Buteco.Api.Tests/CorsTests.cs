using Buteco.Api.Tests.Support;

namespace Buteco.Api.Tests;

// No host compartilhado de composição desde a change api-logica-pura-fora-do-conteiner (#385, D2): a asserção é só o
// header do pipeline, que não depende do banco.
[Collection(ApiHostCompositionCollection.Name)]
public class CorsTests(ApiFactoryFixture factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task GetAgents_WithAllowedOrigin_ReturnsAccessControlAllowOriginHeader()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/agents");
        request.Headers.Add("Origin", "http://localhost:5173");

        var response = await _client.SendAsync(request);

        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values));
        Assert.Equal("http://localhost:5173", Assert.Single(values!));
    }
}
