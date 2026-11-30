using System.Globalization;
using System.Text.RegularExpressions;

namespace Buteco.OutboundDestinations.Tests;

// Acordo entre as duas cópias da lista de espaços das pontas (convenção 11; change
// mcp-destino-das-requisicoes, D15): a da lib, que a API usa para comparar, gravar e
// validar a Url, e a do apps/frontend, que a tela usa para avisar. O teste lê o arquivo
// real do frontend.
public class EdgeSpaceListAgreementTests
{
    [Fact]
    public void FrontendList_IsTheSameAsTheLibList()
    {
        var path = Path.Combine(RepositoryRoot(), "apps/frontend/src/features/mcp-servers/utils/urlChanged.ts");
        var source = File.ReadAllText(path);
        var set = Regex.Match(source, @"URL_EDGE_SPACES\s*=\s*new Set<number>\(\[(?<body>[^\]]*)\]\)");
        Assert.True(set.Success, "A lista URL_EDGE_SPACES não foi encontrada em urlChanged.ts.");

        var frontend = Regex.Matches(set.Groups["body"].Value, @"0x([0-9a-fA-F]+)")
            .Select(match => int.Parse(match.Groups[1].Value, NumberStyles.HexNumber))
            .Order()
            .ToList();
        var lib = McpUrlRules.EdgeSpaceCharacters.Select(character => (int)character).Order().ToList();

        Assert.Equal(lib, frontend);
    }

    [Theory]
    [InlineData(0x0085)]
    [InlineData(0xFEFF)]
    public void TheTwoCharactersTheRuntimesDisagreeOn_StayOutOfTheList(int code) =>
        Assert.DoesNotContain((char)code, McpUrlRules.EdgeSpaceCharacters);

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
