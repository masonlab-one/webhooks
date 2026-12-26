using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore.Tests;

/// <summary>PostgreSQL; POSTGRES_IMAGE overrides the image (default postgres:19).</summary>
public sealed class PostgreSqlFixture : DatabaseFixture
{
    private PostgreSqlContainer? _container;

    public override void Configure(DbContextOptionsBuilder options) => options.UseNpgsql(_container!.GetConnectionString());

    protected override async ValueTask StopAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    protected override async Task StartAsync()
    {
        _container = new PostgreSqlBuilder(Image("POSTGRES_IMAGE", "postgres:19")).WithDatabase("webhooks").Build();
        await _container.StartAsync();
    }
}
