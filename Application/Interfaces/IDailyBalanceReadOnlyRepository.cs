namespace Application.Interfaces
{
    public record DailyBalanceDto(DateTime Date, decimal TotalCredit, decimal TotalDebit, decimal Balance);

    public interface IDailyBalanceReadOnlyRepository
    {
        Task<DailyBalanceDto?> GetDailyBalanceByDateAsync(DateTime date, CancellationToken ct);
    }
}
