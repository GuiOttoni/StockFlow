using Microsoft.EntityFrameworkCore;
using StockFlow.Api.Entities;

namespace StockFlow.Api.Data;

public sealed class StockFlowDbContext(DbContextOptions<StockFlowDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).HasMaxLength(256).IsRequired();
            e.Property(u => u.PasswordHash).IsRequired();
        });

        modelBuilder.Entity<Product>(e =>
        {
            e.HasIndex(p => p.Sku).IsUnique();
            e.Property(p => p.Sku).HasMaxLength(64).IsRequired();
            e.Property(p => p.Name).HasMaxLength(200).IsRequired();
            e.Property(p => p.Price).HasColumnType("numeric(12,2)");
        });

        modelBuilder.Entity<StockMovement>(e =>
        {
            e.HasOne(m => m.Product)
                .WithMany(p => p.Movements)
                .HasForeignKey(m => m.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
            e.Property(m => m.Type).HasConversion<string>().HasMaxLength(8);
        });

        modelBuilder.Entity<Notification>(e =>
        {
            e.Property(n => n.Sku).HasMaxLength(64).IsRequired();
            e.Property(n => n.Message).HasMaxLength(500).IsRequired();
        });
    }
}
