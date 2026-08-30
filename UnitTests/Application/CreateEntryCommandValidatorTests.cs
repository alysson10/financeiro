using Application.Command;
using Domain.Enums;
using FluentValidation.TestHelper;

namespace FinanceiroApi.Tests.Application;

public class CreateEntryCommandValidatorTests
{
    private readonly CreateEntryCommandValidator _validator = new();

    [Fact]
    public void ShouldAcceptValidCredit()
    {
        // Arrange
        var command = new CreateEntryCommand(100m, EntryType.Credit, "Venda");

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void ShouldAcceptValidDebit()
    {
        // Arrange
        var command = new CreateEntryCommand(50m, EntryType.Debit, "Despesa");

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ShouldRejectInvalidAmount(decimal amount)
    {
        // Arrange
        var command = new CreateEntryCommand(amount, EntryType.Credit, "Teste");

        // Act
        var result = _validator.TestValidate(command);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Amount);
    }
}