using Domain.Entities;
using Domain.Events;
using FluentAssertions;
using Infrastructure.BackgroundJobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;
using UnitTests.Infra.Fixture;

namespace UnitTests.Integration;

[Collection("SqlServer")]
public class ConsolidationJobTests
{
    private readonly SqlServerFixture _fixture;

    public ConsolidationJobTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ProcessOutbox_ShouldConsolidateCreditsAndDebits()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        await using (var context = _fixture.CreateContext())
        {
            var transactions = new[]
            {
            new Transaction(100m, "CREDIT", "Crédito 1"),
            new Transaction(20m, "DEBIT", "Débito 1"),
            new Transaction(150m, "CREDIT", "Crédito 2"),
            new Transaction(10m, "DEBIT", "Débito 2")
        };

            foreach (var transaction in transactions)
            {
                await context.Transactions.AddAsync(transaction);

                var @event = new TransactionCreatedEvent(
                    transaction.Id,
                    transaction.Amount,
                    transaction.Type,
                    transaction.CreatedAt);

                await context.OutboxMessages.AddAsync(
                    new OutboxMessage(
                        nameof(TransactionCreatedEvent),
                        JsonSerializer.Serialize(@event)));
            }

            await context.SaveChangesAsync();
        }

        await using (var context = _fixture.CreateContext())
        {
            var job = new ConsolidationJob(
                context,
                NullLogger<ConsolidationJob>.Instance);

            // Act
            await job.ProcessOutboxMessagesAsync(
                CancellationToken.None);
        }

        // Assert
        await using (var context = _fixture.CreateContext())
        {
            var balance = await context.DailyBalances
                .SingleAsync();

            balance.TotalCredit.Should().Be(250m);
            balance.TotalDebit.Should().Be(30m);
            balance.TransactionCount.Should().Be(4);
            balance.Balance.Should().Be(220m);
        }
    }

    [Fact]
    public async Task ProcessOutbox_ShouldNotDuplicateAlreadyConsolidatedTransaction()
    {
        // Arrange
        await _fixture.ResetDatabaseAsync();

        var context = _fixture.Context;

        var transaction = new Transaction(
            100m,
            "CREDIT",
            "Crédito");

        await context.Transactions.AddAsync(transaction);

        var @event = new TransactionCreatedEvent(
            transaction.Id,
            transaction.Amount,
            transaction.Type,
            transaction.CreatedAt);

        var message = new OutboxMessage(
            nameof(TransactionCreatedEvent),
            System.Text.Json.JsonSerializer.Serialize(@event));

        await context.OutboxMessages.AddAsync(message);

        await context.SaveChangesAsync();

        var job = new ConsolidationJob(
            context,
            NullLogger<ConsolidationJob>.Instance);

        // Primeiro processamento
        await job.ProcessOutboxMessagesAsync(
            CancellationToken.None);

        var firstBalance = await context.DailyBalances
            .SingleAsync();

        // Simula redelivery da mesma mensagem
        await context.Database.ExecuteSqlRawAsync(
            """
        UPDATE OutboxMessage
        SET ProcessedAt = NULL
        WHERE Id = {0}
        """,
            message.Id);

        context.ChangeTracker.Clear();

        // Act
        await job.ProcessOutboxMessagesAsync(
            CancellationToken.None);

        // Assert
        var finalBalance = await context.DailyBalances
            .SingleAsync();

        finalBalance.TotalCredit.Should().Be(100m);
        finalBalance.TotalDebit.Should().Be(0m);
        finalBalance.TransactionCount.Should().Be(1);
        finalBalance.Balance.Should().Be(100m);
    }
}