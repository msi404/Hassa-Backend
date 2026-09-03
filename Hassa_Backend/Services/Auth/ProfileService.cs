using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Validators;
using Microsoft.AspNetCore.Identity;

namespace Hassa_Backend.Services.Auth;

public interface IProfileService
{
    Task<BaseResponse<ProfileDTO>> GetAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<BaseResponse<ProfileDTO>> UpdateAsync(Guid userId, ProfileUpdateDTO dto, CancellationToken cancellationToken = default);
    Task<BaseResponse<ProfileDTO>> UpdatePhotoAsync(Guid userId, string imageUrl, CancellationToken cancellationToken = default);
}

public sealed class ProfileService(UserManager<User> userManager) : IProfileService
{
    public async Task<BaseResponse<ProfileDTO>> GetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
            return BaseResponse<ProfileDTO>.Fail("User not found.", StatusCodes.Status404NotFound);

        return BaseResponse<ProfileDTO>.Success(ToDto(user));
    }

    public async Task<BaseResponse<ProfileDTO>> UpdateAsync(
        Guid userId,
        ProfileUpdateDTO dto,
        CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
            return BaseResponse<ProfileDTO>.Fail("User not found.", StatusCodes.Status404NotFound);

        if (dto.FullName is not null)
            user.FullName = dto.FullName;
        if (dto.Email is not null)
            user.Email = dto.Email;
        if (dto.Gender.HasValue)
            user.Gender = dto.Gender.Value;
        if (dto.Birthday.HasValue)
            user.Birthday = dto.Birthday;

        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            return BaseResponse<ProfileDTO>.Fail("Failed to update profile: " + errors, StatusCodes.Status400BadRequest);
        }

        return BaseResponse<ProfileDTO>.Success(ToDto(user), "Profile updated.");
    }

    public async Task<BaseResponse<ProfileDTO>> UpdatePhotoAsync(
        Guid userId,
        string imageUrl,
        CancellationToken cancellationToken = default)
    {
        // Defence in depth: the DTO validator already enforces this, but the photo URL must
        // never be an absolute/off-site URL - otherwise every viewer of this profile fetches
        // an image from a host the account holder controls (M-06).
        if (!AssetPathRules.IsSiteRelativeAssetPath(imageUrl))
            return BaseResponse<ProfileDTO>.Fail(
                "Image URL must be a relative /uploads/... or /images/... path from the upload endpoint.",
                StatusCodes.Status400BadRequest);

        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null)
            return BaseResponse<ProfileDTO>.Fail("User not found.", StatusCodes.Status404NotFound);

        user.ImageUrl = imageUrl;

        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            return BaseResponse<ProfileDTO>.Fail("Failed to update photo: " + errors, StatusCodes.Status400BadRequest);
        }

        return BaseResponse<ProfileDTO>.Success(ToDto(user), "Profile photo updated.");
    }

    private static ProfileDTO ToDto(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        Gender = user.Gender,
        Birthday = user.Birthday,
        ImageUrl = user.ImageUrl
    };
}
