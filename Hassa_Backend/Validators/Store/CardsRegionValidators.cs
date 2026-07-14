using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class CardRegionCreateDTOValidator : AbstractValidator<CardRegionCreateDTO>
{
    public CardRegionCreateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).MaximumLength(200);
        RuleFor(x => x.ImagePath).MaximumLength(500);
    }
}

public sealed class CardRegionUpdateDTOValidator : AbstractValidator<CardRegionUpdateDTO>
{
    public CardRegionUpdateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).MaximumLength(200);
        RuleFor(x => x.ImagePath).MaximumLength(500);
    }
}
