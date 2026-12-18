using System.Net;
using Buteco.Api.Tests.Support;

namespace Buteco.Api.Tests;

// No host compartilhado de composição desde a change api-logica-pura-fora-do-conteiner (#385, D2): o /health não tem
// check de banco.
[Collection(ApiHostCompositionCollection.Name)]
public class HealthCheckTests(ApiFactoryFixture factory)
{
    [Fact]
    public async Task Health_Endpoint_Returns_Ok()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
