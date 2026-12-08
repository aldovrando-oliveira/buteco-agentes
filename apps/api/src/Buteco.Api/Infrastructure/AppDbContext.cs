using System.Text.Json;
using Buteco.Api.A2A;
using Buteco.Api.AgentDelegations.Entities;
using Buteco.Api.AgentHttpToolBindings;
using Buteco.Api.AgentHttpToolBindings.Entities;
using Buteco.Api.AgentKnowledgeBindings.Entities;
using Buteco.Api.AgentMcpBindings.Entities;
using Buteco.Api.Agents.Entities;
using Buteco.Api.EmbeddingMetrics.Entities;
using Buteco.Api.ExecutionMetrics.Entities;
using Buteco.Api.Identity.Keys;
using Buteco.Api.Knowledge.Indexing;
using Buteco.Api.KnowledgeBases.Entities;
using Buteco.Api.KnowledgeDocuments.Entities;
using Buteco.Api.KnowledgeFragments.Entities;
using Buteco.Api.HttpTools.Commands;
using Buteco.Api.HttpTools.Entities;
using Buteco.Api.McpServers.Entities;
using Buteco.Api.Providers.Entities;
using Buteco.Api.RejectionMetrics.Entities;
using Buteco.Api.ExternalApplications;
using Buteco.Api.Users;
using Buteco.Api.Users.AccessLinks;
using Buteco.Api.Users.Federated;
using Buteco.Api.Users.Login;
using Buteco.Api.Users.TwoFactor;
using Buteco.Api.OutboundAuth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using OpenIddict.EntityFrameworkCore.Models;

