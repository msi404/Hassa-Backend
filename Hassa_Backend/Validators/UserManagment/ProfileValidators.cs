using FluentValidation;
using Hassa_Backend.Models.DTOs.UserManagment;

namespace Hassa_Backend.Validators.UserManagment;

public sealed class ProfileUpdateDTOValidator : AbstractValidator<ProfileUpdateDTO>
{
    public ProfileUpdateDTOValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().MaximumLength(200)
            .When(x => x.FullName is not null);

        RuleFor(x => x.Email)
            .EmailAddress().MaximumLength(256)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.Birthday)
            .LessThan(_ => DateOnly.FromDateTime(DateTime.UtcNow))
            .WithMessage("Birthday must be in the past.")
            .When(x => x.Birthday.HasValue);
    }
}

public sealed class ProfileUpdatePhotoDTOValidator : AbstractValidator<ProfileUpdatePhotoDTO>
{
    public ProfileUpdatePhotoDTOValidator()
    {
        RuleFor(x => x.ImageUrl)
            .NotEmpty().MaximumLength(2048)
            .Must(url => Uri.TryCreate(url, UriKind.RelativeOrAbsolute, out _))
            .WithMessage("ImageUrl must be a valid URL.");
    }
}
