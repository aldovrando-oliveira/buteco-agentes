namespace Buteco.OutboundDestinations.Tests;

public class McpUrlRulesTests
{
    [Theory]
    [InlineData("https://mcp.exemplo.com/mcp", true)]
    [InlineData("http://localhost:3000/mcp", true)]
    [InlineData("https://mcp.exemplo.com:8443/v2/mcp?x=1", true)]
    [InlineData("abc", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("/mcp", false)]
    [InlineData("ftp://mcp.exemplo.com/mcp", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("https://usuario:senha@mcp.exemplo.com/mcp", false)]
    [InlineData("https://usuario@mcp.exemplo.com/mcp", false)]
    public void IsAccepted_OnlyAbsoluteHttpOrHttps_WithoutUserInfo(string? url, bool expected) =>
        Assert.Equal(expected, McpUrlRules.IsAccepted(url));

    // A Url sem os espaços das pontas (D15). Os caracteres entram pelo código, porque o
    // editor não preserva os invisíveis.
    [Theory]
    [InlineData(0x0020, 0x0020, "https://mcp.exemplo.com/mcp")]
    [InlineData(0x00A0, 0x3000, "https://mcp.exemplo.com/mcp")]
    [InlineData(0x2028, 0x205F, "https://mcp.exemplo.com/mcp")]
    [InlineData(0x000B, 0x000C, "https://mcp.exemplo.com/mcp")]
    public void TrimEdges_RemovesTheListFromBothEnds(int start, int end, string expected) =>
        Assert.Equal(expected, McpUrlRules.TrimEdges($"{(char)start}{(char)start}https://mcp.exemplo.com/mcp{(char)end}"));

    // U+FEFF e U+0085 não estão na lista: não saem das pontas. No início, a Uri recusa;
    // no fim, a Uri aceita, e o formato passa.
    [Theory]
    [InlineData(0xFEFF, true, false)]
    [InlineData(0xFEFF, false, true)]
    [InlineData(0x0085, true, false)]
    [InlineData(0x0085, false, true)]
    public void CharactersOutOfTheList_StayInTheUrl_AndTheFormatDependsOnThePosition(int code, bool atStart, bool accepted)
    {
        var url = atStart ? $"{(char)code}https://mcp.exemplo.com/mcp" : $"https://mcp.exemplo.com/mcp{(char)code}";

        Assert.Equal(url, McpUrlRules.TrimEdges(url));
        Assert.Equal(accepted, McpUrlRules.IsAccepted(McpUrlRules.TrimEdges(url)));
    }

    [Fact]
    public void TrimEdges_OfNull_IsEmpty_AndNotAccepted() =>
        Assert.False(McpUrlRules.IsAccepted(McpUrlRules.TrimEdges(null)));
}
