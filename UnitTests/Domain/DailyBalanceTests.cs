using Domain.Entities;
using FluentAssertions;

namespace FinanceiroApi.Tests.Domain;

/// <summary>
/// Testes unitários para a classe DailyBalance.
/// </summary>
public class DailyBalanceTests
{
    [Fact]
    public void Constructor_ShouldInitializeCreditBalance()
    {
        // Arrange
        var date = new DateTime(2026, 8, 30);

        // Act
        var balance = new DailyBalance(date, 100m, 0m);

        // Assert
        balance.Date.Should().Be(date);
        balance.TotalCredit.Should().Be(100m);
        balance.TotalDebit.Should().Be(0m);
        balance.Balance.Should().Be(100m);
        balance.TransactionCount.Should().Be(1);
    }

    [Fact]
    public void AddCredit_ShouldIncreaseTotalCredit()
    {
        // Arrange
        var balance = new DailyBalance(DateTime.UtcNow.Date, 100m, 20m);

        // Act
        balance.AddCredit(50m);

        // Assert
        balance.TotalCredit.Should().Be(150m);
        balance.TotalDebit.Should().Be(20m);
        balance.Balance.Should().Be(130m);
        balance.TransactionCount.Should().Be(2);
    }

    [Fact]
    public void AddDebit_ShouldIncreaseTotalDebit()
    {
        // Arrange
        var balance = new DailyBalance(DateTime.UtcNow.Date, 100m, 20m);

        // Act
        balance.AddDebit(30m);

        // Assert
        balance.TotalCredit.Should().Be(100m);
        balance.TotalDebit.Should().Be(50m);
        balance.Balance.Should().Be(50m);
        balance.TransactionCount.Should().Be(2);
    }

    [Fact]
    public void AddCredit_ShouldRejectZeroAmount()
    {
        // Arrange
        var balance = new DailyBalance(DateTime.UtcNow.Date, 100m, 0m);

        // Act
        var act = () => balance.AddCredit(0m);

        // Assert
        act.Should()
           .Throw<ArgumentException>();
    }

    [Fact]
    public void AddDebit_ShouldRejectNegativeAmount()
    {
        // Arrange
        var balance = new DailyBalance(DateTime.UtcNow.Date, 100m, 0m);

        // Act
        var act = () => balance.AddDebit(-10m);

        // Assert
        act.Should()
           .Throw<ArgumentException>();
    }

    [Fact]
    public void Balance_ShouldBeCreditMinusDebit()
    {
        // Act
        var balance = new DailyBalance(DateTime.UtcNow.Date, 250m, 30m);

        // Assert
        balance.Balance.Should().Be(220m);
    }
}