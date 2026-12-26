using Microsoft.EntityFrameworkCore;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore.Tests;

public sealed class SqliteFixture : DatabaseFixture
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"webhooks-{Guid.NewGuid():N}.db");

    public override void Configure(DbContextOptionsBuilder options) => options.UseSqlite($"Data Source={_path};Pooling=False");

    protected override ValueTask StopAsync()
    {
        File.Delete(_path);
        return ValueTask.CompletedTask;
    }

    protected override Task StartAsync() => Task.CompletedTask;
}
