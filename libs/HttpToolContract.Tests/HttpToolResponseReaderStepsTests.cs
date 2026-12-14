using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Buteco.HttpToolContract.Tests;

/// <summary>
/// A leitura da resposta em três passos (change testar-operacao, D3 e D5): decidir sem ler, ler a janela com o limite
/// no stream e compor o texto ao modelo. A execução e o "Testar" compõem pela mesma função; o "Testar" lê também o
/// que a execução não lê (5xx, não-JSON), com o mesmo teto, e descarta o binário no primeiro byte inválido.
/// </summary>
public class HttpToolResponseReaderStepsTests
{
    private static HttpContent Content(byte[] body, string? contentType = "application/json")
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = contentType is null ? null : MediaTypeHeaderValue.Parse(contentType);
        return content;
    }

    private static HttpContent Streaming(Stream stream) => new StreamContent(stream);

    [Theory]
    [InlineData(200, "application/json", HttpToolResponseDecision.Deliverable)]
    [InlineData(422, "application/problem+json", HttpToolResponseDecision.Deliverable)]
    [InlineData(200, "text/html", HttpToolResponseDecision.NotJson)]
    [InlineData(200, null, HttpToolResponseDecision.NotJson)]
    [InlineData(307, "application/json", HttpToolResponseDecision.Redirect)]
    [InlineData(500, "application/json", HttpToolResponseDecision.ServerError)]
    public void Decide_DoesNotNeedTheBody(int status, string? contentType, HttpToolResponseDecision expected) =>
        Assert.Equal(expected, HttpToolResponseReader.Decide(status, contentType is null ? null : MediaTypeHeaderValue.Parse(contentType)));

    // O "Testar" lê o corpo de um 5xx, que a execução não lê, com o mesmo teto e a mesma omissão.
    [Fact]
    public async Task ReadWindow_ReadsAnyBody_WithTheSameLimitAndOmission()
    {
        var body = await HttpToolResponseReader.ReadWindowAsync(Content(Encoding.UTF8.GetBytes("""{"erro":"sentinela-segredo"}""")), 1000, ["sentinela-segredo"], CancellationToken.None);

        Assert.False(body.IsBinary);
        Assert.True(body.Complete);
        Assert.Equal("""{"erro":"[segredo omitido]"}""", body.Text);
        Assert.Equal(28, body.BytesRead);
    }

    [Fact]
    public async Task ReadWindow_OfAnInfiniteBody_StopsAtTheWindow()
    {
        var stream = new EndlessStream((byte)'a');
        var body = await HttpToolResponseReader.ReadWindowAsync(Streaming(stream), 1000, [], CancellationToken.None);

        Assert.False(body.Complete);
        Assert.True(stream.BytesRead < 1000 + 2 * 4096, $"leu {stream.BytesRead} bytes");
        Assert.Equal((new string('a', 1000), true), HttpToolResponseReader.CutToLimit(body, 1000));
    }

    // Binário sem fim: o primeiro byte inválido para a leitura; o resto nunca é lido.
    [Fact]
    public async Task ReadWindow_OfAnEndlessBinaryBody_StopsAtTheFirstInvalidByte()
    {
        var stream = new EndlessStream(0xFF);
        var body = await HttpToolResponseReader.ReadWindowAsync(Streaming(stream), 20000, [], CancellationToken.None);

        Assert.True(body.IsBinary);
        Assert.Null(body.Text);
        Assert.True(stream.BytesRead <= 4096, $"leu {stream.BytesRead} bytes");
    }

    // A composição é a da execução: o mesmo texto que o ReadAsync entrega, para cada linha do V1.
    [Theory]
    [InlineData(200, "application/json", """{"pedido": 1}""")]
    [InlineData(422, "application/problem+json", """{"erro": "campo"}""")]
    [InlineData(200, "text/html", "<p>x</p>")]
    [InlineData(307, "application/json", "{}")]
    [InlineData(500, "application/json", """{"erro": "interno"}""")]
    [InlineData(204, "application/json", "")]
    public async Task Compose_OverAFullRead_IsTheExecutionText(int status, string contentType, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var execution = await HttpToolResponseReader.ReadAsync(
            new HttpResponseMessage((HttpStatusCode)status) { Content = Content(bytes, contentType) }, 1000, [], CancellationToken.None);

        var decision = HttpToolResponseReader.Decide(status, MediaTypeHeaderValue.Parse(contentType));
        var body = await HttpToolResponseReader.ReadWindowAsync(Content(bytes, contentType), 1000, [], CancellationToken.None);
        var test = HttpToolResponseReader.Compose(status, decision, body, 1000);

        Assert.Equal(execution, test);
    }

    [Fact]
    public void Compose_OfABinaryBody_IsNotJson() =>
        Assert.Equal(HttpToolModelText.NotJson(200),
            HttpToolResponseReader.Compose(200, HttpToolResponseDecision.Deliverable, new HttpToolBodyWindow(null, true, false, 3), 1000).Text);

    private sealed class EndlessStream(byte value) : Stream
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
