using Application.Interfaces;
using Domain.Events;
using Microsoft.Extensions.Logging;
using Domain.Entities;
using Hangfire;
using Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Infrastructure.BackgroundJobs;

public class ConsolidationJob : IConsolidationJob
{
    private readonly AppDbContext _context;
    private readonly ILogger<ConsolidationJob> _logger;

    private const int BatchSize = 100;
    private const int MaxRetries = 3;

    public ConsolidationJob(AppDbContext context, ILogger<ConsolidationJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    [AutomaticRetry(Attempts = 3, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public async Task ProcessOutboxMessagesAsync(CancellationToken ct)
    {
        var messages = await _context
            .Set<OutboxMessage>()
            .AsTracking()
            .Where(x => x.ProcessedAt == null)
            .OrderBy(x => x.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (messages.Count == 0)
        {
            _logger.LogDebug("Nenhuma mensagem pendente no Outbox.");
            return;
        }

        _logger.LogInformation("Encontradas {Count} mensagens pendentes no Outbox.", messages.Count);

        var processed = 0;
        var failed = 0;

        foreach (var message in messages)
        {
            try
            {
                await ProcessOutboxMessageAsync(message.Id, ct);
                processed++;
            }
            catch (Exception ex)
            {
                failed++;

                _logger.LogError(ex, "Erro ao processar mensagem {MessageId}.", message.Id);
            }
        }

        _logger.LogInformation("Processamento do Outbox finalizado. Sucesso: {Processed}. Falhas: {Failed}.", processed, failed);
    }

    private async Task ProcessOutboxMessageAsync(Guid messageId, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxRetries; attempt++)
        {
            try
            {
                await ProcessOutboxMessageInternalAsync(messageId, ct);
                return;
            }
            catch (DbUpdateConcurrencyException ex)
                when (attempt < MaxRetries)
            {
                _logger.LogWarning(
                    ex,
                    "Conflito de concorrência para mensagem {MessageId}. " +
                    "Tentativa {Attempt}/{MaxRetries}.",
                    messageId,
                    attempt,
                    MaxRetries);

                _context.ChangeTracker.Clear();

                await Task.Delay(TimeSpan.FromMilliseconds(100 * attempt), ct);
            }
        }

        await ProcessOutboxMessageInternalAsync(messageId, ct);
    }

    private async Task ProcessOutboxMessageInternalAsync(Guid messageId, CancellationToken ct)
    {
        var strategy = _context.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            await using var dbTransaction =
                await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);

            try
            {
                var message = await _context
                    .Set<OutboxMessage>()
                    .AsTracking()
                    .FirstOrDefaultAsync(x => x.Id == messageId, ct);

                if (message == null)
                {
                    _logger.LogWarning("Mensagem {MessageId} não encontrada.", messageId);

                    await dbTransaction.CommitAsync(ct);
                    return;
                }

                if (message.ProcessedAt.HasValue)
                {
                    await dbTransaction.CommitAsync(ct);
                    return;
                }

                if (message.Type != nameof(TransactionCreatedEvent))
                {
                    _logger.LogWarning("Tipo de mensagem desconhecido: {Type}. MessageId: {MessageId}", message.Type, messageId);

                    message.MarkAsProcessed();

                    await _context.SaveChangesAsync(ct);
                    await dbTransaction.CommitAsync(ct);

                    return;
                }

                var @event = JsonSerializer.Deserialize<TransactionCreatedEvent>(message.Payload);

                if (@event == null)
                {
                    throw new JsonException($"Não foi possível desserializar a mensagem {messageId}.");
                }

                if (!IsValidEvent(@event))
                {
                    throw new InvalidOperationException($"Evento inválido para a mensagem {messageId}.");
                }

                var transaction = await _context.Transactions
                    .FromSqlRaw(
                        """
                            SELECT *
                            FROM Transactions WITH (UPDLOCK, ROWLOCK)
                            WHERE Id = {0}
                        """,
                        @event.TransactionId)
                    .AsTracking()
                    .FirstOrDefaultAsync(ct);

                if (transaction == null)
                {
                    throw new InvalidOperationException($"Transação {@event.TransactionId} não encontrada.");
                }

                if (transaction.ConsolidatedAt.HasValue)
                {
                    message.MarkAsProcessed();

                    await _context.SaveChangesAsync(ct);
                    await dbTransaction.CommitAsync(ct);

                    return;
                }

                ValidateTransaction(transaction);

                var targetDate = transaction.CreatedAt.Date;

                var dailyBalance = await _context.DailyBalances
                    .FromSqlRaw(
                        """
                            SELECT *
                            FROM DailyBalances WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                            WHERE Date = {0}
                        """,
                        targetDate)
                    .AsTracking()
                    .FirstOrDefaultAsync(ct);

                if (dailyBalance == null)
                {
                    dailyBalance = CreateDailyBalance(transaction);

                    await _context.DailyBalances.AddAsync(dailyBalance,ct);
                }
                else
                {
                    UpdateDailyBalance(dailyBalance, transaction);
                }

                transaction.MarkAsConsolidated();

                message.MarkAsProcessed();

                await _context.SaveChangesAsync(ct);
                await dbTransaction.CommitAsync(ct);

                _logger.LogInformation("Mensagem {MessageId} processada. " + "TransactionId: {TransactionId}.", messageId, transaction.Id);
            }
            catch
            {
                await dbTransaction.RollbackAsync(ct);
                _context.ChangeTracker.Clear();
                throw;
            }
        });
    }


    public async Task ProcessTransactionAsync(Guid transactionId, CancellationToken ct)
    {
        var strategy = _context.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            await using var dbTransaction =
                await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);

            try
            {
                await dbTransaction.CommitAsync(ct);
            }
            catch
            {
                await dbTransaction.RollbackAsync(ct);
                _context.ChangeTracker.Clear();
                throw;
            }
        });
    }

    private static DailyBalance CreateDailyBalance(Transaction transaction)
    {
        return transaction.Type switch
        {
            "CREDIT" => new DailyBalance(transaction.CreatedAt.Date, transaction.Amount, 0),

            "DEBIT" => new DailyBalance(transaction.CreatedAt.Date, 0, transaction.Amount),

            _ => throw new InvalidOperationException($"Tipo de transação inválido: {transaction.Type}")
        };
    }

    private static void UpdateDailyBalance(DailyBalance dailyBalance, Transaction transaction)
    {
        switch (transaction.Type)
        {
            case "CREDIT":
                dailyBalance.AddCredit(transaction.Amount);
                break;

            case "DEBIT":
                dailyBalance.AddDebit(transaction.Amount);
                break;

            default:
                throw new InvalidOperationException($"Tipo de transação inválido: {transaction.Type}");
        }
    }

    private static void ValidateTransaction(Transaction transaction)
    {
        if (transaction.Amount <= 0)
        {
            throw new InvalidOperationException($"Valor inválido: {transaction.Amount}");
        }

        if (!IsValidTransactionType(transaction.Type))
        {
            throw new InvalidOperationException($"Tipo de transação inválido: {transaction.Type}");
        }
    }

    private static bool IsValidTransactionType(string type)
    {
        return type == "CREDIT" || type == "DEBIT";
    }

    private static bool IsValidEvent(TransactionCreatedEvent @event)
    {
        return @event.TransactionId != Guid.Empty &&
               @event.Amount > 0 &&
               IsValidTransactionType(@event.Type) &&
               @event.CreatedAt != default;
    }
}
