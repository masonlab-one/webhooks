#if !NET11_0_OR_GREATER
using Microsoft.EntityFrameworkCore;
using Testcontainers.MySql;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore.Tests;

/// <summary>MySQL, on .NET 10 only until the provider supports .NET 11; MYSQL_IMAGE overrides the image (default mysql:9.7).</summary>
public sealed class MySqlFixture : DatabaseFixture
{
    private MySqlContainer? _container;

    public override void Configure(DbContextOptionsBuilder options) => options.UseMySQL(_container!.GetConnectionString());

    protected override async ValueTask StopAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    protected override async Task StartAsync()
    {
        _container = new MySqlBuilder(Image("MYSQL_IMAGE", "mysql:9.7")).Build();
        await _container.StartAsync();
    }
}
#endif
