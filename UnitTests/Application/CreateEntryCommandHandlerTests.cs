using Application.Command;
using Domain.Entities;
using Domain.Enums;
using Domain.Events;
using Domain.Interfaces;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using Moq;

namespace UnitTests.Application
{
    /// <summary>
    /// Testes unitários para a classe CreateEntryCommandHandler.
    /// </summary>
    public class CreateEntryCommandHandlerTests
    {
        [Fact]
        public async Task Handle_ShouldCreateTransactionAndOutbox()
        {
            // Arrange
            var transactionRepository = new Mock<ITransactionRepository>();
            var outboxRepository = new Mock<IOutboxRepository>();
            var validator = new Mock<IValidator<CreateEntryCommand>>();

            validator
                .Setup(x => x.ValidateAsync(
                    It.IsAny<CreateEntryCommand>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ValidationResult());

            var handler = new CreateEntryCommandHandler(
                transactionRepository.Object,
                outboxRepository.Object,
                validator.Object);

            var command = new CreateEntryCommand(100m, EntryType.Credit, "Venda");

            // Act
            var result = await handler.Handle(command, CancellationToken.None);

            // Assert
            result.IsSuccess.Should().BeTrue();

            transactionRepository.Verify(
                x => x.AddAsync(
                    It.IsAny<Transaction>(),
                    It.IsAny<CancellationToken>()),
                Times.Once);

            outboxRepository.Verify(
                x => x.AddAsync(
                    It.IsAny<OutboxMessage>(),
                    It.IsAny<CancellationToken>()),
                Times.Once);

            transactionRepository.Verify(
                x => x.SaveChangesAsync(
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Fact]
        public async Task Handle_ShouldCreateOutboxWithTransactionData()
        {
            // Arrange
            var transactionRepository = new Mock<ITransactionRepository>();
            var outboxRepository = new Mock<IOutboxRepository>();
            var validator = new Mock<IValidator<CreateEntryCommand>>();

            validator
                .Setup(x => x.ValidateAsync(
                    It.IsAny<CreateEntryCommand>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ValidationResult());

            var handler = new CreateEntryCommandHandler(
                transactionRepository.Object,
                outboxRepository.Object,
                validator.Object);

            var command = new CreateEntryCommand(100m, EntryType.Credit, "Venda");

            OutboxMessage? capturedMessage = null;

            outboxRepository
                .Setup(x => x.AddAsync(
                    It.IsAny<OutboxMessage>(),
                    It.IsAny<CancellationToken>()))
                .Callback<OutboxMessage, CancellationToken>(
                    (message, _) => capturedMessage = message);

            // Act
            await handler.Handle(command, CancellationToken.None);

            // Assert
            capturedMessage.Should().NotBeNull();

            capturedMessage!.Type
                .Should()
                .Be(nameof(TransactionCreatedEvent));
        }
    }
}
