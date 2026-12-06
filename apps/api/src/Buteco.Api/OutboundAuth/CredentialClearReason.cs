namespace Buteco.Api.OutboundAuth;

/// <summary>
/// Por que <see cref="OutboundCredentialBinding.Decide"/> limpou (ou manteve) a credencial persistida.
/// O handler usa o motivo só para escolher a mensagem do 400 quando nenhuma
/// credencial nova vem junto (change mcp-edicao-servidor-url, D3 e D6).
/// </summary>
public enum CredentialClearReason
{
    // A credencial foi mantida, ou o tipo resultante é None (não há o que exigir).
    None,

    // O tipo de autenticação mudou (D4 da change mcp-autenticacao-header-customizado).
    TypeChanged,

    // O tipo foi mantido e a URL mudou.
    UrlChanged,

    // O tipo foi mantido, a URL mudou, e a credencial foi mantida porque quem chama é
    // Admin pelo papel gravado (change mcp-url-credencial-por-papel, D1 e D6). Nada foi
    // limpo; o motivo existe para o handler registrar a troca no log.
    UrlChangedKept,
}
