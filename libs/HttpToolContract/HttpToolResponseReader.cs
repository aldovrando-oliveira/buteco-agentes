using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Buteco.HttpToolContract;

/// <summary>O que aconteceu com a resposta (o resultado do log, D14, para os casos em que houve resposta).</summary>
public enum HttpToolResponseOutcome
{
    Delivered,
    DeliveredTruncated,
    NotJson,
    Redirect,
    ServerError,
}

/// <summary>O texto entregue ao modelo e o que aconteceu, com o status HTTP.</summary>
public sealed record HttpToolResponseText(HttpToolResponseOutcome Outcome, int Status, string Text);

/// <summary>
/// A resposta → o texto ao modelo (change execucao-de-ferramentas, D10, D11 e D12; V1 e R4 da #340). Decide
/// pelo status e pelo <c>Content-Type</c> <b>antes</b> de ler: o que não é entregue não é lido. O que é
/// entregue é lido do stream com um decodificador UTF-8 estrito, até a janela do limite, e nunca por
/// <c>ReadAsStringAsync</c>; os segredos da chamada ecoados pela API saem antes do corte.
/// <para>
/// Limite da omissão: pega o eco literal (e o escapado em JSON), não o segredo em base64, codificado para
/// URL ou em trecho parcial.
/// </para>
/// </summary>
public static class HttpToolResponseReader
{
    private const int BlockBytes = 4096;

    private static readonly JsonSerializerOptions RelaxedJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// A resposta → o texto ao modelo, como a execução a usa: decide antes de ler, e só lê o que entrega (D10 da #345).
    /// É <see cref="Decide"/>, e, só no entregável, <see cref="ReadWindowAsync"/> e <see cref="Compose"/>: o "Testar"
    /// (#346) compõe pela mesma <see cref="Compose"/>, e o texto ao modelo dos dois sai da mesma função.
    /// </summary>
    /// <param name="response">A resposta, lida a partir dos headers (<c>ResponseHeadersRead</c>). Quem chama a descarta.</param>
    /// <param name="limit">O limite efetivo de caracteres (operação, ou Ferramenta).</param>
    /// <param name="secrets">Os segredos da chamada (credencial, access token, valores fixos secretos).</param>
    /// <param name="cancellationToken">O prazo da chamada: o mesmo que cobre a conexão e a espera (D10).</param>
    public static async Task<HttpToolResponseText> ReadAsync(
        HttpResponseMessage response,
        int limit,
        IEnumerable<string> secrets,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var status = (int)response.StatusCode;
        var decision = Decide(status, response.Content.Headers.ContentType);
        if (decision != HttpToolResponseDecision.Deliverable)
        {
            return Compose(status, decision, body: null, limit);
        }

        var read = await ReadWindowAsync(response.Content, limit, secrets, cancellationToken);
        return Compose(status, decision, read, limit);
    }

    /// <summary>
    /// O primeiro passo, sem ler o corpo: entregável (2xx ou 4xx, JSON em UTF-8), ou o desfecho fixo (3xx, erro, não-JSON).
    /// </summary>
    public static HttpToolResponseDecision Decide(int status, MediaTypeHeaderValue? contentType)
    {
        if (status is >= 300 and < 400)
        {
            return HttpToolResponseDecision.Redirect;
        }

        if (status is not ((>= 200 and < 300) or (>= 400 and < 500)))
        {
            return HttpToolResponseDecision.ServerError;
        }

        if (!IsJsonInUtf8(contentType))
        {
            return HttpToolResponseDecision.NotJson;
        }

        return HttpToolResponseDecision.Deliverable;
    }

    /// <summary>
    /// O segundo passo: o corpo lido do stream com o decodificador UTF-8 estrito, em blocos, até a janela
    /// <c>limite + L + 1</c> (L = a maior forma de segredo), e com os segredos omitidos. Para no fim da janela, ou no
    /// primeiro byte inválido em UTF-8 ou <c>\0</c> (binário: nada do corpo volta, e o resto não é lido). Nunca
    /// <c>ReadAsStringAsync</c>. A execução só chama no entregável; o "Testar" chama sempre, com o mesmo teto.
    /// </summary>
    public static async Task<HttpToolBodyWindow> ReadWindowAsync(HttpContent content, int limit, IEnumerable<string> secrets, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        var forms = RedactionForms(secrets);
        var window = limit + forms.Select(form => form.Length).DefaultIfEmpty(0).Max() + 1;
        var (read, bytesRead) = await ReadRawWindowAsync(content, window, cancellationToken);
        if (read is null)
        {
            return new HttpToolBodyWindow(null, IsBinary: true, Complete: false, bytesRead);
        }

        var (text, complete) = read.Value;
        foreach (var form in forms)
        {
            text = text.Replace(form, HttpToolModelText.SecretOmitted, StringComparison.Ordinal);
        }

        return new HttpToolBodyWindow(text, IsBinary: false, complete, bytesRead);
    }

