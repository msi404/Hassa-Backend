using FluentValidation;
using Hassa_Backend.Models.DTOs.UserManagment;

namespace Hassa_Backend.Validators.UserManagment;

public sealed class ClientAddressCreateDTOValidator : AbstractValidator<ClientAddressCreateDTO>
{
    public ClientAddressCreateDTOValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.RegionId).NotEmpty();
        RuleFor(x => x.AdressText).NotEmpty().MaximumLength(500);
    }
}

public sealed class ClientAddressUpdateDTOValidator : AbstractValidator<ClientAddressUpdateDTO>
{
    public ClientAddressUpdateDTOValidator()
    {
        RuleFor(x => x.RegionId).NotEmpty();
        RuleFor(x => x.AdressText).NotEmpty().MaximumLength(500);
    }
}
