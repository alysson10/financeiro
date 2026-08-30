using Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace UnitTests.Infra.Fixture;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer =
        new MsSqlBuilder()
            .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
            .WithPassword("Your_strong_password123!")
            .Build();

    public AppDbContext Context { get; private set; } = null!;

    public string ConnectionString =>
        _sqlServer.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _sqlServer.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(
                ConnectionString,
                sql =>
                {
                    sql.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(5),
                        errorNumbersToAdd: null);
                })
            .Options;

        Context = new AppDbContext(options);

        await Context.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await Context.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        await using var context = CreateContext();
        await Context.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM OutboxMessage;
            DELETE FROM Transactions;
            DELETE FROM DailyBalances;
            """);
    }

    public AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(
                ConnectionString,
                sql => sql.EnableRetryOnFailure())
            .Options;

        return new AppDbContext(options);
    }
}