namespace Buteco.Api.HttpTools.Operations;

/// <summary>
/// A junção da URL base da Ferramenta com o path da operação (change operacoes-de-ferramenta, D3). Mora
/// aqui até a #345, que a move para libs/HttpToolContract quando montar a requisição; a prévia passa então
/// a usar a da lib. Até lá há uma junção só.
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
    /// <param name="pathTemplate">O path aceito por <c>HttpToolPathRules</c>, ainda com as variáveis.</param>
    public static string Join(string baseUrl, string pathTemplate)
    {
        var uri = new Uri(baseUrl, UriKind.Absolute);
        var basePath = uri.AbsolutePath.TrimEnd('/');
        return uri.GetLeftPart(UriPartial.Authority) + basePath + pathTemplate + uri.Query;
    }
}
