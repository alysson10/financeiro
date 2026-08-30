namespace Application.Interfaces
{
    public interface IConsolidationJob
    {
        Task ProcessTransactionAsync(Guid transactionId, CancellationToken ct);
    }
}
