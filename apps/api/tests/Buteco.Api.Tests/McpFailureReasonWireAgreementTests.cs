using System.Text.Json;
using System.Text.RegularExpressions;
using Buteco.Api.McpServers.Connectivity;

namespace Buteco.Api.Tests;

/// <summary>
/// Acordo entre o enum <see cref="McpConnectionTestFailureReason"/> do apps/api e as duas listas
/// do apps/frontend que o leem (convenção 12; change mcp-credencial-valor-validado, D12): a
/// união <c>McpConnectionTestFailureReason</c> de <c>types/mcpServer.ts</c> e as chaves do
/// <c>Record</c> <c>failureExplanations</c> de <c>components/ConnectionTestResultAlert.tsx</c>.
///
/// Antes desta change não havia acordo: a união era uma cópia à mão, e um motivo acrescentado só
/// aqui caía no texto neutro da tela sem nenhum teste perceber. O teste lê os arquivos REAIS do
/// frontend, como o <c>EdgeSpaceListAgreementTests</c> de libs/OutboundDestinations.Tests, e
/// compara com o TEXTO que a serialização produz, nunca com <c>ToString()</c>: o que vai para o
/// fio é o que o conversor escreve. O apps/api não configura opções JSON próprias
/// (<c>Program.cs</c>), então as respostas usam o padrão da Minimal API,
/// <see cref="JsonSerializerOptions.Web"/>; os nomes saem do conversor no atributo do enum.
/// </summary>
public class McpFailureReasonWireAgreementTests
{
    private const string TypesPath = "apps/frontend/src/features/mcp-servers/types/mcpServer.ts";
    private const string AlertPath = "apps/frontend/src/features/mcp-servers/components/ConnectionTestResultAlert.tsx";

    [Fact]
    public void FrontendUnion_HasExactlyTheNamesTheApiWrites()
    {
        // Sem os comentários de linha antes de casar: um ';' dentro de um comentário da união
        // encerraria o tipo cedo e esconderia os membros seguintes (medido nesta change).
        var source = WithoutLineComments(File.ReadAllText(Path.Combine(RepositoryRoot(), TypesPath)));
        var union = Regex.Match(source, @"export type McpConnectionTestFailureReason\s*=(?<body>[^;]*);");
        Assert.True(union.Success, $"A união McpConnectionTestFailureReason não foi encontrada em {TypesPath}.");

        var frontend = Regex.Matches(union.Groups["body"].Value, @"'(?<name>[A-Za-z]+)'")
            .Select(match => match.Groups["name"].Value);

        AssertSameSet(WireNames(), frontend, TypesPath);
    }

    [Fact]
    public void FrontendExplanations_HaveExactlyTheNamesTheApiWrites()
    {
        var source = WithoutLineComments(File.ReadAllText(Path.Combine(RepositoryRoot(), AlertPath)));
        var record = Regex.Match(source, @"failureExplanations:\s*Record<McpConnectionTestFailureReason,\s*string>\s*=\s*\{(?<body>.*?)\n\};", RegexOptions.Singleline);
        Assert.True(record.Success, $"O Record failureExplanations não foi encontrado em {AlertPath}.");

        var frontend = Regex.Matches(record.Groups["body"].Value, @"^\s*(?<name>[A-Za-z]+):", RegexOptions.Multiline)
            .Select(match => match.Groups["name"].Value);

        AssertSameSet(WireNames(), frontend, AlertPath);
    }

    private static string WithoutLineComments(string source) =>
        Regex.Replace(source, @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

    // O texto que a API escreve para cada membro, sem as aspas do JSON.
    private static IReadOnlyList<string> WireNames() =>
        Enum.GetValues<McpConnectionTestFailureReason>()
            .Select(reason => JsonSerializer.Serialize(reason, JsonSerializerOptions.Web))
            .Select(json => JsonDocument.Parse(json).RootElement.GetString()!)
            .ToList();

    private static void AssertSameSet(IEnumerable<string> api, IEnumerable<string> frontend, string file)
    {
        var apiSet = api.ToHashSet(StringComparer.Ordinal);
        var frontendSet = frontend.ToHashSet(StringComparer.Ordinal);
        var missing = apiSet.Except(frontendSet).Order().ToList();
        var extra = frontendSet.Except(apiSet).Order().ToList();
        Assert.True(missing.Count == 0 && extra.Count == 0,
            $"{file} diverge da API. Ausentes no frontend: [{string.Join(", ", missing)}]. Sobrando no frontend: [{string.Join(", ", extra)}].");
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }
}
