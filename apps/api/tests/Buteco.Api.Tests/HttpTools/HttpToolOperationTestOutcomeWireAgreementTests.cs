using System.Text.Json;
using System.Text.RegularExpressions;
using Buteco.Api.HttpTools.Testing;

namespace Buteco.Api.Tests.HttpTools;

/// <summary>
/// Acordo entre o enum <see cref="HttpToolOperationTestOutcome"/> do apps/api e as duas listas do "Testar" da
/// operação no apps/frontend (convenções 11 e 12; change telas-da-operacao, D10): a união
/// <c>HttpToolOperationTestOutcome</c> de <c>features/http-tools/types/httpToolOperation.ts</c> e as chaves do
/// <c>Record</c> <c>outcomeTexts</c> de <c>features/http-tools/components/OperationTestResult.tsx</c>.
///
/// No molde do <see cref="HttpToolFailureReasonWireAgreementTests"/>: lê os arquivos REAIS do frontend e compara com
/// o TEXTO que a serialização produz. É leitor cruzado do <c>scripts/selecionar-testes.py</c> (acréscimo A7).
/// </summary>
public class HttpToolOperationTestOutcomeWireAgreementTests
{
    private const string TypesPath = "apps/frontend/src/features/http-tools/types/httpToolOperation.ts";
    private const string ResultPath = "apps/frontend/src/features/http-tools/components/OperationTestResult.tsx";

    [Fact]
    public void FrontendUnion_HasExactlyTheNamesTheApiWrites()
    {
        // Sem os comentários de linha: um ';' num comentário da união encerraria o tipo cedo.
        var source = WithoutLineComments(File.ReadAllText(Path.Combine(RepositoryRoot(), TypesPath)));
        var union = Regex.Match(source, @"export type HttpToolOperationTestOutcome\s*=(?<body>[^;]*);");
        Assert.True(union.Success, $"A união HttpToolOperationTestOutcome não foi encontrada em {TypesPath}.");

        var frontend = Regex.Matches(union.Groups["body"].Value, @"'(?<name>[A-Za-z]+)'")
            .Select(match => match.Groups["name"].Value);

        AssertSameSet(WireNames(), frontend, TypesPath);
    }

    [Fact]
    public void FrontendOutcomeTexts_HaveExactlyTheNamesTheApiWrites()
    {
        var source = WithoutLineComments(File.ReadAllText(Path.Combine(RepositoryRoot(), ResultPath)));
        var record = Regex.Match(source, @"outcomeTexts:\s*Record<HttpToolOperationTestOutcome,[^>]*>\s*=\s*\{(?<body>.*?)\n\};", RegexOptions.Singleline);
        Assert.True(record.Success, $"O Record outcomeTexts não foi encontrado em {ResultPath}.");

        // Só as chaves do primeiro nível (dois espaços), e não o title, o note e o ok de cada uma.
        var frontend = Regex.Matches(record.Groups["body"].Value, @"^  (?<name>[A-Za-z]+):", RegexOptions.Multiline)
            .Select(match => match.Groups["name"].Value);

        AssertSameSet(WireNames(), frontend, ResultPath);
    }

    private static string WithoutLineComments(string source) =>
        Regex.Replace(source, @"^\s*//.*$", string.Empty, RegexOptions.Multiline);

    // O texto que a API escreve para cada membro, sem as aspas do JSON.
    private static IReadOnlyList<string> WireNames() =>
        Enum.GetValues<HttpToolOperationTestOutcome>()
            .Select(outcome => JsonSerializer.Serialize(outcome, JsonSerializerOptions.Web))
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
