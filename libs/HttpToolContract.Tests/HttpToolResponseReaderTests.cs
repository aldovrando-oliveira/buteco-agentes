using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Buteco.HttpToolContract.Tests;

/// <summary>
/// A resposta → o texto ao modelo (change execucao-de-ferramentas, D10, D11 e D12): um caso por linha da tabela
/// do D11, com o texto exato; o corte no stream, sem ler o resto; o binário; e a omissão de segredo.
/// </summary>
public class HttpToolResponseReaderTests
{
    private static HttpResponseMessage Response(int status, string? contentType, byte[] body) =>
        new((HttpStatusCode)status)
        {
            Content = WithType(new ByteArrayContent(body), contentType),
        };

    private static HttpResponseMessage Response(int status, string? contentType, string body) =>
        Response(status, contentType, Encoding.UTF8.GetBytes(body));

    private static HttpContent WithType(HttpContent content, string? contentType)
    {
        content.Headers.ContentType = contentType is null ? null : MediaTypeHeaderValue.Parse(contentType);
        return content;
    }

    private static Task<HttpToolResponseText> Read(HttpResponseMessage response, int limit = 1000, params string[] secrets) =>
        HttpToolResponseReader.ReadAsync(response, limit, secrets, CancellationToken.None);

    [Theory]
    [InlineData(200, "application/json")]
    [InlineData(201, "application/json; charset=utf-8")]
    [InlineData(200, "application/json; charset=UTF-8")]
    [InlineData(200, "application/vnd.api+json")]
    [InlineData(422, "application/problem+json")]
    [InlineData(404, "application/json")]
    public async Task JsonIn2xxOr4xx_IsDelivered(int status, string contentType)
    {
        var result = await Read(Response(status, contentType, """{"pedido": 1}"""));

        Assert.Equal(HttpToolResponseOutcome.Delivered, result.Outcome);
        Assert.Equal($"HTTP {status}\n{{\"pedido\": 1}}", result.Text);
    }

    [Fact]
    public async Task EmptyJsonBody_IsJustTheStatus() =>
        Assert.Equal("HTTP 204", (await Read(Response(204, "application/json", ""))).Text);

    [Theory]
    [InlineData(200, "text/html")]
    [InlineData(404, "text/plain")]
    [InlineData(200, null)]
    [InlineData(200, "application/json; charset=iso-8859-1")]
    [InlineData(200, "application/jsonx")]
    [InlineData(200, "application/+json")]
    public async Task NotJson_IsTheFixedText_AndTheBodyIsNotRead(int status, string? contentType)
    {
        var response = new HttpResponseMessage((HttpStatusCode)status) { Content = WithType(new StreamContent(new ThrowingStream()), contentType) };

        var result = await Read(response);

        Assert.Equal(HttpToolResponseOutcome.NotJson, result.Outcome);
        Assert.Equal($"HTTP {status}. A resposta não é JSON em UTF-8 e não foi entregue.", result.Text);
    }

    [Theory]
    [InlineData(301)]
    [InlineData(307)]
    public async Task Redirect_IsTheFixedText(int status)
    {
        var response = new HttpResponseMessage((HttpStatusCode)status) { Content = WithType(new StreamContent(new ThrowingStream()), "application/json") };

        var result = await Read(response);

        Assert.Equal(HttpToolResponseOutcome.Redirect, result.Outcome);
        Assert.Equal($"HTTP {status}. A API respondeu com redirecionamento, que não é seguido; a resposta não foi entregue.", result.Text);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(503)]
    [InlineData(102)]
    public async Task ServerErrorOrOther_IsTheFixedText_WithoutTheBody(int status)
    {
        var response = new HttpResponseMessage((HttpStatusCode)status) { Content = WithType(new StreamContent(new ThrowingStream()), "application/json") };

        var result = await Read(response);

        Assert.Equal(HttpToolResponseOutcome.ServerError, result.Outcome);
        Assert.Equal($"HTTP {status}. A API respondeu com erro; a resposta não foi entregue.", result.Text);
    }

