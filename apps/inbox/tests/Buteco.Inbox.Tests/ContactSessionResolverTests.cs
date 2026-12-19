using Buteco.Inbox.Channels.Entities;
using Buteco.Inbox.Contacts;
using Buteco.Inbox.Contacts.Entities;
using Buteco.Inbox.Infrastructure;
using Buteco.Inbox.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Buteco.Inbox.Tests;

public class ContactSessionResolverTests(InboxFactoryFixture factory) : IClassFixture<InboxFactoryFixture>
{
    [Fact]
    public async Task FindOrCreateSessionAsync_FirstCall_CreatesContactAndSession()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var session = await ResolveAsync(channelId, externalId);

        Assert.NotEqual(Guid.Empty, session.Id);
        Assert.False(string.IsNullOrWhiteSpace(session.ContextId));

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = await dbContext.Contacts.AsNoTracking()
            .SingleAsync(c => c.ChannelId == channelId && c.ExternalId == externalId);
        Assert.Equal(contact.Id, session.ContactId);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_WithinTimeout_ReusesSessionAndUpdatesLastActivityAt()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var first = await ResolveAsync(channelId, externalId);
        var second = await ResolveAsync(channelId, externalId);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.ContextId, second.ContextId);
        Assert.True(second.LastActivityAt >= first.LastActivityAt);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_AfterTimeout_CreatesNewSessionForSameContact()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var first = await ResolveAsync(channelId, externalId);

        // Simula o timeout de inatividade sem IClock/TimeProvider (não
        // existe nenhuma abstração de relógio no projeto) — mesmo mecanismo
        // de ConversationHistoryTests (apps/workers): backdate direto via
        // SQL, não toca o relógio da aplicação (design.md, Decision 3).
        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE sessions SET "LastActivityAt" = {DateTimeOffset.UtcNow.AddHours(-2)} WHERE "Id" = {first.Id}""");
        }

        var second = await ResolveAsync(channelId, externalId);

        Assert.NotEqual(first.Id, second.Id);
        Assert.NotEqual(first.ContextId, second.ContextId);
        Assert.Equal(first.ContactId, second.ContactId);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_SameChannelAndExternalId_AlwaysResolvesToSameContact()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var first = await ResolveAsync(channelId, externalId);
        var second = await ResolveAsync(channelId, externalId);
        var third = await ResolveAsync(channelId, externalId);

        Assert.Equal(first.ContactId, second.ContactId);
        Assert.Equal(first.ContactId, third.ContactId);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contactCount = await dbContext.Contacts
            .CountAsync(c => c.ChannelId == channelId && c.ExternalId == externalId);
        Assert.Equal(1, contactCount);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_SameExternalIdDifferentChannel_ResolvesToDistinctContacts()
    {
        var channelIdA = await CreateChannelAsync();
        var channelIdB = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var sessionA = await ResolveAsync(channelIdA, externalId);
        var sessionB = await ResolveAsync(channelIdB, externalId);

        Assert.NotEqual(sessionA.ContactId, sessionB.ContactId);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_FirstCall_PersistsMetadataOnContact()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();
        var metadata = new Dictionary<string, string> { ["phone"] = "5511999999999" };

        var session = await ResolveAsync(channelId, externalId, metadata);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = await dbContext.Contacts.AsNoTracking().SingleAsync(c => c.Id == session.ContactId);
        Assert.Equal(metadata, contact.Metadata);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_SubsequentCall_DoesNotOverwritePersistedMetadata()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();
        var originalMetadata = new Dictionary<string, string> { ["phone"] = "5511999999999" };

        var first = await ResolveAsync(channelId, externalId, originalMetadata);
        var second = await ResolveAsync(channelId, externalId, new Dictionary<string, string> { ["phone"] = "5511888888888" });

        Assert.Equal(first.ContactId, second.ContactId);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = await dbContext.Contacts.AsNoTracking().SingleAsync(c => c.Id == second.ContactId);
        Assert.Equal(originalMetadata, contact.Metadata);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_ConcurrentCallsSamePair_ResolveToSameContactWithoutDuplicatingContact()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        // Cada chamada usa seu próprio scope/DbContext (mesmo mecanismo de
        // AppDbContext Scoped da aplicação real) para gerar concorrência
        // de verdade contra o Postgres do Testcontainers, exercitando o
        // retry-as-find sobre a violação de unique constraint (design.md,
        // Decision 7).
        var sessions = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ResolveAsync(channelId, externalId)));

        var distinctContactIds = sessions.Select(session => session.ContactId).Distinct().ToList();
        Assert.Single(distinctContactIds);
    }

    /// <summary>
    /// O Contact desta chamada perde a corrida para um rival gravado entre a leitura e o
    /// INSERT, e o nome exibido desta chamada é o que fica.
    /// </summary>
    /// <remarks>
    /// Guarda do detach do Contact no 23505 (<c>ContactSessionResolver.FindOrCreateContactAsync</c>,
    /// change guardas-fracos-e-prazo-do-debounce, #387, D3). Sem o detach, o INSERT do
    /// Contact perdedor se repete no <c>SaveChanges</c> da Session, cai no <c>catch</c> de
    /// <c>FindOrCreateSessionAsync</c>, e ele desanexa Added <b>e Modified</b>: o
    /// <c>UpdateDisplayName</c> no Contact vencedor se perde junto, e Contact e Session
    /// continuam únicos. É o único efeito observável, e nenhum outro caso o afirma. A
    /// corrida é forçada por um interceptor do caso, e não deixada ao acaso: na corrida
    /// real, não se sabe qual chamada perde.
    /// </remarks>
    [Fact]
    public async Task FindOrCreateSessionAsync_ContactCreatedBetweenReadAndInsert_KeepsThisCallsDisplayName()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        string connectionString;
        using (var scope = factory.Services.CreateScope())
        {
            connectionString = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;
        }

        var rival = new RivalContactInterceptor(factory.Services, channelId, externalId, "Rival");
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .AddInterceptors(rival)
            .Options;

        Session session;
        await using (var dbContext = new AppDbContext(options))
        {
            var resolver = new ContactSessionResolver(dbContext, Microsoft.Extensions.Options.Options.Create(new SessionOptions()));
            session = await resolver.FindOrCreateSessionAsync(
                channelId, externalId, new Dictionary<string, string>(), "Desta chamada", CancellationToken.None);
        }

        Assert.Equal(1, rival.Fired);

        using var readScope = factory.Services.CreateScope();
        var readContext = readScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = Assert.Single(await readContext.Contacts.AsNoTracking()
            .Where(c => c.ChannelId == channelId && c.ExternalId == externalId)
            .ToListAsync());
        Assert.Equal("Desta chamada", contact.DisplayName);
        Assert.Equal(contact.Id, session.ContactId);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_ConcurrentCallsNewPair_ResolveToSingleSession()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        // Mesma concorrência real do teste acima, mas verificando a
        // Session diretamente — não só o Contact. Reproduz a corrida de
        // inbox-session-indice-unico: sem o índice único parcial em
        // sessions.ContactId, 8 chamadas verdadeiramente concorrentes para
        // o mesmo Contact novo geravam de 3 a 8 Session distintas (medido
        // na exploração/proposal.md desta change).
        var sessions = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ResolveAsync(channelId, externalId)));

        var distinctSessionIds = sessions.Select(session => session.Id).Distinct().ToList();
        Assert.Single(distinctSessionIds);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_ConcurrentCallsAfterTimeout_ResolveToSingleNewSessionAndClosesThePrevious()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var first = await ResolveAsync(channelId, externalId);

        // Backdate a Session existente para além do timeout — mesmo
        // mecanismo de FindOrCreateSessionAsync_AfterTimeout_CreatesNewSessionForSameContact.
        // Duas chamadas concorrentes decidem "expirou" ao mesmo tempo:
        // força o caminho de Close() + Add() na mesma tentativa, e o
        // catch/detach de Added E Modified na retentativa perdedora (ver
        // design.md, "Tratamento da violação").
        using (var scope = factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE sessions SET "LastActivityAt" = {DateTimeOffset.UtcNow.AddHours(-2)} WHERE "Id" = {first.Id}""");
        }

        var sessions = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ResolveAsync(channelId, externalId)));

        var distinctSessionIds = sessions.Select(session => session.Id).Distinct().ToList();
        var newSessionId = Assert.Single(distinctSessionIds);
        Assert.NotEqual(first.Id, newSessionId);

        using var verifyScope = factory.Services.CreateScope();
        var verifyDbContext = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var previous = await verifyDbContext.Sessions.AsNoTracking().SingleAsync(s => s.Id == first.Id);
        Assert.NotNull(previous.ClosedAt);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_FirstCall_PersistsDisplayName()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var session = await ResolveAsync(channelId, externalId, new Dictionary<string, string>(), displayName: "Maria");

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = await dbContext.Contacts.AsNoTracking().SingleAsync(c => c.Id == session.ContactId);
        Assert.Equal("Maria", contact.DisplayName);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_FirstCall_WithoutDisplayName_PersistsNull()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var session = await ResolveAsync(channelId, externalId);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = await dbContext.Contacts.AsNoTracking().SingleAsync(c => c.Id == session.ContactId);
        Assert.Null(contact.DisplayName);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_SubsequentCall_UpdatesDisplayNameToNewValue()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var first = await ResolveAsync(channelId, externalId, new Dictionary<string, string>(), displayName: "Maria");
        await ResolveAsync(channelId, externalId, new Dictionary<string, string>(), displayName: "Maria Silva");

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = await dbContext.Contacts.AsNoTracking().SingleAsync(c => c.Id == first.ContactId);
        Assert.Equal("Maria Silva", contact.DisplayName);
    }

    [Fact]
    public async Task FindOrCreateSessionAsync_SubsequentCallWithoutDisplayName_DoesNotOverwritePersistedValue()
    {
        var channelId = await CreateChannelAsync();
        var externalId = UniqueExternalId();

        var first = await ResolveAsync(channelId, externalId, new Dictionary<string, string>(), displayName: "Maria");
        await ResolveAsync(channelId, externalId, new Dictionary<string, string>(), displayName: null);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var contact = await dbContext.Contacts.AsNoTracking().SingleAsync(c => c.Id == first.ContactId);
        Assert.Equal("Maria", contact.DisplayName);
    }

    private Task<Session> ResolveAsync(Guid channelId, string externalId) =>
        ResolveAsync(channelId, externalId, new Dictionary<string, string>());

    private Task<Session> ResolveAsync(Guid channelId, string externalId, IReadOnlyDictionary<string, string> contactMetadata) =>
        ResolveAsync(channelId, externalId, contactMetadata, displayName: null);

    private async Task<Session> ResolveAsync(
        Guid channelId, string externalId, IReadOnlyDictionary<string, string> contactMetadata, string? displayName)
    {
        using var scope = factory.Services.CreateScope();
        var resolver = scope.ServiceProvider.GetRequiredService<IContactSessionResolver>();
        return await resolver.FindOrCreateSessionAsync(channelId, externalId, contactMetadata, displayName, CancellationToken.None);
    }

    private static string UniqueExternalId() => $"+5511{Guid.NewGuid():N}"[..15];

    private async Task<Guid> CreateChannelAsync()
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var channel = new Channel("test-channel", $"Canal {Guid.NewGuid()}", "irrelevante-nesta-fatia", Guid.NewGuid());
        dbContext.Channels.Add(channel);
        await dbContext.SaveChangesAsync();
        return channel.Id;
    }

    /// <summary>
    /// No primeiro <c>SaveChanges</c> com um Contact Added, grava por outro escopo da
    /// fixture o Contact rival do mesmo canal e <c>ExternalId</c>, e o INSERT desta
    /// chamada cai no 23505. Dispara uma vez só.
    /// </summary>
    private sealed class RivalContactInterceptor(
        IServiceProvider services, Guid channelId, string externalId, string displayName) : SaveChangesInterceptor
    {
        private int _fired;

        public int Fired => Volatile.Read(ref _fired);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var addsContact = eventData.Context!.ChangeTracker.Entries<Contact>().Any(entry => entry.State == EntityState.Added);
            if (addsContact && Interlocked.CompareExchange(ref _fired, 1, 0) == 0)
            {
                using var scope = services.CreateScope();
                var other = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                other.Contacts.Add(new Contact(channelId, externalId, new Dictionary<string, string>(), displayName));
                await other.SaveChangesAsync(cancellationToken);
            }

            return result;
        }
    }
}
