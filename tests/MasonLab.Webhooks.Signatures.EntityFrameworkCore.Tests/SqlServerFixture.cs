using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore.Tests;

/// <summary>SQL Server; SQLSERVER_IMAGE overrides the image (default 2025-latest).</summary>
public sealed class SqlServerFixture : DatabaseFixture
{
    private MsSqlContainer? _container;

    public override void Configure(DbContextOptionsBuilder options) => options.UseSqlServer(new SqlConnectionStringBuilder(_container!.GetConnectionString()) { InitialCatalog = "webhooks" }.ConnectionString);

    protected override async ValueTask StopAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    protected override async Task StartAsync()
    {
        _container = new MsSqlBuilder(Image("SQLSERVER_IMAGE", "mcr.microsoft.com/mssql/server:2025-latest")).Build();
        await _container.StartAsync();
    }
}
