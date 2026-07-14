using FluentValidation;
using Hassa_Backend.Models.DTOs.UserManagment;

namespace Hassa_Backend.Validators.UserManagment;

public sealed class ProvinceCreateDTOValidator : AbstractValidator<ProvinceCreateDTO>
{
    public ProvinceCreateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}

public sealed class ProvinceUpdateDTOValidator : AbstractValidator<ProvinceUpdateDTO>
{
    public ProvinceUpdateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
    }
}
