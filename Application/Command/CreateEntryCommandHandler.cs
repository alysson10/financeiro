using Application.Common;
using Domain.Entities;
using Domain.Enums;
using Domain.Events;
using Domain.Interfaces;
using FluentValidation;
using MediatR;

namespace Application.Command
{
    /// <summary>
    /// Comando para criar um lançamento financeiro, encapsulando os dados necessários para a operação.
    /// </summary>
    /// <param name="Amount"></param>
    /// <param name="Type"></param>
    /// <param name="Description"></param>
    public record CreateEntryCommand(decimal Amount, EntryType Type, string Description) : IRequest<Result<EntryResponse>>;

    /// <summary>
    /// Validador para o comando CreateEntryCommand, garantindo que os dados de entrada estejam corretos antes do processamento.
    /// </summary>
    public class CreateEntryCommandValidator : AbstractValidator<CreateEntryCommand>
    {
        public CreateEntryCommandValidator()
        {
            RuleFor(x => x.Amount)
                .GreaterThan(0)
                .WithMessage("O valor do lançamento deve ser maior que zero.");

            RuleFor(x => x.Type)
                .IsInEnum()
                .WithMessage("O tipo do lançamento é inválido.");
        }
    }

    /// <summary>
    /// Resposta retornada após a criação de um lançamento financeiro, contendo o ID do lançamento e a data de criação.
    /// </summary>
    /// <param name="Id"></param>
    /// <param name="CreatedAt"></param>
    public record EntryResponse(Guid Id, DateTime CreatedAt);

    /// <summary>
    /// Handler para o comando CreateEntryCommand, responsável por processar a criação de lançamentos financeiros.
    /// </summary>
    public class CreateEntryCommandHandler : IRequestHandler<CreateEntryCommand, Result<EntryResponse>>
    {
        private readonly ITransactionRepository _transactionRepository;
        private readonly IOutboxRepository _outboxRepository;
        private readonly IValidator<CreateEntryCommand> _validator;

        public CreateEntryCommandHandler(
            ITransactionRepository transactionRepository,
            IOutboxRepository outboxRepository,
            IValidator<CreateEntryCommand> validator)
        {
            _transactionRepository = transactionRepository;
            _outboxRepository = outboxRepository;
            _validator = validator;
        }

        /// <summary>
        /// Processa o comando CreateEntryCommand, validando os dados, criando o lançamento financeiro, registrando a mensagem do Outbox e   retornando a resposta apropriada.
        /// </summary>
        /// <param name="request"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        public async Task<Result<EntryResponse>> Handle(CreateEntryCommand request, CancellationToken ct)
        {
            var validationResult = await _validator.ValidateAsync(request, ct);
            if (!validationResult.IsValid)
            {
                var errors = validationResult.Errors.Select(e => e.ErrorMessage).ToList();
                return Result<EntryResponse>.Failure(errors);
            }

            try
            {
                // 1. Instancia a entidade usando a conversão otimizada da extensão do Enum
                var entry = new Transaction(request.Amount, request.Type.ToDbString(), request.Description);

                // 2. Registra o lançamento
                await _transactionRepository.AddAsync(entry, ct);

                // 3. Registra a mensagem do Outbox para desacoplamento resiliente
                var outboxMessage = new OutboxMessage(
                    type: nameof(TransactionCreatedEvent),
                    payload: System.Text.Json.JsonSerializer.Serialize(new TransactionCreatedEvent(entry.Id, entry.Amount, entry.Type, entry.CreatedAt))
                );
                await _outboxRepository.AddAsync(outboxMessage, ct);

                // 4. Executa um único commit assíncrono no SQL Server
                await _transactionRepository.SaveChangesAsync(ct);

                // Retorna explicitamente o tipo correto retornado na Task<EntryResponse>
                return Result<EntryResponse>.Success(new EntryResponse(entry.Id, entry.CreatedAt));
            }
            catch (Exception ex)
            {
                return Result<EntryResponse>.Failure($"Erro ao processar: {ex.Message}");
            }
        }
    }
}
