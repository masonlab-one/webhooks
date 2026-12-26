using Microsoft.EntityFrameworkCore;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore.Tests;

public sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddWebhookDeliveries();
}
