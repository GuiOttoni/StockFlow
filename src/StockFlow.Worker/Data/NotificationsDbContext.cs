using Microsoft.EntityFrameworkCore;

namespace StockFlow.Worker.Data;

/// <summary>
/// Deliberately minimal — no migrations here. The "notifications" table is owned and
/// migrated by StockFlow.Api; this context just knows enough about its shape to insert
/// rows into it from the consumer side, in the same Postgres database.
/// </summary>
public sealed class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Notification>(e =>
        {
            e.ToTable("Notifications");
            e.HasKey(n => n.Id);
            e.Property(n => n.Sku).HasMaxLength(64).IsRequired();
            e.Property(n => n.Message).HasMaxLength(500).IsRequired();
        });
    }
}

public sealed class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
