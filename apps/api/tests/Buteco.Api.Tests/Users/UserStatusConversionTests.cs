using Buteco.Api.Infrastructure;
using Buteco.Api.Tests.Support;
using Buteco.Api.Users;
using Microsoft.EntityFrameworkCore;

namespace Buteco.Api.Tests.Users;

/// <summary>
/// O texto de <c>users.status</c> (spec <c>local-users</c>, "O estado convidado é lido como convidado" e
/// "Estado desconhecido falha na leitura"; design.md da change convites-redefinicao-senha, D2): <c>invited</c> é
/// lido como convidado, e texto desconhecido falha na leitura em vez de virar desativado.
///
/// <para>
/// Sem banco desde a change api-logica-pura-fora-do-conteiner (#385, D1): o conversor é o da propriedade no modelo
/// do <see cref="AppDbContext"/>, montado sem abrir conexão, e é o mesmo delegate que o EF usa ao materializar a
/// linha. A leitura pelo banco com o status afirmado continua na
/// <c>InvitationLifecycleTests.Activate_OnTheInvited_Is409_AndItStaysInvited</c>; o texto desconhecido lido pelo
/// banco não tem outro caso (perda declarada no design).
/// </para>
///
/// <para>
/// Verificado contra o defeito (tasks.md da convites-redefinicao-senha, 3.1, e o guarda g2 da #385): com a
/// conversão de antes (<c>value == "active" ? Active : Deactivated</c>), os dois casos reprovam.
/// </para>
/// </summary>
public class UserStatusConversionTests
{
    private static object? Read(string text)
    {
        using var context = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseButecoAgentsNpgsql("Host=localhost").Options);

        var converter = context.Model.FindEntityType(typeof(User))!.FindProperty(nameof(User.Status))!.GetValueConverter();
        Assert.NotNull(converter);
        return converter!.ConvertFromProvider(text);
    }

    [Fact]
    public void Invited_IsReadAsInvited()
    {
        Assert.Equal(UserStatus.Invited, Read("invited"));
    }

    [Fact]
    public void UnknownText_FailsTheRead_CitingTheValue()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Read("qualquer"));

        Assert.Contains("'qualquer'", exception.Message, StringComparison.Ordinal);
    }
}