    [Fact]
    public void FixedTexts_AreTheTableOfD11()
    {
        Assert.Equal("A chamada não foi feita: o destino da API não é permitido.", HttpToolModelText.DestinationBlocked);
        Assert.Equal("A chamada não foi concluída: não foi possível autenticar na API.", HttpToolModelText.AuthenticationFailed);
        Assert.Equal("A chamada não foi concluída: falha de rede ao falar com a API.", HttpToolModelText.NetworkFailure);
        Assert.Equal("A chamada não foi concluída: a API não respondeu em 2 segundos.", HttpToolModelText.Timeout(2));
        Assert.Equal("A chamada não foi concluída: a API não respondeu em 1 segundo.", HttpToolModelText.Timeout(1));
    }

    [Fact]
    public async Task InfiniteBody_IsCutAtTheLimit_WithoutReadingTheRest()
    {
        var stream = new InfiniteStream((byte)'a');
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = WithType(new StreamContent(stream), "application/json") };

        var result = await Read(response, limit: 1000);

        Assert.Equal(HttpToolResponseOutcome.DeliveredTruncated, result.Outcome);
        Assert.Equal("HTTP 200\n" + new string('a', 1000) + "\n[resposta cortada em 1000 caracteres]", result.Text);
        Assert.True(stream.BytesRead < 1000 + 2 * 81920, $"leu {stream.BytesRead} bytes");
    }

    [Fact]
    public async Task BodyExactlyAtTheLimit_IsNotCut() =>
        Assert.Equal(HttpToolResponseOutcome.Delivered, (await Read(Response(200, "application/json", new string('a', 1000)), limit: 1000)).Outcome);

    [Fact]
    public async Task InvalidUtf8_IsBinary_AndNothingIsDelivered()
    {
        var result = await Read(Response(200, "application/json", [(byte)'{', 0xC3, 0x28, (byte)'}']));

        Assert.Equal("HTTP 200. A resposta não é JSON em UTF-8 e não foi entregue.", result.Text);
    }

    [Fact]
    public async Task NulCharacter_IsBinary() =>
        Assert.Equal(HttpToolResponseOutcome.NotJson, (await Read(Response(200, "application/json", "{\"a\":\"\0\"}"))).Outcome);

    [Fact]
    public async Task IncompleteSequenceAtTheEnd_IsBinary() =>
        Assert.Equal(HttpToolResponseOutcome.NotJson, (await Read(Response(200, "application/json", [(byte)'"', 0xE2, 0x82]))).Outcome);

    [Fact]
    public async Task MultibyteCharacterAcrossBlocks_IsRead()
    {
        var body = new string('a', 4095) + "ã" + "fim";
        Assert.Equal("HTTP 200\n" + body, (await Read(Response(200, "application/json", body), limit: 20000)).Text);
    }

    [Fact]
    public async Task EchoedSecret_IsOmitted_RawAndJsonEscaped()
    {
        const string secret = "sentinela\"cred+<x>";
        var body = $$"""{"raw":"{{secret}}","esc":{{System.Text.Json.JsonSerializer.Serialize(secret)}},"h":"Bearer sentinela-token"}""";

        var result = await Read(Response(200, "application/json", body), 1000, secret, "sentinela-token");

        Assert.DoesNotContain("sentinela", result.Text, StringComparison.Ordinal);
        Assert.Contains("[segredo omitido]", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SecretAtTheCutBoundary_NeverLeavesHalfOfIt()
    {
        const string secret = "sentinela-segredo";
        var body = new string('a', 995) + secret + new string('b', 100);

        var result = await Read(Response(200, "application/json", body), 1000, secret);

        Assert.DoesNotContain("senti", result.Text, StringComparison.Ordinal);
        Assert.StartsWith("HTTP 200\n" + new string('a', 995) + "[segr", result.Text, StringComparison.Ordinal);
    }

    private sealed class ThrowingStream : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new InvalidOperationException("O corpo não podia ser lido.");
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class InfiniteStream(byte value) : Stream
    {
        public long BytesRead { get; private set; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => BytesRead; set => throw new NotSupportedException(); }
        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            Array.Fill(buffer, value, offset, count);
            BytesRead += count;
            return count;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
