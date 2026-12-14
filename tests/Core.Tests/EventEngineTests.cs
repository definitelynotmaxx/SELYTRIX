using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Selytrix.Core.Events;
using Selytrix.Domain.Entities;
using Selytrix.Domain.Enums;
using Selytrix.Domain.Interfaces;
using Selytrix.Infrastructure.Persistence;
using Xunit;
using UpdatesHub = Selytrix.Core.Realtime.UpdatesHub;

namespace Core.Tests;

/// <summary>Event engine behaviour: dedup, escalation, recovery detection (PART 17).</summary>
public class EventEngineTests
{
    private static (EventEngine Engine, EfEventRepository Repo) CreateEngine()
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<SelytrixDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;
        var db = new SelytrixDbContext(options);
        db.Database.OpenConnection();
        db.Database.EnsureCreated();
        var repo = new EfEventRepository(db);
        var engine = new EventEngine(repo, new Mock<IHubContext<UpdatesHub>>().Object, NullLogger<EventEngine>.Instance);
        return (engine, repo);
    }

    private static EventCandidate Candidate(string key, Severity severity = Severity.Critical, string title = "SSO down") =>
        new(Guid.NewGuid(), key, severity, "monitor64", title, "test problem");

    [Fact]
    public async Task RaiseOrUpdate_DeduplicatesSameKey()
    {
        var (engine, repo) = CreateEngine();

        await engine.RaiseOrUpdateAsync(Candidate("m64:sso:down"));
        await engine.RaiseOrUpdateAsync(Candidate("m64:sso:down"));
        await engine.RaiseOrUpdateAsync(Candidate("m64:sso:down"));

        var all = await repo.QueryAsync(new EventQuery(Take: 100));
        var open = all.Where(e => e.Status != EventStatus.Resolved).ToList();
        Assert.Single(open);
        Assert.Equal("m64:sso:down", open[0].DeduplicationKey);
    }

    [Fact]
    public async Task RaiseOrUpdate_EscalatesSeverity()
    {
        var (engine, repo) = CreateEngine();

        var evt = await engine.RaiseOrUpdateAsync(Candidate("k", Severity.Warning, "CPU high"));
        Assert.Equal(Severity.Warning, evt.Severity);

        var escalated = await engine.RaiseOrUpdateAsync(Candidate("k", Severity.Critical, "CPU critical"));
        Assert.Equal(Severity.Critical, escalated.Severity);
    }

    [Fact]
    public async Task ResolveMissing_ResolvesRecoveredProblem()
    {
        var (engine, repo) = CreateEngine();

        await engine.RaiseOrUpdateAsync(Candidate("m64:a"));
        await engine.RaiseOrUpdateAsync(Candidate("m64:b"));

        // Only "b" is still active: "a" must be resolved (recovery detection).
        var resolved = await engine.ResolveMissingAsync("monitor64", new HashSet<string> { "m64:b" });

        Assert.Equal(1, resolved);
        var events = await repo.QueryAsync(new EventQuery(Take: 100));
        Assert.Contains(events, e => e.DeduplicationKey == "m64:a" && e.Status == EventStatus.Resolved && e.ResolvedAt is not null);
        Assert.Contains(events, e => e.DeduplicationKey == "m64:b" && e.Status == EventStatus.Open);
    }

    [Fact]
    public async Task RaiseOrUpdate_DropsAcknowledgementOnCriticalEscalation()
    {
        var (engine, repo) = CreateEngine();

        await engine.RaiseOrUpdateAsync(Candidate("k", Severity.Warning));
        var evt = (await repo.QueryAsync(new EventQuery(Take: 10))).Single();
        evt.Status = EventStatus.Acknowledged;
        evt.AcknowledgedAt = DateTimeOffset.UtcNow;
        await repo.SaveChangesAsync();

        var updated = await engine.RaiseOrUpdateAsync(Candidate("k", Severity.Critical));

        Assert.Equal(EventStatus.Open, updated.Status);
        Assert.Null(updated.AcknowledgedAt);
    }

    [Fact]
    public async Task RaiseOrUpdate_RecordsHistory()
    {
        var (engine, repo) = CreateEngine();

        await engine.RaiseOrUpdateAsync(Candidate("k"));

        var evt = (await repo.QueryAsync(new EventQuery(Take: 10))).Single();
        var history = await repo.GetHistoryAsync(evt.Id);
        Assert.Contains(history, h => h.NewStatus == EventStatus.Open && h.PreviousStatus is null);
    }

    [Fact]
    public async Task SeverityMapping_IsOrderedCriticalFirst()
    {
        // Status pill queue priority depends on the numeric order of Severity.
        Assert.True(Severity.Critical < Severity.High);
        Assert.True(Severity.High < Severity.Warning);
        Assert.True(Severity.Warning < Severity.Information);
        Assert.True(Severity.Information < Severity.Resolved);
        await Task.CompletedTask;
    }
}
