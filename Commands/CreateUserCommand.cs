using FreeMediator;
using Hassa_Backend.DTOs;
using Microsoft.AspNetCore.Identity;

namespace Hassa_Backend.Commands;

internal sealed record CreateUserCommand(UserForRegistrationDto UserForRegistrationDto) : IRequest<IdentityResult>;