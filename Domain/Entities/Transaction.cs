namespace Domain.Entities
{
    public sealed class Transaction
    {
        public Guid Id { get; private set; }
        public decimal Amount { get; private set; }
        public string Type { get; private set; } // "CREDIT" ou "DEBIT"
        public string Description { get; private set; }
        public DateTime CreatedAt { get; private set; }
        public DateTime? ConsolidatedAt { get; private set; }

        // Construtor para o EF Core
        private Transaction() { }

        public Transaction(decimal amount, string type, string description)
        {
            Id = Guid.NewGuid();
            Amount = amount;
            Type = type;
            Description = description;
            CreatedAt = DateTime.UtcNow;
        }

        public void MarkAsConsolidated()
        {
            if (ConsolidatedAt.HasValue)
                throw new InvalidOperationException("Transação já consolidada");

            ConsolidatedAt = DateTime.UtcNow;
        }
    }
}