    /// <summary>
    /// O terceiro passo: o desfecho e o texto ao modelo, da decisão e do corpo lido. A mesma função na execução e no
    /// "Testar".
    /// </summary>
    public static HttpToolResponseText Compose(int status, HttpToolResponseDecision decision, HttpToolBodyWindow? body, int limit)
    {
        switch (decision)
        {
            case HttpToolResponseDecision.Redirect:
                return new(HttpToolResponseOutcome.Redirect, status, HttpToolModelText.Redirect(status));
            case HttpToolResponseDecision.ServerError:
                return new(HttpToolResponseOutcome.ServerError, status, HttpToolModelText.ServerError(status));
            case HttpToolResponseDecision.NotJson:
                return NotJson(status);
        }

        if (body is null || body.IsBinary || body.Text is null)
        {
            return NotJson(status);
        }

        var (text, truncated) = CutToLimit(body, limit);
        return truncated
            ? new(HttpToolResponseOutcome.DeliveredTruncated, status, HttpToolModelText.DeliveredTruncated(status, text, limit))
            : new(HttpToolResponseOutcome.Delivered, status, HttpToolModelText.Delivered(status, text));
    }

    /// <summary>
    /// O corpo lido cortado no limite (sem partir um par substituto), e se houve corte: o que o modelo recebe no
    /// entregável e o que o operador vê no "Testar". Binário: nulo.
    /// </summary>
    public static (string Text, bool Truncated) CutToLimit(HttpToolBodyWindow body, int limit)
    {
        ArgumentNullException.ThrowIfNull(body);
        var text = body.Text ?? string.Empty;
        if (body.Complete && text.Length <= limit)
        {
            return (text, false);
        }

        var cut = Math.Min(limit, text.Length);
        if (cut > 0 && char.IsHighSurrogate(text[cut - 1]))
        {
            cut--;
        }

        return (text[..cut], true);
    }

    /// <summary>
    /// <c>application/json</c> ou <c>application/*+json</c>, com charset UTF-8 ou sem charset. Sem
    /// <c>Content-Type</c>, não.
    /// </summary>
    public static bool IsJsonInUtf8(MediaTypeHeaderValue? contentType)
    {
        var mediaType = contentType?.MediaType;
        if (mediaType is null)
        {
            return false;
        }

        var isJson = string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase) ||
            (mediaType.StartsWith("application/", StringComparison.OrdinalIgnoreCase) &&
             mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase) &&
             mediaType.Length > "application/".Length + "+json".Length);
        var charset = contentType!.CharSet?.Trim('"');
        return isJson && (string.IsNullOrEmpty(charset) || string.Equals(charset, "utf-8", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Cada segredo como está e nas formas escapadas em JSON, da mais longa para a mais curta.</summary>
    public static IReadOnlyList<string> RedactionForms(IEnumerable<string> secrets)
    {
        var forms = new HashSet<string>(StringComparer.Ordinal);
        foreach (var secret in secrets.Where(secret => !string.IsNullOrEmpty(secret)))
        {
            forms.Add(secret);
            forms.Add(JsonSerializer.Serialize(secret)[1..^1]);
            forms.Add(JsonSerializer.Serialize(secret, RelaxedJson)[1..^1]);
        }

        return [.. forms.OrderByDescending(form => form.Length).ThenBy(form => form, StringComparer.Ordinal)];
    }

    private static HttpToolResponseText NotJson(int status) => new(HttpToolResponseOutcome.NotJson, status, HttpToolModelText.NotJson(status));

    // Nulo: binário (byte inválido em UTF-8, sequência incompleta no fim, ou \0). complete: o stream acabou
    // dentro da janela.
    private static async Task<((string Text, bool Complete)? Read, long BytesRead)> ReadRawWindowAsync(HttpContent content, int window, CancellationToken cancellationToken)
    {
        var decoder = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetDecoder();
        var bytes = new byte[BlockBytes];
        var chars = new char[BlockBytes + 4];
        var text = new StringBuilder();
        long bytesRead = 0;
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        try
        {
            while (text.Length < window)
            {
                var count = await stream.ReadAsync(bytes, cancellationToken);
                bytesRead += count;
                var flush = count == 0;
                var decoded = decoder.GetChars(bytes, 0, count, chars, 0, flush);
                if (Array.IndexOf(chars, '\0', 0, decoded) >= 0)
                {
                    return (null, bytesRead);
                }

                text.Append(chars, 0, decoded);
                if (flush)
                {
                    return ((text.ToString(), true), bytesRead);
                }
            }
        }
        catch (DecoderFallbackException)
        {
            return (null, bytesRead);
        }

        return ((text.ToString(0, window), false), bytesRead);
    }
}

/// <summary>A decisão sobre a resposta antes de ler o corpo (o primeiro passo).</summary>
public enum HttpToolResponseDecision
{
    Deliverable,
    NotJson,
    Redirect,
    ServerError,
}

/// <summary>
/// O corpo lido no stream, na janela do limite, com os segredos omitidos (o segundo passo). <see cref="Text"/> é nulo no
/// binário. <see cref="Complete"/>: o stream acabou dentro da janela. <see cref="BytesRead"/>: os bytes lidos até parar.
/// </summary>
public sealed record HttpToolBodyWindow(string? Text, bool IsBinary, bool Complete, long BytesRead);
