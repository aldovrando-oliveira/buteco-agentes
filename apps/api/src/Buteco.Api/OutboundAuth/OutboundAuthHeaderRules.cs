namespace Buteco.Api.OutboundAuth;

/// <summary>
/// Regras de entrada do tipo de autenticação, do nome do header customizado e
/// do valor do token (change mcp-autenticacao-header-customizado, D3 e D9).
/// Nenhuma mensagem daqui recebe o valor da credencial: o vazamento que estas
/// regras existem para fechar é justamente o de um segredo dentro de uma
/// mensagem (design.md, V2 e V3).
/// </summary>
public static class OutboundAuthHeaderRules
{
    // Prefixo, e não lista: o ModelContextProtocol.Core 2.0.0 já usa uma família
    // ABERTA de headers próprios (Mcp-Session-Id, MCP-Protocol-Version,
    // Mcp-Method, Mcp-Name e Mcp-Param-*, McpHttpHeaders decompilado), e uma
    // versão nova pode acrescentar membros que uma lista nossa não acompanharia.
    // Medido (V2): um header customizado com esses nomes é ACEITO pelo SDK e
    // acrescentado ao valor que ele mesmo envia, corrompendo o protocolo.
    private const string McpReservedPrefix = "Mcp-";

    // Headers que o SDK aceita mas que colidem com o protocolo ou com o HTTP:
    // - Accept: medido, o valor é acrescentado ao Accept do SDK (V2);
    // - Last-Event-ID: escrito pelo SDK no GET de retomada (decompilado);
    // - Host: medido, substitui o destino lógico da requisição (V2);
    // - os de conexão: por RFC 9110 §7.6.1, NÃO medidos um a um. São do salto,
    //   não da origem, então um segredo neles não chega ao servidor como
    //   credencial.
    private static readonly HashSet<string> ReservedHeaderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Accept",
        "Last-Event-ID",
        "Host",
        "Connection",
        "Keep-Alive",
        "Proxy-Connection",
        "Transfer-Encoding",
        "TE",
        "Trailer",
        "Upgrade",
        "Expect",
    };

    /// <summary>
    /// Aceita só o NOME de um membro definido, sem diferenciar caixa (D9).
    /// <c>Enum.TryParse</c> aceitava <c>"2"</c>, <c>"99"</c> e
    /// <c>"None,BearerToken"</c> (medido, V7), e com o membro novo <c>"2"</c>
    /// passaria a ser <c>CustomHeader</c> em silêncio.
    /// </summary>
    public static bool TryParseAuthType(string? raw, out OutboundAuthType authType)
    {
        authType = OutboundAuthType.None;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        var name = Enum.GetNames<OutboundAuthType>()
            .FirstOrDefault(member => string.Equals(member, raw, StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            return false;
        }

        authType = Enum.Parse<OutboundAuthType>(name);
        return true;
    }

    // Gerada dos membros, não escrita à mão: a mensagem fixa anterior
    // ("Valores aceitos: None, BearerToken.") teria envelhecido com o membro novo.
    public static string InvalidAuthTypeMessage =>
        $"O tipo de autenticação informado é inválido. Valores aceitos: {string.Join(", ", Enum.GetNames<OutboundAuthType>())}.";

    /// <summary>
    /// As três regras do nome do header, na ordem do D3. Devolve a mensagem de
    /// erro, ou nulo quando o nome é aceito. <c>Authorization</c> é aceito de
    /// propósito: o tipo envia o valor cru, e há esquemas reais que não são
    /// <c>Bearer</c> (<c>Token …</c>, <c>ApiKey …</c>).
    /// <para>
    /// <paramref name="reserveMcpPrefix"/> (change catalogo-de-ferramentas, D7): o prefixo <c>Mcp-</c> é
    /// reservado só onde o SDK MCP escreve os headers dele, no servidor MCP. O pedido da Ferramenta não
    /// passa pelo SDK, e a mensagem "são do protocolo MCP" seria falsa num erro dela. O resto da lista
    /// reservada vale para os dois, o <c>Host</c> principalmente: ele troca o destino lógico do pedido.
    /// </para>
    /// </summary>
    public static string? ValidateHeaderName(string? name, bool reserveMcpPrefix)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "O nome do header é obrigatório para o tipo de autenticação CustomHeader.";
        }

        if (ValidateHeaderNameFormat(name) is { } formatProblem)
        {
            return formatProblem;
        }

        // Regra 3 — reservados do protocolo MCP e do HTTP.
        if (reserveMcpPrefix && name.StartsWith(McpReservedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return "Headers com prefixo Mcp- são do protocolo MCP e não podem levar a credencial.";
        }

        if (IsReservedHeaderName(name))
        {
            return $"O header {name} é controlado pelo protocolo e não pode levar a credencial.";
        }

        return null;
    }

    /// <summary>
    /// As regras 1 e 2 do nome do header, isoladas para o parâmetro de header da operação da Ferramenta
    /// (change operacoes-de-ferramenta, D5), com as mesmas mensagens. Devolve a mensagem, ou nulo quando a
    /// forma é aceita. Recebe um nome não vazio.
    /// </summary>
    public static string? ValidateHeaderNameFormat(string name)
    {
        // Regra 1 — token HTTP (RFC 9110 §5.6.2): só tchar, ao menos um.
        if (!name.All(IsTokenChar))
        {
            return "O nome do header só pode ter letras, números e os caracteres ! # $ % & ' * + - . ^ _ ` | ~ (sem espaço nem dois-pontos).";
        }

        // Regra 2 — o critério do próprio .NET.
        if (!IsAcceptedAsRequestHeader(name))
        {
            return $"O header {name} não pode ser usado em uma requisição (é um header de conteúdo ou de controle do .NET).";
        }

        return null;
    }

    /// <summary>
    /// A lista reservada da regra 3 (sem o prefixo <c>Mcp-</c>), sem diferenciar caixa. Exposta para o
    /// parâmetro de header da operação, que a usa com mensagem própria (change operacoes-de-ferramenta, D5).
    /// </summary>
    public static bool IsReservedHeaderName(string name) => ReservedHeaderNames.Contains(name);

    /// <summary>
    /// Os nomes reservados para a credencial, para o teste de acordo com a lista dos parâmetros de header da
    /// lib (change execucao-de-ferramentas, D6): a lista da lib precisa contê-los.
    /// </summary>
    public static IReadOnlyCollection<string> ReservedNames => ReservedHeaderNames;

    /// <summary>
    /// Regra 2 isolada: é EXATAMENTE a chamada que o SDK faz em
    /// <c>StreamableHttpClientSessionTransport.CopyAdditionalHeaders</c>
    /// (decompilado, V2), só que com um valor fictício. Quando ela devolve
    /// <c>false</c>, o SDK lança <c>InvalidOperationException</c> com o VALOR do
    /// header na mensagem — medido com <c>Content-Type</c> e com um nome com
    /// espaço. Usada também por <c>McpConnectionTester</c> antes de montar o
    /// transporte a partir de uma linha salva (D3).
    /// </summary>
    public static bool IsAcceptedAsRequestHeader(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        using var probe = new HttpRequestMessage();
        return probe.Headers.TryAddWithoutValidation(name, "x");
    }

    /// <summary>
    /// Valor do token do tipo CustomHeader: só ASCII visível ou espaço
    /// (0x20–0x7E), sem espaço nas pontas. Medido com SocketsHttpHandler real
    /// (V4): CR/LF no valor é escrito cru e INJETA um header na requisição, e
    /// \n e \0 também saem crus; não ASCII falha só no envio. A mensagem nunca
    /// cita o valor.
    /// </summary>
    public static string? ValidateTokenValue(string value)
    {
        if (value.Length == 0)
        {
            return null;
        }

        if (!HasOnlyHeaderSafeCharacters(value))
        {
            return "A credencial só pode ter caracteres ASCII visíveis ou espaço, sem quebra de linha nem caractere de controle.";
        }

        if (value[0] == ' ' || value[^1] == ' ')
        {
            return "A credencial não pode começar nem terminar com espaço.";
        }

        return null;
    }

    /// <summary>
    /// O conjunto de caracteres de uma credencial que vai num header: só ASCII visível ou
    /// espaço (<c>0x20</c>–<c>0x7E</c>). É a parte de <see cref="ValidateTokenValue"/> que
    /// fecha a injeção de header (#167): fora dela, o CR/LF sai cru pelo
    /// <c>TryAddWithoutValidation</c> do SDK. Isolada porque a reconferência da credencial
    /// SALVA usa só ela (change mcp-credencial-valor-validado, D2): o espaço nas pontas não
    /// injeta nada, e recusá-lo numa linha salva derrubaria um servidor que funciona.
    /// Cópia em apps/workers (McpToolSetResolver), pelo isolamento entre apps.
    /// </summary>
    public static bool HasOnlyHeaderSafeCharacters(string value) =>
        !value.Any(character => character is < ' ' or > '~');

    private static bool IsTokenChar(char character) =>
        character is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z') or (>= '0' and <= '9')
            or '!' or '#' or '$' or '%' or '&' or '\'' or '*' or '+' or '-' or '.' or '^' or '_' or '`' or '|' or '~';
}
