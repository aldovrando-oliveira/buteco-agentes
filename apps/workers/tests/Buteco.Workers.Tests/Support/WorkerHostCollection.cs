namespace Buteco.Workers.Tests.Support;

/// <summary>
/// Serializa entre si as classes de teste que sobem um <c>IHost</c> completo do
/// worker.
/// </summary>
/// <remarks>
/// Cada uma dessas classes usa, por <c>IClassFixture</c>, uma de duas fixtures:
/// <see cref="WorkerInfrastructureFixture"/> (banco do template e RabbitMQ próprio)
/// nas 6 que usam o broker como broker ou como gatilho (<c>TaskJobConsumerTests</c>,
/// <c>AgentDelegationConcurrencyTests</c>, <c>ConversationContextLockFailureTests</c>,
/// <c>KnowledgeToolExecutionEndToEndTests</c>, <c>McpToolExecutionEndToEndTests</c>,
/// <c>HttpToolEndToEndTests</c>), e <see cref="WorkerPostgresFixture"/> (só o banco
/// do template) nas outras 12. O RabbitMQ saiu de 9 delas na change
/// workers-sem-rabbitmq-nao-usado (#353); o Postgres de cada classe virou um banco
/// no servidor compartilhado na workers-postgres-compartilhado (#355).
/// Rodando em paralelo, o startup simultâneo desses containers passa do que o
/// Podman desta máquina aguenta e a classe inteira reprova na inicialização da
/// fixture — as falhas saem em bloco, no mesmo instante, e parecem falha de
/// teste em vez de falha de infraestrutura.
///
/// Medido na change dedupe-global-nome-de-tool: em `HEAD` a suíte passava
/// 132/132 em paralelo; acrescentar uma 13ª classe de host
/// (<c>AgentToolNamespaceTests</c>) fez `TaskJobConsumerTests` reprovar em bloco.
/// Serializada, a suíte fecha 168/168. (Medido quando todas subiam Postgres e
/// RabbitMQ.)
///
/// Isto é paliativo, não a correção. A F5 (#355, workers-postgres-compartilhado)
/// dividiu o Postgres: um servidor por processo, com banco próprio por classe. O
/// RabbitMQ continua um contêiner por classe nas usuárias da
/// WorkerInfrastructureFixture. Quatro classes que também sobem host completo
/// estão fora desta coleção; tirar a serialização, ou pôr as quatro nela, é a
/// #358.
///
/// <para>
/// <b>RECALIBRAÇÃO DE 14/12/2026, com 18 classes, pela F5 (#355)</b>, que trocou
/// a subida do Postgres de cada classe por um banco do template no servidor
/// compartilhado. A anterior (06/12/2026, F1, #353) ficou no
/// 02-HISTORICO_E_STATUS.md. Recalibrar é tarefa de quem muda a coleção ou a
/// fixture dela, não descoberta da change seguinte (convenção 22).
/// </para>
/// <para>
/// <b>O critério é a CONTAGEM DE CONTAINERS e a DURAÇÃO</b>, nesta ordem (o
/// <c>uptime</c> não discrimina nesta máquina: na recalibração de 20/09/2026 a
/// suíte fechou em 6m37s e reprovou em 38m07s com load praticamente igual). Antes
/// de rodar, <c>podman ps -a</c> sem nenhum container de teste e a VM sem compose
/// nenhum, nem o de desenvolvimento: ele compete por memória da VM do Podman
/// (6 GiB, 6 CPUs).
/// </para>
/// <para>
/// <b>Referência de duração:</b> a suíte inteira em <b>214,0–225,0 s</b>, mediana
/// 225,0 s (três rodadas comparáveis da série do fechamento da F5, CPU_Speed_Limit
/// 100, Mac), com a janela desta coleção em <b>190,9–200,2 s</b>, e 10 containers
/// por rodada (1 Postgres compartilhado + 9 RabbitMQ). <b>Limite de contenção:
/// ~5,6 min (337 s)</b> para a suíte inteira: 1,5 vez a mediana, a mesma razão das
/// calibrações anteriores. A mesma série mediu o arranjo de antes da F5 (29
/// Postgres + 9 RabbitMQ) em 249,0–261,1 s; uma rodada acima do limite não é
/// medição, é contenção, e se repete.
/// </para>
/// </remarks>
[CollectionDefinition(Name)]
public sealed class WorkerHostCollection
{
    public const string Name = "worker-hosts";
}
