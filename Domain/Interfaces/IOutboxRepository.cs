using Domain.Entities;

namespace Domain.Interfaces
{
    public interface IOutboxRepository
    {
        Task AddAsync(OutboxMessage message, CancellationToken ct);
    }
}