namespace Buteco.Api.Infrastructure;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>A chave primária de <c>llm_enabled_models</c> (D6: a violação dela é a corrida de dois POST).</summary>
    public const string EnabledLlmModelsPrimaryKeyName = "PK_llm_enabled_models";

    public DbSet<Agent> Agents => Set<Agent>();

    public DbSet<A2ATaskRecord> A2ATasks => Set<A2ATaskRecord>();

    public DbSet<McpServer> McpServers => Set<McpServer>();

    public DbSet<HttpTool> HttpTools => Set<HttpTool>();

    public DbSet<HttpToolOperation> HttpToolOperations => Set<HttpToolOperation>();

    public DbSet<AgentMcpServer> AgentMcpServers => Set<AgentMcpServer>();

    public DbSet<AgentDelegation> AgentDelegations => Set<AgentDelegation>();

    public DbSet<KnowledgeBase> KnowledgeBases => Set<KnowledgeBase>();

    public DbSet<KnowledgeDocument> KnowledgeDocuments => Set<KnowledgeDocument>();

    public DbSet<KnowledgeDocumentEvent> KnowledgeDocumentEvents => Set<KnowledgeDocumentEvent>();

    public DbSet<KnowledgeIndexingRequest> KnowledgeIndexingRequests => Set<KnowledgeIndexingRequest>();

    public DbSet<AgentKnowledgeBase> AgentKnowledgeBases => Set<AgentKnowledgeBase>();

    public DbSet<AgentHttpToolOperation> AgentHttpToolOperations => Set<AgentHttpToolOperation>();

    public DbSet<KnowledgeFragment> KnowledgeFragments => Set<KnowledgeFragment>();

    public DbSet<TaskExecution> TaskExecutions => Set<TaskExecution>();

    public DbSet<ProviderCall> ProviderCalls => Set<ProviderCall>();

    public DbSet<DelegationOutcome> DelegationOutcomes => Set<DelegationOutcome>();

    public DbSet<KnowledgeIndexingAttempt> KnowledgeIndexingAttempts => Set<KnowledgeIndexingAttempt>();

    public DbSet<EmbeddingCall> EmbeddingCalls => Set<EmbeddingCall>();

    public DbSet<TaskRejection> TaskRejections => Set<TaskRejection>();

    public DbSet<IdentityKey> IdentityKeys => Set<IdentityKey>();

    public DbSet<User> Users => Set<User>();

    public DbSet<LoginThrottle> LoginThrottles => Set<LoginThrottle>();

    public DbSet<UserRecoveryCode> UserRecoveryCodes => Set<UserRecoveryCode>();

    public DbSet<ExternalApplication> ExternalApplications => Set<ExternalApplication>();

    public DbSet<ExternalApplicationSecret> ExternalApplicationSecrets => Set<ExternalApplicationSecret>();

    public DbSet<ExternalApplicationAgent> ExternalApplicationAgents => Set<ExternalApplicationAgent>();

    public DbSet<UserFederatedIdentity> UserFederatedIdentities => Set<UserFederatedIdentity>();

    public DbSet<EnabledLlmModel> EnabledLlmModels => Set<EnabledLlmModel>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // A extensão nasce na migração de apps/api porque é apps/api quem
        // aplica migração a banco real — o migrator do compose só empacota
        // bundles de apps/api e apps/inbox (design.md, D10). apps/api NÃO
        // escreve em knowledge_fragments; quem escreve é apps/workers.
        //
        // Restrição de deploy a declarar, não a assumir: `vector` não é uma
        // extensão `trusted` (verificado: trusted = f, superuser = t), então
        // CREATE EXTENSION exige superusuário. Funciona hoje porque o migrator
        // conecta como ${POSTGRES_USER}, o superusuário de bootstrap do compose.
        if (Database.IsNpgsql())
        {
            modelBuilder.HasPostgresExtension("vector");
        }

        modelBuilder.Entity<Agent>(entity =>
        {
            entity.ToTable("agents");
            entity.HasKey(agent => agent.Id);
            entity.Property(agent => agent.Name).IsRequired();
            entity.Property(agent => agent.Instructions).IsRequired();
            entity.Property(agent => agent.IsActive).IsRequired().HasDefaultValue(true);
            entity.Property(agent => agent.Provider).IsRequired(false);
            entity.Property(agent => agent.Model).IsRequired(false);
            entity.Property(agent => agent.Description).IsRequired(false);
            entity.Property(agent => agent.CreatedAt).IsRequired();
            entity.Property(agent => agent.UpdatedAt).IsRequired();

            // Coluna jsonb (Decision 1 do design.md da change
            // backend-agente-description-skills) — mesmo padrão de
            // AgentMcpServer.AllowedTools: sem tabela filha, Skill não é um
            // catálogo relacional persistido em lugar nenhum. ValueComparer
            // explícito porque IReadOnlyList<Skill> não tem igualdade
            // estrutural por padrão no change tracking do EF Core (apesar de
            // Skill em si, como record, ter igualdade estrutural elemento a
            // elemento).
            var skillsProperty = entity.Property(agent => agent.Skills)
                .HasColumnName("skills")
                .HasColumnType("jsonb")
                .IsRequired()
                .HasDefaultValueSql("'[]'::jsonb")
                .HasConversion(
                    skills => JsonSerializer.Serialize(skills, (JsonSerializerOptions?)null),
                    json => JsonSerializer.Deserialize<List<Skill>>(json, (JsonSerializerOptions?)null) ?? new List<Skill>());

            skillsProperty.Metadata.SetValueComparer(new ValueComparer<IReadOnlyList<Skill>>(
                (left, right) => (left ?? new List<Skill>()).SequenceEqual(right ?? new List<Skill>()),
                skills => skills.Aggregate(0, (hash, skill) => HashCode.Combine(hash, skill.GetHashCode())),
                skills => skills.ToList()));
        });

        modelBuilder.Entity<A2ATaskRecord>(entity =>
        {
            entity.ToTable("a2a_tasks");
            entity.HasKey(task => task.TaskId);
            entity.Property(task => task.TaskId).HasColumnName("task_id");
            entity.Property(task => task.AgentId).HasColumnName("agent_id").IsRequired();
            entity.Property(task => task.ContextId).HasColumnName("context_id").IsRequired();
            entity.Property(task => task.State).HasColumnName("state").IsRequired();
            entity.Property(task => task.StatusTimestamp).HasColumnName("status_timestamp");
            entity.Property(task => task.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
            entity.HasIndex(task => task.ContextId);
            entity.HasIndex(task => task.State);
            entity.HasOne<Agent>().WithMany().HasForeignKey(task => task.AgentId);

            // O dono da task (design.md da change agentes-por-aplicacao, D3): a aplicação externa que a
            // criou, ou nulo para o que é do Buteco (o inbox, a delegação e as tasks de antes da change).
            // Só este app mapeia a coluna; o apps/workers grava as transições e a task filha sem
            // conhecê-la, e o EF dele não a escreve. Restrict: a aplicação não se exclui (D3 da #186).
            entity.Property(task => task.ApplicationId).HasColumnName("application_id");
            entity.HasOne<ExternalApplication>().WithMany()
                .HasForeignKey(task => task.ApplicationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(task => task.ApplicationId);
        });

        // A lista curada de modelos por provedor (design.md da change
        // modelos-curados-por-provedor, D1): o par é a chave, sem outras colunas. O nome
        // da chave primária é o que a rota de habilitar reconhece numa corrida de dois
        // POST do mesmo par (D6), e por isso vai fixado.
        modelBuilder.Entity<EnabledLlmModel>(entity =>
        {
            entity.ToTable("llm_enabled_models");
            entity.HasKey(enabled => new { enabled.Provider, enabled.Model }).HasName(EnabledLlmModelsPrimaryKeyName);
            entity.Property(enabled => enabled.Provider).IsRequired();
            entity.Property(enabled => enabled.Model).IsRequired();
        });

        modelBuilder.Entity<McpServer>(entity =>
        {
            entity.ToTable("mcp_servers");
            entity.HasKey(mcpServer => mcpServer.Id);
            entity.Property(mcpServer => mcpServer.Name).IsRequired();
            entity.Property(mcpServer => mcpServer.Description).IsRequired();
            entity.Property(mcpServer => mcpServer.Url).IsRequired();
            entity.Property(mcpServer => mcpServer.AuthType).IsRequired().HasConversion<string>();
            entity.Property(mcpServer => mcpServer.EncryptedCredential).IsRequired(false);
            entity.Property(mcpServer => mcpServer.AuthHeaderName).IsRequired(false);
            // Configuração do tipo OAuthClientCredentials (change
            // mcp-autenticacao-oauth-client-credentials, D4): seis colunas anuláveis, nulas em todo
            // outro tipo. O método vai como o NOME do membro, como o AuthType.
            entity.Property(mcpServer => mcpServer.OAuthTokenUrl).IsRequired(false);
            entity.Property(mcpServer => mcpServer.OAuthClientId).IsRequired(false);
            entity.Property(mcpServer => mcpServer.OAuthScope).IsRequired(false);
            entity.Property(mcpServer => mcpServer.OAuthClientAuthMethod).IsRequired(false).HasConversion<string>();
            entity.Property(mcpServer => mcpServer.OAuthAudience).IsRequired(false);
            entity.Property(mcpServer => mcpServer.OAuthSendResource).IsRequired(false);
            entity.Property(mcpServer => mcpServer.IsActive).IsRequired().HasDefaultValue(true);
            entity.Property(mcpServer => mcpServer.CreatedAt).IsRequired();
            entity.Property(mcpServer => mcpServer.UpdatedAt).IsRequired();
        });

        // Ferramentas (change catalogo-de-ferramentas, D1 e D10): o mesmo molde de mcp_servers para a
        // autenticação, com os enums pelo NOME do membro, que é o que o apps/workers vai ler (#345).
        modelBuilder.Entity<HttpTool>(entity =>
        {
            entity.ToTable("http_tools");
            entity.HasKey(tool => tool.Id);
            entity.Property(tool => tool.Name).IsRequired();
            entity.Property(tool => tool.Description).IsRequired();
            entity.Property(tool => tool.BaseUrl).IsRequired();
            entity.Property(tool => tool.AuthType).IsRequired().HasConversion<string>();
            entity.Property(tool => tool.EncryptedCredential).IsRequired(false);
            entity.Property(tool => tool.AuthHeaderName).IsRequired(false);
            entity.Property(tool => tool.OAuthTokenUrl).IsRequired(false);
            entity.Property(tool => tool.OAuthClientId).IsRequired(false);
            entity.Property(tool => tool.OAuthScope).IsRequired(false);
            entity.Property(tool => tool.OAuthClientAuthMethod).IsRequired(false).HasConversion<string>();
            entity.Property(tool => tool.OAuthAudience).IsRequired(false);
            entity.Property(tool => tool.OAuthSendResource).IsRequired(false);
            entity.Property(tool => tool.DefaultTimeoutSeconds).IsRequired();
            entity.Property(tool => tool.ResponseMaxCharacters).IsRequired();
            entity.Property(tool => tool.IsActive).IsRequired().HasDefaultValue(true);
            entity.Property(tool => tool.CreatedAt).IsRequired();
            entity.Property(tool => tool.UpdatedAt).IsRequired();
        });

        // Operações da Ferramenta (change operacoes-de-ferramenta, D1, D5, D7 e D10). Parâmetros em jsonb no
        // molde de Agent.Skills (D6 da #340): HasConversion + ValueComparer, o valor inteiro serializado a cada
        // SaveChanges. O body em json, e não jsonb: o jsonb reordena as chaves de objeto, e a ordem das
        // propriedades do body é a ordem dos campos que o modelo recebe (divergência registrada no design).
        modelBuilder.Entity<HttpToolOperation>(entity =>
        {
            entity.ToTable("http_tool_operations");
            entity.HasKey(operation => operation.Id);
            entity.Property(operation => operation.HttpToolId).IsRequired();
            entity.Property(operation => operation.Method).IsRequired();
            entity.Property(operation => operation.PathTemplate).IsRequired();
            entity.Property(operation => operation.FunctionName).IsRequired();
            entity.Property(operation => operation.FunctionDescription).IsRequired();
            entity.Property(operation => operation.AskConfirmation).IsRequired();
            entity.Property(operation => operation.TimeoutSeconds).IsRequired(false);
            entity.Property(operation => operation.ResponseMaxCharacters).IsRequired(false);
            entity.Property(operation => operation.BodySchema).HasColumnType("json").IsRequired(false);
            entity.Property(operation => operation.CreatedAt).IsRequired();
            entity.Property(operation => operation.UpdatedAt).IsRequired();

            var parametersProperty = entity.Property(operation => operation.Parameters)
                .HasColumnType("jsonb")
                .IsRequired()
                .HasDefaultValueSql("'[]'::jsonb")
                .HasConversion(
                    parameters => JsonSerializer.Serialize(parameters, (JsonSerializerOptions?)null),
                    json => JsonSerializer.Deserialize<List<HttpToolOperationParameter>>(json, (JsonSerializerOptions?)null) ?? new List<HttpToolOperationParameter>());

            parametersProperty.Metadata.SetValueComparer(new ValueComparer<IReadOnlyList<HttpToolOperationParameter>>(
                (left, right) => (left ?? new List<HttpToolOperationParameter>()).SequenceEqual(right ?? new List<HttpToolOperationParameter>()),
                parameters => parameters.Aggregate(0, (hash, parameter) => HashCode.Combine(hash, parameter.GetHashCode())),
                parameters => parameters.ToList()));

            entity.HasIndex(operation => new { operation.HttpToolId, operation.Method, operation.PathTemplate })
                .IsUnique()
                .HasDatabaseName(HttpToolOperationWrites.MethodPathIndexName);
            entity.HasIndex(operation => new { operation.HttpToolId, operation.FunctionName })
                .IsUnique()
                .HasDatabaseName(HttpToolOperationWrites.FunctionNameIndexName);

            // Restrict, e não Cascade (herança da #342, a razão do Restrict de KnowledgeDocument): a Ferramenta
            // não tem DELETE; se um dia tiver, terá de decidir o destino das operações em vez de apagá-las em
            // silêncio.
            entity.HasOne<HttpTool>().WithMany().HasForeignKey(operation => operation.HttpToolId).OnDelete(DeleteBehavior.Restrict);
        });

        // Vínculo agente ↔ operação de Ferramenta (change vinculo-agente-operacao, D1, D5 e D8). As duas FKs em
        // Cascade, como os outros três vínculos: excluir a operação (exclusão real, #343) ou o agente apaga o
        // vínculo. O índice único (AgentId, FunctionName) é a recusa da colisão de nome entre Ferramentas do mesmo
        // agente; a violação dele vira o 400 das duas rotas. Igualdade por bytes, sob a collation determinística do
        // banco: a mesma comparação ordinal do ToolNameDeduplicator e do índice da operação.
        modelBuilder.Entity<AgentHttpToolOperation>(entity =>
        {
            entity.ToTable("agent_http_tool_operations");
            entity.HasKey(binding => new { binding.AgentId, binding.OperationId });
            entity.Property(binding => binding.FunctionName).IsRequired();
            entity.HasIndex(binding => new { binding.AgentId, binding.FunctionName })
                .IsUnique()
                .HasDatabaseName(HttpToolFunctionNameCollisions.IndexName);
            entity.HasIndex(binding => binding.OperationId);
            entity.HasOne<Agent>().WithMany().HasForeignKey(binding => binding.AgentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<HttpToolOperation>().WithMany().HasForeignKey(binding => binding.OperationId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AgentMcpServer>(entity =>
        {
            entity.ToTable("agent_mcp_servers");
            entity.HasKey(binding => new { binding.AgentId, binding.McpServerId });
            entity.HasOne<Agent>().WithMany().HasForeignKey(binding => binding.AgentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<McpServer>().WithMany().HasForeignKey(binding => binding.McpServerId).OnDelete(DeleteBehavior.Cascade);

            // Coluna jsonb (Decision 1 do design.md da change
            // backend-mcp-selecao-tools) — sem tabela filha, tools não são um
            // catálogo relacional persistido em lugar nenhum. ValueComparer
            // explícito porque IReadOnlyList<string> não tem igualdade
            // estrutural por padrão, necessário para o change tracking do EF
            // Core detectar corretamente quando o conjunto de tools mudou.
            var allowedToolsProperty = entity.Property(binding => binding.AllowedTools)
                .HasColumnName("allowed_tools")
                .HasColumnType("jsonb")
                .IsRequired()
                .HasDefaultValueSql("'[]'::jsonb")
                .HasConversion(
                    tools => JsonSerializer.Serialize(tools, (JsonSerializerOptions?)null),
                    json => JsonSerializer.Deserialize<List<string>>(json, (JsonSerializerOptions?)null) ?? new List<string>());

            allowedToolsProperty.Metadata.SetValueComparer(new ValueComparer<IReadOnlyList<string>>(
                (left, right) => (left ?? new List<string>()).SequenceEqual(right ?? new List<string>()),
                tools => tools.Aggregate(0, (hash, tool) => HashCode.Combine(hash, tool.GetHashCode())),
                tools => tools.ToList()));
        });

        modelBuilder.Entity<AgentDelegation>(entity =>
        {
            entity.ToTable("agent_delegations");
            entity.HasKey(delegation => new { delegation.SourceAgentId, delegation.TargetAgentId });
            entity.HasOne<Agent>().WithMany().HasForeignKey(delegation => delegation.SourceAgentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Agent>().WithMany().HasForeignKey(delegation => delegation.TargetAgentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<KnowledgeBase>(entity =>
        {
            // As combinações de tipo, origem e estado da sincronização garantidas
            // pelo banco (design.md da change catalogo-base-sincronizada, D2 e D4):
            // cabem numa CHECK porque não cruzam tabela.
            entity.ToTable("knowledge_bases", table =>
            {
                table.HasCheckConstraint(
                    "CK_knowledge_bases_content_mode",
                    "\"ContentMode\" IN ('Manual', 'Synced')");

                // Synced tem origem completa; Manual não tem origem nem estado.
                table.HasCheckConstraint(
                    "CK_knowledge_bases_sync_source",
                    "(\"ContentMode\" = 'Synced' AND \"SyncProvider\" IS NOT NULL AND \"SyncFolderId\" IS NOT NULL " +
                    "AND \"SyncFolderName\" IS NOT NULL AND \"SyncFolderUrl\" IS NOT NULL) " +
                    "OR (\"ContentMode\" = 'Manual' AND \"SyncProvider\" IS NULL AND \"SyncFolderId\" IS NULL " +
                    "AND \"SyncFolderName\" IS NULL AND \"SyncFolderUrl\" IS NULL AND \"LastSyncCompletedAt\" IS NULL " +
                    "AND \"LastSyncFinishedAt\" IS NULL AND \"LastSyncErrorCode\" IS NULL AND \"LastSyncErrorDetail\" IS NULL " +
                    "AND \"SyncFailingSince\" IS NULL AND \"SyncIgnoredFiles\" IS NULL)");

                // Está falhando se e somente se há último erro (D2).
                table.HasCheckConstraint(
                    "CK_knowledge_bases_sync_failing_since",
                    "(\"SyncFailingSince\" IS NULL) = (\"LastSyncErrorCode\" IS NULL)");

                table.HasCheckConstraint(
                    "CK_knowledge_bases_sync_error_detail",
                    "\"LastSyncErrorDetail\" IS NULL OR \"LastSyncErrorCode\" IS NOT NULL");
            });
            entity.HasKey(knowledgeBase => knowledgeBase.Id);
            entity.Property(knowledgeBase => knowledgeBase.Name).IsRequired();
            entity.Property(knowledgeBase => knowledgeBase.Description).IsRequired();
            entity.Property(knowledgeBase => knowledgeBase.IsActive).IsRequired().HasDefaultValue(true);
            entity.Property(knowledgeBase => knowledgeBase.CreatedAt).IsRequired();
            entity.Property(knowledgeBase => knowledgeBase.UpdatedAt).IsRequired();

            // Default 'Manual' só para as linhas que existiam antes da migração. O
            // sentinela fora do domínio faz o EF escrever sempre o valor, inclusive
            // Manual, que é o default do CLR e seria omitido no INSERT (tarefa 1.1).
            entity.Property(knowledgeBase => knowledgeBase.ContentMode)
                .IsRequired()
                .HasConversion<string>()
                .HasDefaultValue(KnowledgeBaseContentMode.Manual)
                .HasSentinel((KnowledgeBaseContentMode)(-1));
            entity.Property(knowledgeBase => knowledgeBase.SyncProvider).IsRequired(false);
            entity.Property(knowledgeBase => knowledgeBase.SyncFolderId).IsRequired(false);
            entity.Property(knowledgeBase => knowledgeBase.SyncFolderName).IsRequired(false);
            entity.Property(knowledgeBase => knowledgeBase.SyncFolderUrl).IsRequired(false);
            entity.Property(knowledgeBase => knowledgeBase.LastSyncCompletedAt).IsRequired(false);
            entity.Property(knowledgeBase => knowledgeBase.LastSyncFinishedAt).IsRequired(false);
            entity.Property(knowledgeBase => knowledgeBase.LastSyncErrorCode).IsRequired(false);
            entity.Property(knowledgeBase => knowledgeBase.LastSyncErrorDetail).IsRequired(false);
            entity.Property(knowledgeBase => knowledgeBase.SyncFailingSince).IsRequired(false);

            // jsonb no molde de Agent.Skills (D1): HasConversion + ValueComparer
            // serializa o valor inteiro a cada SaveChanges, a forma que o 01
            // classifica como imune ao aliasing do change tracker. Nulo enquanto
            // nenhum ciclo terminou com sucesso, e não lista vazia (D13).
            var ignoredFilesProperty = entity.Property(knowledgeBase => knowledgeBase.SyncIgnoredFiles)
                .HasColumnType("jsonb")
                .IsRequired(false)
                .HasConversion(
                    files => files == null ? null : JsonSerializer.Serialize(files, (JsonSerializerOptions?)null),
                    json => json == null
                        ? null
                        : JsonSerializer.Deserialize<List<KnowledgeBaseSyncIgnoredFile>>(json, (JsonSerializerOptions?)null));

            ignoredFilesProperty.Metadata.SetValueComparer(new ValueComparer<IReadOnlyList<KnowledgeBaseSyncIgnoredFile>?>(
                (left, right) => left == null ? right == null : right != null && left.SequenceEqual(right),
                files => files == null ? 0 : files.Aggregate(0, (hash, file) => HashCode.Combine(hash, file.GetHashCode())),
                files => files == null ? null : files.ToList()));

            // Alvo da FK composta do documento (D4). Torna ContentMode parte de uma
            // chave: o change tracker recusa modificá-lo, e um UPDATE dele numa base
            // com documentos viola a FK. É a imutabilidade garantida em dois lugares.
            entity.HasAlternateKey(knowledgeBase => new { knowledgeBase.Id, knowledgeBase.ContentMode });

            // Uma pasta pertence a uma base só (D5), inclusive inativa: sem filtro por
            // IsActive, porque base inativa continua sendo sincronizada. O id é
            // comparado como veio (collation determinística do banco).
            entity.HasIndex(knowledgeBase => new { knowledgeBase.SyncProvider, knowledgeBase.SyncFolderId })
                .IsUnique()
                .HasFilter("\"ContentMode\" = 'Synced'");
        });

        modelBuilder.Entity<KnowledgeDocument>(entity =>
        {
            // "ExternalRef preenchido se e somente se a base é Synced" (D4 da change
            // catalogo-base-sincronizada) cruza tabelas e não cabe numa CHECK sozinha.
            // Com a cópia do tipo amarrada à base pela FK composta abaixo, ela cabe
            // aqui, na tabela do documento.
            entity.ToTable("knowledge_documents", table =>
            {
                table.HasCheckConstraint(
                    "CK_knowledge_documents_external_ref",
                    "(\"KnowledgeBaseContentMode\" = 'Synced') = (\"ExternalRef\" IS NOT NULL)");
                table.HasCheckConstraint(
                    "CK_knowledge_documents_external_version",
                    "(\"ExternalRef\" IS NULL) = (\"ExternalVersion\" IS NULL)");
            });
            entity.HasKey(document => document.Id);
            entity.Property(document => document.Title).IsRequired();
            entity.Property(document => document.SourceType).IsRequired();
            entity.Property(document => document.ExtractedText).IsRequired();
            entity.Property(document => document.IndexingStatus).IsRequired().HasConversion<string>();
            entity.Property(document => document.IndexedAt).IsRequired(false);
            entity.Property(document => document.FailureReason).IsRequired(false);
            // Token de concorrência desde catalogo-base-sincronizada (D10): duas
            // atualizações que leram a mesma revisão N não podem gravar as duas N+1.
            // O UPDATE do EF leva a revisão original no WHERE, e a segunda escrita
            // falha com DbUpdateConcurrencyException; o handler relê e reaplica, e o
            // perdedor fica com N+2. Sem isso, duas escritas de textos diferentes
            // publicavam a MESMA revisão, e o indexador de apps/workers, que descarta
            // pela revisão, podia gravar os fragmentos de um texto sobre o outro.
            //
            // Continua NÃO sendo xmin (etapa 1, D7): o consumidor de indexação muta a
            // linha sem tocar esta coluna, e por isso não invalida a escrita da API.
            entity.Property(document => document.ContentRevision).IsRequired().IsConcurrencyToken();
            entity.Property(document => document.ContentHash).IsRequired(false);
            entity.Property(document => document.FragmentCount).IsRequired().HasDefaultValue(0);
            entity.Property(document => document.IndexingAttempts).IsRequired().HasDefaultValue(0);
            entity.Property(document => document.LastAttemptAt).IsRequired(false);
            entity.Property(document => document.CreatedAt).IsRequired();
            entity.Property(document => document.UpdatedAt).IsRequired();

            // Coluna gerada pelo Postgres (design.md, D14):
            // GENERATED ALWAYS AS (octet_length("ExtractedText")) STORED.
            // A aplicação nunca a escreve — não há caminho de escrita de
            // conteúdo que possa deixá-la defasada, e a garantia é do banco,
            // não de disciplina. Verificado por spike: o EF gera o DDL
            // nativamente (sem SQL cru na migration) e lê o valor de volta
            // depois do INSERT e de cada UPDATE, sem Reload() explícito.
            //
            // Precisa ser octet_length e não length: length() conta
            // caracteres, e o teto validado no cadastro é em bytes UTF-8 —
            // expor uma unidade e validar outra divergiria de forma material
            // em texto acentuado (D5). O provider não tem mapeamento LINQ
            // para octet_length (confirmado por decompilação de
            // NpgsqlStringMemberTranslator), o que descarta projetá-lo na
            // consulta.
            entity.Property(document => document.ContentLengthBytes)
                .HasComputedColumnSql("octet_length(\"ExtractedText\")", stored: true);

            entity.HasIndex(document => document.KnowledgeBaseId);

            entity.Property(document => document.KnowledgeBaseContentMode)
                .IsRequired()
                .HasConversion<string>()
                .HasDefaultValue(KnowledgeBaseContentMode.Manual)
                .HasSentinel((KnowledgeBaseContentMode)(-1));
            entity.Property(document => document.ExternalRef).IsRequired(false);
            entity.Property(document => document.ExternalVersion).IsRequired(false);

            // Upsert idempotente sob corrida (D10): o segundo INSERT da mesma
            // referência na mesma base perde com UniqueViolation, e o handler relê.
            entity.HasIndex(document => new { document.KnowledgeBaseId, document.ExternalRef })
                .IsUnique()
                .HasFilter("\"ExternalRef\" IS NOT NULL");

            // Restrict, não o Cascade default do EF Core para FK obrigatória
            // (design.md, D6). KnowledgeBase não tem rota de exclusão; aceitar
            // Cascade por omissão deixaria a base pré-armada para o dia em que
            // alguém adicionasse uma, com todos os documentos sumindo em
            // silêncio. Restrict torna esse dia uma decisão explícita.
            //
            // Composta desde catalogo-base-sincronizada (D4): referencia a chave
            // alternativa (Id, ContentMode) da base, e é o que garante que a cópia do
            // tipo no documento é igual ao tipo da base. Substitui a FK simples, que
            // ficaria redundante.
            entity.HasOne<KnowledgeBase>()
                .WithMany()
                .HasForeignKey(document => new { document.KnowledgeBaseId, document.KnowledgeBaseContentMode })
                .HasPrincipalKey(knowledgeBase => new { knowledgeBase.Id, knowledgeBase.ContentMode })
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Histórico de documentos (design.md da change historico-documentos-base).
        // Só apps/api escreve e lê; apps/workers não espelha esta tabela, no
        // mesmo molde de task_rejections.
        modelBuilder.Entity<KnowledgeDocumentEvent>(entity =>
        {
            entity.ToTable("knowledge_document_events", table =>
                // O formato do detalhe garantido pelo banco (D5): Updated sem
                // nenhuma mudança é impossível, não só improvável — e Created e
                // Deleted não afirmam "não mudou" com um false.
                table.HasCheckConstraint(
                    "CK_knowledge_document_events_change_detail",
                    "(\"Type\" = 'Updated' AND \"ContentChanged\" IS NOT NULL AND \"TitleChanged\" IS NOT NULL " +
                    "AND (\"ContentChanged\" OR \"TitleChanged\")) " +
                    "OR (\"Type\" <> 'Updated' AND \"ContentChanged\" IS NULL AND \"TitleChanged\" IS NULL)"));
            entity.HasKey(documentEvent => documentEvent.Id);
            entity.Property(documentEvent => documentEvent.DocumentTitle).IsRequired();
            entity.Property(documentEvent => documentEvent.Type).IsRequired().HasConversion<string>();
            entity.Property(documentEvent => documentEvent.ContentChanged).IsRequired(false);
            entity.Property(documentEvent => documentEvent.TitleChanged).IsRequired(false);
            entity.Property(documentEvent => documentEvent.Author).IsRequired();
            entity.Property(documentEvent => documentEvent.OccurredAt).IsRequired();

            // O filtro por base e a ordem da rota (D1, D7): o Postgres percorre o
            // B-tree de trás para frente para o ORDER BY descendente.
            entity.HasIndex(documentEvent => new
            {
                documentEvent.KnowledgeBaseId,
                documentEvent.OccurredAt,
                documentEvent.Id,
            });

            // Cascade, ao lado do Restrict que KnowledgeDocument usa para a mesma
            // base (D3), e as duas escolhas não se contradizem. O Restrict do
            // documento obriga quem criar a exclusão de base (#108) a decidir o
            // destino do CONTEÚDO; o histórico não pede decisão nenhuma — é a
            // auditoria da base, e sem a base não há onde lê-lo. Hoje a cascata é
            // inerte: a base não tem rota de exclusão, e com documento vivo nem o
            // SQL direto passa pelo Restrict.
            //
            // E NENHUMA FK para knowledge_documents (D1): o evento de exclusão
            // precisa sobreviver ao documento. DocumentId é coluna solta.
            entity.HasOne<KnowledgeBase>()
                .WithMany()
                .HasForeignKey(documentEvent => documentEvent.KnowledgeBaseId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Pedido de indexação ainda não entregue à fila (design.md da change
        // indexacao-sem-job-orfao, D1). Só apps/api escreve e lê; apps/workers não
        // espelha esta tabela.
        modelBuilder.Entity<KnowledgeIndexingRequest>(entity =>
        {
            entity.ToTable("knowledge_indexing_requests");
            entity.HasKey(request => request.Id);
            entity.Property(request => request.ContentRevision).IsRequired();
            entity.Property(request => request.CreatedAt).IsRequired();

            // A ordem de despacho (D3): ORDER BY "CreatedAt", "Id".
            entity.HasIndex(request => new { request.CreatedAt, request.Id });

            // Cascade, ao contrário do Restrict documento → base: o pedido não tem
            // significado sem o documento. Excluir documento, ou base (que apaga os
            // documentos na aplicação), leva os pedidos junto, e um pedido para
            // documento excluído nunca chega à fila.
            entity.HasOne<KnowledgeDocument>()
                .WithMany()
                .HasForeignKey(request => request.KnowledgeDocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // O provider InMemory não sabe representar `vector` — nenhum tipo do CLR
        // mapeia para ele fora de um provider relacional. A entidade é
        // condicionada aqui por isso, e não como concessão de teste: em produção
        // e em todo teste com Testcontainers o provider é Npgsql, e o mapeamento
        // é exercitado por inteiro, inclusive por KnowledgeSchemaMirrorTests.
        //
        // Sem esta guarda, o único teste de handler que usa InMemory reprova ao
        // CONSTRUIR O MODELO — e por um motivo que não tem relação com o que ele
        // afirma, porque a validação do EF Core é do **modelo inteiro**, não da
        // entidade que o teste usa.
        if (Database.IsNpgsql())
        {
            modelBuilder.Entity<KnowledgeFragment>(entity =>
            {
                entity.ToTable("knowledge_fragments");
                entity.HasKey(fragment => fragment.Id);
                entity.Property(fragment => fragment.Text).IsRequired();
                entity.Property(fragment => fragment.Ordinal).IsRequired();
                entity.Property(fragment => fragment.EmbeddingProvider).IsRequired();
                entity.Property(fragment => fragment.EmbeddingModel).IsRequired();
                entity.Property(fragment => fragment.EmbeddingDimensions).IsRequired();
                entity.Property(fragment => fragment.CreatedAt).IsRequired();

                // Coluna de verdade na dimensão nativa do modelo (design.md, D1).
                // NÃO existe índice ANN aqui, e isso é decisão medida: HNSW recusa
                // mais de 2000 dimensões em `vector` e mais de 4000 em `halfvec`
                // (verificado em pgvector 0.8.6), então qualquer índice exige uma
                // coluna DERIVADA e truncada. Ela nasce por SQL quando o índice
                // fizer falta — gatilho medido: p95 da consulta acima de 200 ms —,
                // sem chamar o gateway e sem reembedar.
                //
                // ATENÇÃO ao dia de exercer esse gatilho: `ADD COLUMN ... GENERATED
                // ALWAYS AS ... STORED` REESCREVE a tabela sob ACCESS EXCLUSIVE, e
                // durante o ALTER até leitura bloqueia (medido). Para 150 mil
                // fragmentos são ~2,4 GB lidos e ~3,5 GB escritos com a tabela
                // travada. A saída medida é coluna comum (que não reescreve) mais
                // UPDATE em lotes.
                entity.Property(fragment => fragment.Embedding).HasColumnType("vector(4096)");

                // A busca da etapa 4 filtra por base e ordena por distância; este é
                // o índice que sustenta o filtro enquanto a busca for exata.
                entity.HasIndex(fragment => fragment.KnowledgeBaseId);
                entity.HasIndex(fragment => fragment.KnowledgeDocumentId);

                // Cascade, e NÃO o Restrict que KnowledgeDocument usa para a base
                // (design.md, D5). A distinção é entre conteúdo derivado e conteúdo
                // referenciado: fragmento só existe por causa do documento, e o
                // documento TEM exclusão real desde a etapa 1 (D6, o primeiro
                // MapDelete do repositório).
                //
                // Com Restrict aqui, excluir um documento já indexado passaria a
                // FALHAR — regressão direta daquela decisão. O teste que guarda
                // isso vive em apps/api, onde a exclusão mora.
                entity.HasOne<KnowledgeDocument>()
                    .WithMany()
                    .HasForeignKey(fragment => fragment.KnowledgeDocumentId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
        else
        {
            // O DbSet faz o EF descobrir a entidade por convenção mesmo sem
            // mapeamento explícito — sem este Ignore, ele tenta materializar
            // `Vector` e falha por não achar construtor vinculável.
            modelBuilder.Ignore<KnowledgeFragment>();
        }


        modelBuilder.Entity<AgentKnowledgeBase>(entity =>
        {
            entity.ToTable("agent_knowledge_bases");
            entity.HasKey(binding => new { binding.AgentId, binding.KnowledgeBaseId });

            // Cascade, e não o Restrict que KnowledgeDocument usa para a base
            // (design.md, D10). A distinção é entre conteúdo e vínculo: o
            // Restrict de KnowledgeDocument existe para obrigar quem for
            // adicionar exclusão de base um dia a decidir o destino dos
            // documentos, e continua valendo — enquanto houver documento, ele
            // bloqueia a exclusão da base antes de este Cascade ser alcançado.
            // Uma linha de vínculo não é conteúdo e não tem valor sem os dois
            // lados, então Cascade é o comportamento certo, e é o dos dois
            // precedentes (AgentMcpServer, AgentDelegation). Hoje as duas
            // cascatas são inertes: nem Agent nem KnowledgeBase têm rota de
            // exclusão.
            entity.HasOne<Agent>().WithMany().HasForeignKey(binding => binding.AgentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<KnowledgeBase>().WithMany().HasForeignKey(binding => binding.KnowledgeBaseId).OnDelete(DeleteBehavior.Cascade);
        });

        // Métricas de execução (design.md da change metricas-execucao-coleta,
        // D1). apps/api só migra; quem escreve é apps/workers, que espelha este
        // mapeamento — ExecutionMetricsSchemaMirrorTests confere os dois lados.
        //
        // NENHUMA das três tem FK para `agents` (D13), e isso não é descuido de
        // mapeamento: provedor e modelo são snapshot gravado na linha, e uma FK
        // convidaria a consulta a fazer join e ler o modelo de HOJE para o
        // consumo de ontem. ExecutionMetricsMigrationTests afirma a ausência.
        modelBuilder.Entity<TaskExecution>(entity =>
        {
            entity.ToTable("task_executions");
            entity.HasKey(execution => execution.TaskId);
            entity.Property(execution => execution.ContextId).IsRequired();
            entity.Property(execution => execution.Provider).IsRequired(false);
            entity.Property(execution => execution.Model).IsRequired(false);
            entity.Property(execution => execution.Origin).IsRequired();
            entity.Property(execution => execution.SourceTaskId).IsRequired(false);
            entity.Property(execution => execution.TerminalState).IsRequired(false);
            entity.Property(execution => execution.FailurePhase).IsRequired(false);
            entity.HasIndex(execution => execution.AgentId);
            entity.HasIndex(execution => execution.StartedAt);
        });

        modelBuilder.Entity<ProviderCall>(entity =>
        {
            entity.ToTable("provider_calls");
            entity.HasKey(call => call.Id);
            entity.Property(call => call.TaskId).IsRequired();
            entity.Property(call => call.Provider).IsRequired();
            entity.Property(call => call.Model).IsRequired();
            entity.Property(call => call.Purpose).IsRequired();
            entity.HasIndex(call => call.TaskId);
            entity.HasOne<TaskExecution>().WithMany().HasForeignKey(call => call.TaskId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DelegationOutcome>(entity =>
        {
            entity.ToTable("delegation_outcomes");
            entity.HasKey(outcome => outcome.Id);
            entity.Property(outcome => outcome.SourceTaskId).IsRequired();
            entity.Property(outcome => outcome.TargetTaskId).IsRequired(false);
            entity.Property(outcome => outcome.Outcome).IsRequired();
            entity.Property(outcome => outcome.LastObservedTargetState).IsRequired(false);
            entity.HasIndex(outcome => outcome.SourceAgentId);
            entity.HasIndex(outcome => outcome.TargetAgentId);
            entity.HasOne<TaskExecution>().WithMany().HasForeignKey(outcome => outcome.SourceTaskId).OnDelete(DeleteBehavior.Restrict);
        });

        // Métricas de embedding (design.md da change metricas-embedding-coleta,
        // D1). apps/api só migra; quem escreve é apps/workers, que espelha este
        // mapeamento — EmbeddingMetricsSchemaMirrorTests confere os dois lados.
        //
        // TABELA PRÓPRIA, e não `provider_calls` com TaskId anulável: M11
        // (tokens de conversa) e M19 (embedding) são visões separadas, então
        // reusar a tabela obrigaria TODA consulta de M11 a M17 a filtrar por
        // Purpose — e quem esquecesse o filtro receberia um número maior e
        // plausível, não um erro. Isto CORRIGE D7 da etapa 1, que registrou o
        // contrário pesando só o custo de migração (convenção 9).
        //
        // NENHUMA das duas tem FK para o catálogo (D9), e não é descuido: a
        // exclusão de base cascateia para documentos e fragmentos. Com
        // Restrict, apagar uma base passaria a falhar; com Cascade, o total de
        // tokens de um período mudaria retroativamente. A métrica registra o que
        // aconteceu, e isso não muda porque o catálogo mudou depois.
        modelBuilder.Entity<KnowledgeIndexingAttempt>(entity =>
        {
            entity.ToTable("knowledge_indexing_attempts");
            entity.HasKey(attempt => attempt.Id);
            entity.Property(attempt => attempt.Outcome).IsRequired();
            entity.Property(attempt => attempt.FailurePhase).IsRequired(false);
            entity.Property(attempt => attempt.FragmentCount).IsRequired(false);
            entity.HasIndex(attempt => attempt.KnowledgeDocumentId);
            entity.HasIndex(attempt => attempt.StartedAt);
        });

        modelBuilder.Entity<EmbeddingCall>(entity =>
        {
            entity.ToTable("embedding_calls");
            entity.HasKey(call => call.Id);
            entity.Property(call => call.Purpose).IsRequired();
            entity.Property(call => call.Provider).IsRequired();
            entity.Property(call => call.Model).IsRequired();

            // Os DOIS pais são anuláveis, e exatamente um é preenchido por
            // linha — qual, depende de Purpose (D9). A indexação não roda dentro
            // de task; a busca roda, e é o único ponto em que embedding e
            // execução se encontram.
            entity.Property(call => call.KnowledgeIndexingAttemptId).IsRequired(false);
            entity.Property(call => call.TaskId).IsRequired(false);

            entity.HasIndex(call => call.KnowledgeIndexingAttemptId);
            entity.HasIndex(call => call.TaskId);

            entity.HasOne<KnowledgeIndexingAttempt>().WithMany()
                .HasForeignKey(call => call.KnowledgeIndexingAttemptId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<TaskExecution>().WithMany()
                .HasForeignKey(call => call.TaskId).OnDelete(DeleteBehavior.Restrict);
        });

        // Métrica de recusa (design.md da change recusa-motivo-coleta, D2). É a
        // única tabela de métrica que apps/api ESCREVE — a recusa acontece aqui,
        // antes de qualquer publicação de job —, e por isso ela NÃO é espelhada em
        // apps/workers: ninguém lá a escreve nem a lê.
        //
        // TABELA PRÓPRIA, pelo mesmo raciocínio que decidiu embedding_calls acima:
        // uma linha em task_executions obrigaria as 22 consultas que aquela tabela
        // tem em CADA rota a filtrar a recusa, e quem esquecesse o filtro receberia
        // número maior e plausível, não erro. Uma coluna em a2a_tasks precisaria de
        // um segundo escritor da mesma linha, correndo contra o ITaskStore do SDK.
        //
        // SEM FK, e as duas razões são diferentes: para a2a_tasks, a FK viraria a
        // corrida acima em falha; para agents, a cascade que a2a_tasks já tem
        // apagaria a história de recusas no dia em que houver exclusão de agente.
        // Mesma regra das outras cinco: a métrica registra o que aconteceu, e isso
        // não muda porque o catálogo mudou depois.
        modelBuilder.Entity<TaskRejection>(entity =>
        {
            entity.ToTable("task_rejections");

            // Chave em TaskId, como task_executions: a task recusada é terminal e o
            // protocolo recusa mensagem nova para task terminal, então não há
            // segunda recusa da mesma task. Torna dupla escrita um erro visível em
            // vez de linha duplicada em silêncio.
            entity.HasKey(rejection => rejection.TaskId);

            // NOT NULL de propósito (convenção 13, do outro lado): a linha só nasce
            // num dos sítios que decidem a recusa, então não existe recusa sem
            // motivo — e é isso que faz a soma dos motivos fechar com a contagem.
            entity.Property(rejection => rejection.Reason).IsRequired();

            // Os dois índices são as duas consultas da agregação, e só elas: janela
            // (RejectedAt) e recorte por agente (AgentId). Índice composto não
            // entra sem medição, como os cinco sugeridos pela forma em
            // task_executions e embedding_calls, que também não entraram.
            entity.HasIndex(rejection => rejection.RejectedAt);
            entity.HasIndex(rejection => rejection.AgentId);
        });

        // Emissor OIDC (design.md da change emissor-oidc-api, D3). Registrado no
        // MODELO, e não no DbContextOptionsBuilder: as fixtures de teste trocam o
        // DbContextOptions<AppDbContext> por conta própria, e um options.UseOpenIddict()
        // sumiria com a troca. Só os nomes de tabela vão para snake_case; as colunas
        // ficam como o OpenIddict as declara, porque renomear coluna de entidade de
        // terceiro é manutenção contra cada upgrade. apps/workers não espelha nenhuma
        // das cinco: ninguém lá as lê.
        modelBuilder.UseOpenIddict();
        modelBuilder.Entity<OpenIddictEntityFrameworkCoreApplication>().ToTable("openiddict_applications");
        modelBuilder.Entity<OpenIddictEntityFrameworkCoreAuthorization>().ToTable("openiddict_authorizations");
        modelBuilder.Entity<OpenIddictEntityFrameworkCoreScope>().ToTable("openiddict_scopes");
        modelBuilder.Entity<OpenIddictEntityFrameworkCoreToken>().ToTable("openiddict_tokens");

        modelBuilder.Entity<IdentityKey>(entity =>
        {
            entity.ToTable("identity_keys");
            entity.HasKey(key => key.Kid);
            entity.Property(key => key.Kid).HasColumnName("kid");
            entity.Property(key => key.Usage).HasColumnName("usage").HasConversion<string>().IsRequired();
            entity.Property(key => key.Algorithm).HasColumnName("algorithm").IsRequired();
            entity.Property(key => key.ProtectedMaterial).HasColumnName("protected_material").IsRequired();
            entity.Property(key => key.CreatedAt).HasColumnName("created_at");
            entity.Property(key => key.SignsFrom).HasColumnName("signs_from");
            entity.Property(key => key.SignsUntil).HasColumnName("signs_until");
            entity.Property(key => key.ValidatesUntil).HasColumnName("validates_until");

            // A carga do anel: as chaves de cada uso que ainda validam.
            entity.HasIndex(key => new { key.Usage, key.ValidatesUntil });
        });

        // Usuários locais (design.md da change usuarios-locais-login-emissor, D4). Nomes
        // em snake_case, como identity_keys. O apps/workers não espelha: ninguém lá lê.
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(user => user.Email).HasColumnName("email").IsRequired();
            entity.Property(user => user.NormalizedEmail).HasColumnName("normalized_email").IsRequired();
            entity.Property(user => user.Name).HasColumnName("name").IsRequired();
            entity.Property(user => user.Status).HasColumnName("status").IsRequired()
                .HasConversion(
                    status => UserStatusText.Write(status),
                    value => UserStatusText.Read(value));

            // O papel (design.md da change papeis-no-token, D3 e D4), como texto. SEM HasDefaultValue:
            // com um valor padrão no modelo, o EF omite do INSERT a propriedade igual ao padrão do CLR
            // e deixa o banco preencher, e um papel pedido sairia trocado pelo da coluna sem erro. O
            // DEFAULT 'reader' existe só no SQL da migration AddUserRole, para a imagem anterior.
            entity.Property(user => user.Role).HasColumnName("role").IsRequired()
                .HasConversion(
                    role => UserRoleText.Write(role),
                    value => UserRoleText.Read(value));
            entity.Property(user => user.PasswordHash).HasColumnName("password_hash").IsRequired(false);
            entity.Property(user => user.PasswordHashIsBootstrapLegacy).HasColumnName("password_hash_is_bootstrap_legacy");
            entity.Property(user => user.SecurityStamp).HasColumnName("security_stamp").IsRequired();
            entity.Property(user => user.CreatedAt).HasColumnName("created_at");
            entity.Property(user => user.LastAccessAt).HasColumnName("last_access_at");
            entity.Property(user => user.DeactivatedAt).HasColumnName("deactivated_at");

            // As 2 etapas (design.md da change verificacao-2-etapas-totp, D11): 1 para 1, nulas.
            entity.Property(user => user.TwoFactorSecret).HasColumnName("two_factor_secret");
            entity.Property(user => user.TwoFactorEnabledAt).HasColumnName("two_factor_enabled_at");
            entity.Property(user => user.TwoFactorLastStep).HasColumnName("two_factor_last_step");
            entity.Property(user => user.TwoFactorPendingSecret).HasColumnName("two_factor_pending_secret");
            entity.Property(user => user.TwoFactorPendingAt).HasColumnName("two_factor_pending_at");
            // Convite e redefinição por link (design.md da change convites-redefinicao-senha, D4 e D5).
            entity.Property(user => user.InvitedBy).HasColumnName("invited_by");
            entity.Property(user => user.AccessLinkHash).HasColumnName("access_link_hash");
            entity.Property(user => user.AccessLinkPurpose).HasColumnName("access_link_purpose")
                .HasConversion(
                    purpose => purpose == null ? null : AccessLinkPurposeText.Write(purpose.Value),
                    value => value == null ? null : AccessLinkPurposeText.Read(value));
            entity.Property(user => user.AccessLinkExpiresAt).HasColumnName("access_link_expires_at");
            entity.HasOne<User>().WithMany().HasForeignKey(user => user.InvitedBy).OnDelete(DeleteBehavior.Restrict);
            entity.Ignore(user => user.IsActive);
            entity.Ignore(user => user.IsTwoFactorEnabled);
            entity.Ignore(user => user.IsInvited);

            // O identificador de login; a unicidade é do banco, não de uma consulta antes.
            entity.HasIndex(user => user.NormalizedEmail).IsUnique();

            // A busca do link é pelo hash; o PostgreSQL aceita vários nulos num índice único.
            entity.HasIndex(user => user.AccessLinkHash).IsUnique();
        });

        // Contagem de falhas de login por e-mail, exista ou não a conta (D4).
        modelBuilder.Entity<LoginThrottle>(entity =>
        {
            entity.ToTable("identity_login_throttle");
            entity.HasKey(throttle => throttle.NormalizedEmail);
            entity.Property(throttle => throttle.NormalizedEmail).HasColumnName("normalized_email");
            entity.Property(throttle => throttle.ConsecutiveFailures).HasColumnName("consecutive_failures");
            entity.Property(throttle => throttle.LastLockMinutes).HasColumnName("last_lock_minutes");
            entity.Property(throttle => throttle.LockedUntil).HasColumnName("locked_until");
            entity.Property(throttle => throttle.LastFailureAt).HasColumnName("last_failure_at");

            // A limpeza horária procura as linhas paradas.
            entity.HasIndex(throttle => throttle.LastFailureAt);
        });

        // Códigos de recuperação (verificacao-2-etapas-totp, D6 e D11): consulta por hash, uso
        // único por UPDATE condicional em used_at.
        modelBuilder.Entity<UserRecoveryCode>(entity =>
        {
            entity.ToTable("user_recovery_codes");
            entity.HasKey(code => code.Id);
            entity.Property(code => code.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(code => code.UserId).HasColumnName("user_id");
            entity.Property(code => code.CodeHash).HasColumnName("code_hash").IsRequired();
            entity.Property(code => code.UsedAt).HasColumnName("used_at");
            entity.HasOne<User>().WithMany().HasForeignKey(code => code.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(code => new { code.UserId, code.CodeHash }).IsUnique();
        });

        // O vínculo com um provedor federado (design.md da change provedores-federados-google, D6). O
        // login acha o usuário só pelo par (issuer, subject); um usuário liga uma conta por issuer. O
        // convidado cancelado é apagado, e o vínculo vai junto.
        modelBuilder.Entity<UserFederatedIdentity>(entity =>
        {
            entity.ToTable("user_federated_identities");
            entity.HasKey(identity => identity.Id);
            entity.Property(identity => identity.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(identity => identity.UserId).HasColumnName("user_id");
            entity.Property(identity => identity.Issuer).HasColumnName("issuer").IsRequired();
            entity.Property(identity => identity.Subject).HasColumnName("subject").IsRequired();
            entity.Property(identity => identity.Email).HasColumnName("email");
            entity.Property(identity => identity.ConnectedAt).HasColumnName("connected_at");
            entity.Property(identity => identity.LastUsedAt).HasColumnName("last_used_at");
            entity.HasOne<User>().WithMany().HasForeignKey(identity => identity.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(identity => new { identity.Issuer, identity.Subject }).IsUnique();
            entity.HasIndex(identity => new { identity.UserId, identity.Issuer }).IsUnique();
        });

        // Aplicações externas (design.md da change aplicacoes-externas-credencial, D3, D4 e D6). O
        // cliente do OpenIddict de cada uma fica em openiddict_applications, com o mesmo client_id;
        // os segredos ficam aqui, porque o OpenIddict guarda um só por cliente. O apps/workers não
        // espelha: ninguém lá lê.
        modelBuilder.Entity<ExternalApplication>(entity =>
        {
            entity.ToTable("external_applications");
            entity.HasKey(application => application.Id);
            entity.Property(application => application.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(application => application.ClientId).HasColumnName("client_id").IsRequired();
            entity.Property(application => application.Name).HasColumnName("name").IsRequired();
            entity.Property(application => application.NormalizedName).HasColumnName("normalized_name").IsRequired();
            entity.Property(application => application.Description).HasColumnName("description");
            entity.Property(application => application.CreatedAt).HasColumnName("created_at");
            entity.Property(application => application.DeactivatedAt).HasColumnName("deactivated_at");
            entity.Property(application => application.LastUsedAt).HasColumnName("last_used_at");
            entity.Ignore(application => application.IsActive);

            // As duas unicidades são do banco, não de uma consulta antes: a corrida de dois cadastros
            // com o mesmo nome vira 409 pelo índice (ExternalApplicationFields).
            entity.HasIndex(application => application.ClientId).IsUnique();
            entity.HasIndex(application => application.NormalizedName).IsUnique();
        });

        modelBuilder.Entity<ExternalApplicationSecret>(entity =>
        {
            entity.ToTable("external_application_secrets");
            entity.HasKey(secret => secret.Id);
            entity.Property(secret => secret.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(secret => secret.ApplicationId).HasColumnName("application_id");
            entity.Property(secret => secret.Hash).HasColumnName("hash").IsRequired();
            entity.Property(secret => secret.Suffix).HasColumnName("suffix").IsRequired();
            entity.Property(secret => secret.CreatedAt).HasColumnName("created_at");
            entity.Property(secret => secret.ExpiresAt).HasColumnName("expires_at");
            entity.Property(secret => secret.RevokedAt).HasColumnName("revoked_at");
            entity.Property(secret => secret.LastUsedAt).HasColumnName("last_used_at");

            // Restrict: a aplicação não é excluída (D3), e um DELETE por engano não leva os segredos
            // em silêncio.
            entity.HasOne<ExternalApplication>().WithMany()
                .HasForeignKey(secret => secret.ApplicationId).OnDelete(DeleteBehavior.Restrict);

            // O emissor acha o segredo pelo hash (D4), sem percorrer os da aplicação.
            entity.HasIndex(secret => secret.Hash).IsUnique();
            entity.HasIndex(secret => secret.ApplicationId);
        });

        // Os agentes liberados para cada aplicação (design.md da change agentes-por-aplicacao, D5). Um
        // vínculo por par; a lista de operações nunca vazia, também no banco, para um UPDATE por fora da
        // rota não deixar um vínculo que libera nada e parece liberar. Restrict para a aplicação, que não
        // se exclui; Cascade para o agente, como a2a_tasks, para o dia em que houver exclusão de agente.
        modelBuilder.Entity<ExternalApplicationAgent>(entity =>
        {
            entity.ToTable("external_application_agents", table =>
                table.HasCheckConstraint("CK_external_application_agents_operations", "cardinality(operations) > 0"));
            entity.HasKey(link => new { link.ApplicationId, link.AgentId });
            entity.Property(link => link.ApplicationId).HasColumnName("application_id");
            entity.Property(link => link.AgentId).HasColumnName("agent_id");
            entity.Property(link => link.Operations).HasColumnName("operations").HasColumnType("text[]").IsRequired();
            entity.Property(link => link.GrantedAt).HasColumnName("granted_at");
            entity.Property(link => link.UpdatedAt).HasColumnName("updated_at");
            entity.HasOne<ExternalApplication>().WithMany()
                .HasForeignKey(link => link.ApplicationId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Agent>().WithMany()
                .HasForeignKey(link => link.AgentId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(link => link.AgentId);
        });
    }
}
