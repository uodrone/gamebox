using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;

namespace GameBox.Identity.Features.Accounts.Validators;

public sealed class DeleteAccountRequestValidator : AbstractValidator<DeleteAccountRequest>
{
    public DeleteAccountRequestValidator()
    {
        RuleFor(r => r.Confirmation).NotEmpty().WithMessage("Подтвердите удаление").MaximumLength(256);
    }
}
