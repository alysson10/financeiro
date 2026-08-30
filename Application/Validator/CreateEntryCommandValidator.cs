using Application.Command;
using FluentValidation;

namespace Application.Validator
{
    public class CreateEntryCommandValidator : AbstractValidator<CreateEntryCommand>
    {
        public CreateEntryCommandValidator()
        {
            RuleFor(x => x.Amount)
                .GreaterThan(0)
                .WithMessage("O valor deve ser maior que zero.");

            RuleFor(x => x.Type)
                .IsInEnum()
                .WithMessage("Tipo de lançamento inválido.");
        }
    }
}
