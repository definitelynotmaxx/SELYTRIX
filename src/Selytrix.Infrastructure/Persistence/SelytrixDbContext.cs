using Selytrix.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Selytrix.Infrastructure.Persistence;

/// <summary>EF Core database context for the SELYTRIX Core (SQLite).</summary>
public class SelytrixDbContext : DbContext
{
    public SelytrixDbContext(DbContextOptions<SelytrixDbContext> options) : base(options) { }

    public DbSet<Integration> Integrations => Set<Integration>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<EventEntity> Events => Set<EventEntity>();
    public DbSet<EventHistoryEntry> EventHistory => Set<EventHistoryEntry>();
    public DbSet<HealthcheckSnapshot> HealthcheckSnapshots => Set<HealthcheckSnapshot>();
    public DbSet<MetricSnapshot> MetricSnapshots => Set<MetricSnapshot>();
    public DbSet<SyncState> SyncStates => Set<SyncState>();
    public DbSet<ClientRegistry> ClientRegistry => Set<ClientRegistry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Integration>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.BaseUrl).HasMaxLength(500);
            e.Property(x => x.SecretReference).HasMaxLength(200);
            e.Property(x => x.LastError).HasMaxLength(4000);
            e.HasIndex(x => new { x.Type, x.Name });
        });

        modelBuilder.Entity<Resource>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ExternalId).HasMaxLength(200);
            e.Property(x => x.Name).HasMaxLength(300);
            e.Property(x => x.ResourceType).HasMaxLength(64);
            e.Property(x => x.MetadataJson).HasMaxLength(16000);
            e.HasIndex(x => new { x.IntegrationId, x.ExternalId }).IsUnique();
            e.HasIndex(x => x.ResourceType);
        });

        modelBuilder.Entity<EventEntity>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.DeduplicationKey).HasMaxLength(300);
            e.Property(x => x.ExternalEventId).HasMaxLength(200);
            e.Property(x => x.Category).HasMaxLength(64);
            e.Property(x => x.Title).HasMaxLength(500);
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.RawMetadataJson).HasMaxLength(16000);
            e.HasIndex(x => x.DeduplicationKey);
            e.HasIndex(x => new { x.Status, x.Severity });
            e.HasIndex(x => x.LastSeenAt);
        });

        modelBuilder.Entity<EventHistoryEntry>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Reason).HasMaxLength(500);
            e.HasIndex(x => x.EventId);
        });

        modelBuilder.Entity<HealthcheckSnapshot>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ExternalCheckId).HasMaxLength(200);
            e.Property(x => x.Name).HasMaxLength(300);
            e.Property(x => x.Status).HasMaxLength(32);
            e.HasIndex(x => x.ExternalCheckId);
            e.HasIndex(x => x.SampledAt);
        });

        modelBuilder.Entity<MetricSnapshot>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.MetricName).HasMaxLength(120);
            e.Property(x => x.Unit).HasMaxLength(16);
            e.HasIndex(x => new { x.MetricName, x.RecordedAt });
            e.HasIndex(x => x.RecordedAt);
        });

        modelBuilder.Entity<SyncState>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Endpoint).HasMaxLength(200);
            e.Property(x => x.LastError).HasMaxLength(4000);
            e.Property(x => x.LastCursor).HasMaxLength(500);
            e.HasIndex(x => new { x.IntegrationId, x.Endpoint }).IsUnique();
        });

        modelBuilder.Entity<ClientRegistry>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.ClientName).HasMaxLength(200);
        });
    }
}
