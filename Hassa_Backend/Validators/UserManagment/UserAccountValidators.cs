using FluentValidation;
using Hassa_Backend.Models.DTOs.UserManagment;

namespace Hassa_Backend.Validators.UserManagment;

public sealed class UserAccountCreateDTOValidator : AbstractValidator<UserAccountCreateDTO>
{
    public UserAccountCreateDTOValidator()
    {
        RuleFor(x => x.Username).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Password).NotEmpty();
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.PhoneNumber)
            .Matches(@"^(78|79|75|77)\d{8}$")
            .WithMessage("Phone number must start with 78, 79, 75, or 77 and be exactly 10 digits.");
        RuleFor(x => x.RoleName).NotEmpty();
    }
}

public sealed class UserAccountUpdateDTOValidator : AbstractValidator<UserAccountUpdateDTO>
{
    public UserAccountUpdateDTOValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200).When(x => x.FullName is not null);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.PhoneNumber)
            .Matches(@"^(78|79|75|77)\d{8}$")
            .WithMessage("Phone number must start with 78, 79, 75, or 77 and be exactly 10 digits.")
            .When(x => x.PhoneNumber is not null);
        RuleFor(x => x.RoleName).NotEmpty().When(x => x.RoleName is not null);
    }
}

public sealed class ResetUserPasswordDTOValidator : AbstractValidator<ResetUserPasswordDTO>
{
    public ResetUserPasswordDTOValidator()
    {
        // Identity's own password policy (AddIdentityConfig) is the source of truth for
        // complexity - UserManager.ResetPasswordAsync enforces it and reports specific errors.
        RuleFor(x => x.NewPassword).NotEmpty();
    }
}
