using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Database
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

        public DbSet<Transaction> Transactions => Set<Transaction>();
        public DbSet<DailyBalance> DailyBalances => Set<DailyBalance>();
        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Transaction>(builder =>
            {
                builder.ToTable("Transactions");
                builder.HasKey(t => t.Id);
                builder.Property(t => t.Amount).HasPrecision(18, 2);
                builder.Property(t => t.Type).HasMaxLength(10).IsRequired();
                builder.Property(t => t.ConsolidatedAt).IsRequired(false);
                builder.HasIndex(t => t.CreatedAt); // Índice para buscas por período
                builder.HasIndex(t => new { t.Id, t.ConsolidatedAt });
            });

            modelBuilder.Entity<DailyBalance>(builder =>
            {
                builder.ToTable("DailyBalances");
                builder.HasKey(b => b.Date);
                builder.HasIndex(b => b.Date).IsUnique();
                builder.Property(b => b.TotalCredit).HasPrecision(18, 2);
                builder.Property(b => b.TotalDebit).HasPrecision(18, 2);
                builder.Property(b => b.TransactionCount);

            });

            modelBuilder.Entity<OutboxMessage>(builder =>
            {
                builder.ToTable("OutboxMessage");
                builder.HasKey(m => m.Id);
                builder.Property(m => m.Type).HasMaxLength(255).IsRequired();
                builder.Property(m => m.Payload).IsRequired();
                builder.HasIndex(m => m.ProcessedAt).HasFilter("[ProcessedAt] IS NULL"); ;

                // ÍNDICE CRÍTICO DE PERFORMANCE:
                // Otimiza a busca do Hangfire: WHERE ProcessedAt IS NULL ORDER BY CreatedAt
                builder.HasIndex(m => new { m.ProcessedAt, m.CreatedAt })
                       .HasFilter("[ProcessedAt] IS NULL"); // Filtered Index reduz o tamanho do índice no banco
            });
        }
    }
}
