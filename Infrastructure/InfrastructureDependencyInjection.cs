using Domain.Interfaces;
using Infrastructure.Database;
using Infrastructure.Repository;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure
{
    public static class InfrastructureDependencyInjection
    {
        public static IServiceCollection AddInfrastructureServices(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            // AddDbContextPool reduz alocação de memória no GC reusando instâncias de DbContext sob alta carga
            services.AddDbContextPool<AppDbContext>(options =>
                options.UseSqlServer(
                    configuration.GetConnectionString("DefaultConnection"),
                    sql => sql.EnableRetryOnFailure(3)));

            // Registro de repositórios usando escopo alinhado à requisição
            services.AddScoped<ITransactionRepository, TransactionRepository>();

            return services;
        }
    }
}
