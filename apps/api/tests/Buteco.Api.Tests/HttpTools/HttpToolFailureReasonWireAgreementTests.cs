using System.Text.Json;
using System.Text.RegularExpressions;
using Buteco.Api.HttpTools.Connectivity;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// Acordo entre o enum <see cref="HttpToolTokenTestFailureReason"/> do apps/api e as duas listas da tela da
/// Ferramenta no apps/frontend (convenção 12; change telas-catalogo-de-ferramentas, D6; pendência da #342): a
/// união <c>HttpToolTokenTestFailureReason</c> de <c>features/http-tools/types/httpTool.ts</c> e as chaves do
/// <c>Record</c> <c>failureExplanations</c> de <c>features/http-tools/components/TokenTestResultAlert.tsx</c>.
///
/// No molde do <see cref="McpFailureReasonWireAgreementTests"/>: lê os arquivos REAIS do frontend (convenção 11)
/// e compara com o TEXTO que a serialização produz. Não lê a lista do servidor MCP: a tela da Ferramenta tem a
/// própria, e o acordo com uma cópia não provaria nada (convenção 25; recusado pelo dono em 06/12/2026). É leitor
/// cruzado do <c>scripts/selecionar-testes.py</c> (acréscimo A6).
/// </summary>
public class HttpToolFailureReasonWireAgreementTests
{
    private const string TypesPath = "apps/frontend/src/features/http-tools/types/httpTool.ts";
    private const string AlertPath = "apps/frontend/src/features/http-tools/components/TokenTestResultAlert.tsx";

    [Fact]
    public void FrontendUnion_HasExactlyTheNamesTheApiWrites()
    {
        // Sem os comentários de linha: um ';' num comentário da união encerraria o tipo cedo.
        var source = WithoutLineComments(File.ReadAllText(Path.Combine(RepositoryRoot(), TypesPath)));
        var union = Regex.Match(source, @"export type HttpToolTokenTestFailureReason\s*=(?<body>[^;]*);");
        Assert.True(union.Success, $"A união HttpToolTokenTestFailureReason não foi encontrada em {TypesPath}.");

        var frontend = Regex.Matches(union.Groups["body"].Value, @"'(?<name>[A-Za-z]+)'")
            .Select(match => match.Groups["name"].Value);

        AssertSameSet(WireNames(), frontend, TypesPath);
    }

    [Fact]
    public void FrontendExplanations_HaveExactlyTheNamesTheApiWrites()
    {
        var source = WithoutLineComments(File.ReadAllText(Path.Combine(RepositoryRoot(), AlertPath)));
        var record = Regex.Match(source, @"failureExplanations:\s*Record<HttpToolTokenTestFailureReason,\s*string>\s*=\s*\{(?<body>.*?)\n\};", RegexOptions.Singleline);
        Assert.True(record.Success, $"O Record failureExplanations não foi encontrado em {AlertPath}.");

        var frontend = Regex.Matches(record.Groups["body"].Value, @"^\s*(?<name>[A-Za-z]+):", RegexOptions.Multiline)
            .Select(match => match.Groups["name"].Value);

        AssertSameSet(WireNames(), frontend, AlertPath);
    }

    private static string WithoutLineComments(string source) =>
        Regex.Replace(source, @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

    // O texto que a API escreve para cada membro, sem as aspas do JSON.
    private static IReadOnlyList<string> WireNames() =>
        Enum.GetValues<HttpToolTokenTestFailureReason>()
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
