namespace Buteco.Api.OutboundAuth;

/// <summary>
/// As frases de falha de rede de uma conexão de saída, sem citar o cadastro (change
/// catalogo-de-ferramentas, D5). Eram constantes de <c>McpFailureClassification</c>, que continua
/// expondo as mesmas frases (as três primeiras pelos mesmos nomes); o cliente de token as usa daqui,
/// para a pasta não depender do domínio MCP.
/// </summary>
public static class OutboundNetworkMessages
{
    public const string NameResolution = "O nome do servidor não foi encontrado (DNS).";
    public const string Connection = "A conexão com o servidor não foi estabelecida.";
    public const string SecureConnection = "A conexão segura (TLS) com o servidor falhou.";

    /// <summary>A de "outro erro" sem citar o tipo de servidor.</summary>
    public const string OtherNetwork = "Não foi possível conectar ao servidor.";
}
