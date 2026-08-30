using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.Database
{
    internal class ConfigureDatabase
    {
        // Program.cs - Configuração de Alta Alta Performance do EF Core
        public static void ConfigDatabase(IServiceCollection services, string connectionString)
        {
            // AddDbContextPool reutiliza instâncias do DbContext reduzindo GC Pauses sob alta carga
            services.AddDbContextPool<AppDbContext>(options =>
            {
                options.UseSqlServer(connectionString, sqlServerOptions =>
                {
                    // Resiliência a falhas de conexão de rede transitórias
                    sqlServerOptions.EnableRetryOnFailure(
                        maxRetryCount: 3,
                        maxRetryDelay: TimeSpan.FromSeconds(2),
                        errorNumbersToAdd: null);

                    // Otimiza batching de inserts/updates
                    sqlServerOptions.MinBatchSize(10).MaxBatchSize(100);
                });

                // Desativa o tracking de entidades por padrão para evitar overhead de memória
                options.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
            });
        }
    }
}
