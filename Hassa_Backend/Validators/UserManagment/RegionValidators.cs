using FluentValidation;
using Hassa_Backend.Models.DTOs.UserManagment;

namespace Hassa_Backend.Validators.UserManagment;

public sealed class RegionCreateDTOValidator : AbstractValidator<RegionCreateDTO>
{
    public RegionCreateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).MaximumLength(200);
        RuleFor(x => x.Code).MaximumLength(50);
        RuleFor(x => x.ProvinceId).NotEmpty();
    }
}

public sealed class RegionUpdateDTOValidator : AbstractValidator<RegionUpdateDTO>
{
    public RegionUpdateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).MaximumLength(200);
        RuleFor(x => x.Code).MaximumLength(50);
        RuleFor(x => x.ProvinceId).NotEmpty();
    }
}
