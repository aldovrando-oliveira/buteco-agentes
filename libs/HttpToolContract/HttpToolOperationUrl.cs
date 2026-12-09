namespace Buteco.HttpToolContract;

/// <summary>
/// A junção da URL base da Ferramenta com o path da operação (change operacoes-de-ferramenta, D3). Movida
/// do apps/api para a lib pela #345 (change execucao-de-ferramentas, D6), sem mudança: a prévia do apps/api,
/// a execução no apps/workers e o "Testar" (#346) usam esta, e não há outra.
/// <list type="bullet">
/// <item>da URL base saem o esquema, o host, a porta, o path e a query; o fragmento é descartado (o HTTP
/// não o envia);</item>
/// <item>o path é o da URL base sem as barras finais, seguido do path da operação, que sempre começa com
/// uma barra só: a junção nunca cria <c>//</c>;</item>
/// <item>é concatenação, e NÃO a resolução de referência da RFC 3986 (<c>new Uri(base, path)</c>): ela
/// descartaria o path da base com um path absoluto, e trocaria o último segmento de uma base sem barra
/// final;</item>
/// <item>a query da URL base fica como está, antes dos parâmetros de query da operação (#345).</item>
/// </list>
/// </summary>
public static class HttpToolOperationUrl
{
    /// <param name="baseUrl">A URL base gravada, aceita por <c>McpUrlRules.IsAccepted</c>.</param>
    /// <param name="pathTemplate">O path aceito pelas regras do path, com as variáveis ou já com os valores
    /// codificados (<see cref="HttpToolRequestBuilder"/>).</param>
    public static string Join(string baseUrl, string pathTemplate)
    {
        var uri = new Uri(baseUrl, UriKind.Absolute);
        var basePath = uri.AbsolutePath.TrimEnd('/');
        return uri.GetLeftPart(UriPartial.Authority) + basePath + pathTemplate + uri.Query;
    }
}
