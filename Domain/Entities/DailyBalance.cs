using Domain.Enums;

namespace Domain.Entities
{
    public sealed class DailyBalance
    {
        public DateTime Date { get; private set; }
        public decimal TotalCredit { get; private set; }
        public decimal TotalDebit { get; private set; }
        public decimal Balance => TotalCredit - TotalDebit;
        public int TransactionCount { get; private set; } = 0;

        private DailyBalance() { }

        public DailyBalance(DateTime date, decimal totalCredit, decimal totalDebit)
        {
            Date = date.Date;
            TotalCredit = totalCredit;
            TotalDebit = totalDebit;
            TransactionCount = 1;
        }

        public void AddCredit(decimal amount)
        {
            ValidateAmount(amount);

            TotalCredit += amount;
            TransactionCount++;
        }

        public void AddDebit(decimal amount)
        {
            ValidateAmount(amount);

            TotalDebit += amount;
            TransactionCount++;
        }

        private static void ValidateAmount(decimal amount)
        {
            if (amount <= 0)
            {
                throw new ArgumentException(
                    "Valor deve ser positivo.",
                    nameof(amount));
            }
        }
    }
}
