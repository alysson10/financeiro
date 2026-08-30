namespace Domain.Interfaces
{
    public interface ITransactionRepository
    {
        Task AddAsync(Entities.Transaction transaction, CancellationToken ct);
        Task SaveChangesAsync(CancellationToken ct);
    }
}
