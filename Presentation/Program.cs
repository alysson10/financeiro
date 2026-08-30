using Application.Command;
using Hangfire;
using Infrastructure.BackgroundJobs;
using Infrastructure.Database;
using Infrastructure.Repository;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using WebApi.Endpoints;

var builder = WebApplication.CreateBuilder(args);

// 1. Injeção de Dependências Otimizada (Scrutor)
builder.Services.Scan(scan => scan
    .FromAssembliesOf(typeof(CreateEntryCommandHandler), typeof(TransactionRepository))
    .AddClasses(classes => classes.Where(type =>
        type.Name.EndsWith("Repository") ||
        type.Name.EndsWith("Service") ||
        type.Name.EndsWith("Validator") ||
        type.Name.EndsWith("Worker")))
    .AsImplementedInterfaces()
    .WithScopedLifetime());

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionString 'DefaultConnection' não encontrada.");

// 2. DbContext Pooling de Alta Performance
builder.Services.AddDbContextPool<AppDbContext>(options =>
    options.UseSqlServer(connectionString, sql =>
    {
        sql.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
        sql.MinBatchSize(10).MaxBatchSize(100);
    })
    .UseQueryTrackingBehavior(QueryTrackingBehavior.TrackAll));

builder.Services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<CreateEntryCommand>());
builder.Services.AddHangfire(cfg => cfg.UseSqlServerStorage(connectionString));
builder.Services.AddHangfireServer(options => options.WorkerCount = Environment.ProcessorCount * 2);

// 3. Gerador OpenAPI Nativo com Cache Interno habilitado por padrão
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Executa as migrations de forma assíncrona para não travar o bootstrap do pipeline HTTP
    _ = Task.Run(async () =>
    {
        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await dbContext.Database.MigrateAsync();
    });

    // Mapeia o documento JSON do OpenAPI explicitamente
    app.MapOpenApi();

    // Mapeia a UI do Scalar apontando diretamente para o endpoint estático do OpenAPI
    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("API de Gestão Financeira")
            .WithTheme(ScalarTheme.Purple)
            .WithOpenApiRoutePattern("/openapi/{documentName}.json");
    });
}

app.UseHangfireDashboard();
app.MapEntryEndpoints();

app.MapGet("/api/v1/healthcheck", () => Results.Ok(new { Status = "Healthy", Timestamp = DateTime.UtcNow }))
   .WithTags("Health");

RecurringJob.AddOrUpdate<ConsolidationJob>("process-outbox",
    job => job.ProcessOutboxMessagesAsync(CancellationToken.None), "* * * * *");

app.Run();