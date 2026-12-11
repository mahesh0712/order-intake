using HTC.OrderIntakeAPI.Models.Core;
using Microsoft.EntityFrameworkCore;

namespace HTC.OrderIntakeAPI.Services;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<OrderEntity> Orders => Set<OrderEntity>();
    public DbSet<ProcessedMessageEntity> ProcessedMessages => Set<ProcessedMessageEntity>();
    public DbSet<DecisionOutboxEntity> DecisionOutbox => Set<DecisionOutboxEntity>();
    public DbSet<ProcessingErrorEntity> ProcessingErrors => Set<ProcessingErrorEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OrderEntity>().HasKey(order => order.OrderId);
        modelBuilder.Entity<OrderEntity>().HasIndex(order => new
        {
            order.StoreId,
            order.ShipDate,
            order.Accepted
        });

        modelBuilder.Entity<ProcessedMessageEntity>().HasKey(message => message.MessageId);
        modelBuilder.Entity<DecisionOutboxEntity>().HasKey(message => message.MessageId);
        modelBuilder.Entity<ProcessingErrorEntity>().HasKey(error => error.MessageId);
    }
}
