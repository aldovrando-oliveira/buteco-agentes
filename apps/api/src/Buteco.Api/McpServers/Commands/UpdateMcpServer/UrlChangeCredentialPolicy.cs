namespace Buteco.Api.McpServers.Commands.UpdateMcpServer;

/// <summary>
/// O que a atualização faz com a credencial salva quando a URL muda com o tipo mantido
/// (change mcp-url-credencial-por-papel, D1 a D3; #324). Quem decide é o endpoint, pelo
/// papel <b>gravado</b> de quem chama (<c>CurrentUser.FindAdminAsync</c>), e não pelo
/// claim do token: um Admin rebaixado perde a capacidade na requisição seguinte. Na
/// dúvida (token sem usuário, usuário inativo), vale <see cref="Require"/>.
/// </summary>
public enum UrlChangeCredentialPolicy
{
    /// <summary>A URL mudada exige credencial nova (a regra da #316).</summary>
    Require,

    /// <summary>A credencial salva é mantida na URL nova (só o Admin gravado).</summary>
    Keep,
}
