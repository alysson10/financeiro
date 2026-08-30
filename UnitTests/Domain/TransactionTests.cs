using Domain.Entities;
using FluentAssertions;

namespace FinanceiroApi.Tests.Domain;

/// <summary>
/// Testes unitários para a classe Transaction.
/// </summary>
public class TransactionTests
{
    [Fact]
    public void MarkAsConsolidated_ShouldSetConsolidatedAt()
    {
        // Arrange
        var transaction = new Transaction(100m, "CREDIT", "Teste");

        // Act
        transaction.MarkAsConsolidated();

        // Assert
        transaction.ConsolidatedAt.Should().NotBeNull();
    }

    [Fact]
    public void MarkAsConsolidated_ShouldNotAllowSecondConsolidation()
    {
        // Arrange
        var transaction = new Transaction(100m, "CREDIT", "Teste");

        transaction.MarkAsConsolidated();

        // Act
        var act = () =>
            transaction.MarkAsConsolidated();

        // Assert
        act.Should()
           .Throw<InvalidOperationException>();
    }

    [Fact]
    public void Constructor_ShouldGenerateId()
    {
        // Act
        var transaction = new Transaction(100m, "CREDIT", "Teste");

        // Assert
        transaction.Id.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void Constructor_ShouldSetCreatedAt()
    {
        // Act
        var transaction = new Transaction(100m, "CREDIT", "Teste");

        // Assert
        transaction.CreatedAt
            .Should()
            .BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(2));
    }
}