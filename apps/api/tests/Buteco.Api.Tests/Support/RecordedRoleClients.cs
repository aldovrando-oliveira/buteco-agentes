using System.Net.Http.Headers;
using Buteco.Api.Identity.Clients;
using Buteco.Api.Infrastructure;
using Buteco.Api.Users;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Api.Tests.Support;

/// <summary>
/// Um usuário gravado com o papel do caso (desativado, se for o caso) e um access token do emissor real
/// para o <c>sub</c> dele, com o <c>role</c> do claim que o caso pede. É o arranjo dos testes de papel
/// gravado da #324 (<c>McpServerUrlChangeByRoleTests</c>), aqui reutilizável: o token padrão das
/// fixtures tem um <c>sub</c> que não é usuário, e não serve para o lado do Admin nem do Operador.
/// </summary>
public static class RecordedRoleClients
{
    public static async Task<(HttpClient Client, Guid UserId)> CreateAsync(WebApplicationFactory<Program> factory, UserRole recordedRole, string tokenRole, bool active = true)
    {
        Guid userId;
        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = DateTimeOffset.UtcNow;
            var user = User.Create($"papel-{Guid.NewGuid():N}@example.com", "Pessoa de Teste", passwordHash: null, now, recordedRole);
            if (!active)
            {
                user.Deactivate(now);
            }

            dbContext.Users.Add(user);
            await dbContext.SaveChangesAsync();
            userId = user.Id;
        }

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            TestIssuerTokens.ForClient(factory.Services, IdentityClients.PanelClientId, userId.ToString(), tokenRole));
        return (client, userId);
    }
}
