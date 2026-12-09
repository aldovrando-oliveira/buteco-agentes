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

        if (status is >= 300 and < 400)
        {
            return new(HttpToolResponseOutcome.Redirect, status, HttpToolModelText.Redirect(status));
        }

        if (status is not ((>= 200 and < 300) or (>= 400 and < 500)))
        {
            return new(HttpToolResponseOutcome.ServerError, status, HttpToolModelText.ServerError(status));
        }

        if (!IsJsonInUtf8(response.Content.Headers.ContentType))
        {
            return NotJson(status);
        }

        var forms = RedactionForms(secrets);
        var window = limit + forms.Select(form => form.Length).DefaultIfEmpty(0).Max() + 1;
        var read = await ReadWindowAsync(response.Content, window, cancellationToken);
        if (read is null)
        {
            return NotJson(status);
        }

        var (text, complete) = read.Value;
        foreach (var form in forms)
        {
            text = text.Replace(form, HttpToolModelText.SecretOmitted, StringComparison.Ordinal);
        }

        if (complete && text.Length <= limit)
        {
            return new(HttpToolResponseOutcome.Delivered, status, HttpToolModelText.Delivered(status, text));
        }

        var cut = Math.Min(limit, text.Length);
        if (cut > 0 && char.IsHighSurrogate(text[cut - 1]))
        {
            cut--;
        }

        return new(HttpToolResponseOutcome.DeliveredTruncated, status, HttpToolModelText.DeliveredTruncated(status, text[..cut], limit));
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
    private static async Task<(string Text, bool Complete)?> ReadWindowAsync(HttpContent content, int window, CancellationToken cancellationToken)
    {
        var decoder = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetDecoder();
        var bytes = new byte[BlockBytes];
        var chars = new char[BlockBytes + 4];
        var text = new StringBuilder();
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        try
        {
            while (text.Length < window)
            {
                var count = await stream.ReadAsync(bytes, cancellationToken);
                var flush = count == 0;
                var decoded = decoder.GetChars(bytes, 0, count, chars, 0, flush);
                if (Array.IndexOf(chars, '\0', 0, decoded) >= 0)
                {
                    return null;
                }

                text.Append(chars, 0, decoded);
                if (flush)
                {
                    return (text.ToString(), true);
                }
            }
        }
        catch (DecoderFallbackException)
        {
            return null;
        }

        return (text.ToString(0, window), false);
    }
}
