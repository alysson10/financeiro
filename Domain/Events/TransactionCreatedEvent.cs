namespace Domain.Events
{
    public record TransactionCreatedEvent(Guid TransactionId, decimal Amount, string Type, DateTime CreatedAt);
}
