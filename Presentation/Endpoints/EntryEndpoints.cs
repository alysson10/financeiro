using Application.Command;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace WebApi.Endpoints;

using Application.Interfaces;
using Infrastructure.Database;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

public static class EntryEndpoints
{
    /// <summary>
    /// Mapeamento dos endpoints relacionados a Entry.
    /// </summary>
    /// <param name="app"></param>
    public static void MapEntryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/entries", async (
            [FromBody] CreateEntryCommand command,
            IMediator mediator,
            CancellationToken ct) =>
        {
            var result = await mediator.Send(command, ct);

            return result.IsSuccess
                ? Results.Created(
                    $"/api/v1/entries/{result.Data.Id}",
                    result.Data)
                : Results.BadRequest(result.Errors);
        })
        .Produces<EntryResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem();

        app.MapGet("/api/v1/entries/balance", async (
            [FromQuery] DateTime? date,
            AppDbContext context,
            CancellationToken ct) =>
        {
            var targetDate = (date ?? DateTime.UtcNow).Date;

            var balance = await context.DailyBalances
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Date == targetDate, ct);

            if (balance is null)
            {
                return Results.NotFound(new
                {
                    Message = $"Nenhum saldo encontrado para {targetDate:yyyy-MM-dd}."
                });
            }

            return Results.Ok(new
            {
                balance.Date,
                balance.TotalCredit,
                balance.TotalDebit,
                balance.Balance,
                balance.TransactionCount
            });
        })
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);
    }
}
