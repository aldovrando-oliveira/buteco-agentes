namespace Buteco.Inbox.Tests.Support;

/// <summary>
/// O banco do host real que não usa banco (change inbox-logica-pura-fora-do-conteiner, #386, D1): um endereço que
/// recusa a conexão na hora, sem DNS e sem rede. Não é dublê, porque nenhum dado passa por ele. Um caminho que passasse
/// a ler ou gravar falharia com <c>NpgsqlException</c>, e o caso reprovaria. Os dois serviços de fundo que consultam o
/// banco capturam a falha e esperam o tick seguinte, então o host sobe e responde.
/// </summary>
public static class NoDatabase
{
    public const string ConnectionString = "Host=127.0.0.1;Port=1;Database=sem-banco;Username=sem-banco;Password=sem-banco";
}
