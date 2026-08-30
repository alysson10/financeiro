using Domain.Entities;
using FluentAssertions;

namespace FinanceiroApi.Tests.Domain;

/// <summary>
/// Testes unitários para a classe OutboxMessage.
/// </summary>
public class OutboxMessageTests
{
    [Fact]
    public void Constructor_ShouldCreatePendingMessage()
    {
        // Act
        var message = new OutboxMessage("TransactionCreatedEvent", "{}");

        // Assert
        message.Id.Should().NotBe(Guid.Empty);
        message.ProcessedAt.Should().BeNull();
        message.Type.Should().Be("TransactionCreatedEvent");
        message.Payload.Should().Be("{}");
    }

    [Fact]
    public void MarkAsProcessed_ShouldSetProcessedAt()
    {
        // Arrange
        var message = new OutboxMessage("TransactionCreatedEvent", "{}");

        // Act
        message.MarkAsProcessed();

        // Assert
        message.ProcessedAt.Should().NotBeNull();
    }
}