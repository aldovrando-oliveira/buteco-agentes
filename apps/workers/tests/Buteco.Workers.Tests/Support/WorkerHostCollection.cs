namespace Buteco.Workers.Tests.Support;

/// <summary>
/// Serializa entre si as classes de teste que sobem um <c>IHost</c> completo do
/// worker.
/// </summary>
/// <remarks>
/// Cada uma dessas classes tem <b>containers próprios</b>, por <c>IClassFixture</c>,
/// de uma de duas fixtures: <see cref="WorkerInfrastructureFixture"/> (Postgres e
/// RabbitMQ) nas 5 que usam o broker como broker ou como gatilho de uma classe A ou
/// [MCP] (<c>TaskJobConsumerTests</c>, <c>AgentDelegationConcurrencyTests</c>,
/// <c>ConversationContextLockFailureTests</c>, <c>KnowledgeToolExecutionEndToEndTests</c>,
/// <c>McpToolExecutionEndToEndTests</c>), e <see cref="WorkerPostgresFixture"/> (só
/// Postgres) nas outras 9, desde a change workers-sem-rabbitmq-nao-usado (#353).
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
/// Isto é paliativo, não a correção: a correção é dividir os containers entre
/// essas classes, que é a F5 (#355, servidor Postgres compartilhado). Quatro
/// classes que também sobem host completo estão fora desta coleção; a decisão é a
/// #358, depois da F5.
///
/// <para>
/// <b>RECALIBRAÇÃO DE 06/12/2026, com 14 classes, pela F1 (#353,
/// workers-sem-rabbitmq-nao-usado)</b>, que tirou o RabbitMQ de 9 delas; a F5
/// (#355) recalibra de novo, porque muda a subida do Postgres. Recalibrar é
/// tarefa de quem muda a coleção ou a fixture dela, não descoberta da change
/// seguinte (convenção 22).
/// </para>
/// <para>
/// <b>O critério é a CONTAGEM DE CONTAINERS e a DURAÇÃO</b>, nesta ordem (o
/// <c>uptime</c> não discrimina nesta máquina: na recalibração de 20/09/2026 a
/// suíte fechou em 6m37s e reprovou em 38m07s com load praticamente igual). Antes
/// de rodar, <c>podman ps</c> sem nenhum container de teste; o stack de
/// desenvolvimento compete por memória da VM do Podman (6 GiB, 6 CPUs).
/// </para>
/// <para>
/// <b>Referência de duração:</b> a suíte inteira em <b>177,5–181,9 s</b> (três
/// rodadas, CPU_Speed_Limit 100), com a janela desta coleção em <b>152–155 s</b>,
/// 33 containers (25 Postgres + 8 RabbitMQ). <b>Limite de contenção: ~4,5 min
/// (270 s)</b> para a suíte inteira. É 1,5 vez a referência, a mesma razão do
/// limite anterior (~10 min sobre 6m37s), e fica abaixo dos 297–318 s que a suíte
/// levava antes da F1, com o broker em todas: uma rodada acima disso está mais
/// lenta que o arranjo antigo, e não é medição, é contenção, e se repete.
/// </para>
/// </remarks>
[CollectionDefinition(Name)]
public sealed class WorkerHostCollection
{
    public const string Name = "worker-hosts";
}
