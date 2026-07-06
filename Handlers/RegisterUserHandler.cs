using FreeMapper.Interfaces;
using FreeMediator;
using Hassa_Backend.Commands;
using Hassa_Backend.Entities.Models;
using Microsoft.AspNetCore.Identity;

namespace Hassa_Backend.Handlers;

internal sealed class RegisterUserHandler(IMapper mapper, UserManager<User> userManager, IConfiguration configuration) : IRequestHandler<CreateUserCommand, IdentityResult>
{
    public async Task<IdentityResult> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var user = mapper.Map<User>(request.UserForRegistrationDto);

        user.Id ??= Guid.NewGuid().ToString();
        user.SecurityStamp ??= Guid.NewGuid().ToString();
        var result = await userManager.CreateAsync(user, request.UserForRegistrationDto.Password);
        if (result.Succeeded)
            await userManager.AddToRolesAsync(user, request.UserForRegistrationDto.Roles);
        return result;
    }
}