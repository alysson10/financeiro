using Application.Interfaces;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Infrastructure.Repository
{
    public class DailyBalanceReadOnlyRepository : IDailyBalanceReadOnlyRepository
    {
        private readonly string _connectionString;

        public DailyBalanceReadOnlyRepository(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")!;
        }

        public async Task<DailyBalanceDto?> GetDailyBalanceByDateAsync(DateTime date, CancellationToken ct)
        {
            const string sql = @"
            SELECT Date, TotalCredit, TotalDebit, (TotalCredit - TotalDebit) AS Balance 
            FROM DailyBalances 
            WHERE Date = @Date";

            // Conexão direta via Dapper ignorando o pipeline pesado do EF Core
            await using var connection = new SqlConnection(_connectionString);

            var queryConfig = new CommandDefinition(sql, new { Date = date.Date }, cancellationToken: ct);
            return await connection.QueryFirstOrDefaultAsync<DailyBalanceDto>(queryConfig);
        }
    }
}
