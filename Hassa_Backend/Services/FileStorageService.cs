using Hassa_Backend.Exceptions;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class FileStorageService(IWebHostEnvironment env) : IFileStorageService
{
    private static readonly HashSet<string> AllowedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "products", "brands", "platforms", "cards", "regions", "users"
    };

    private string Root => env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");

    public async Task<string> SaveAsync(IFormFile file, string folder, CancellationToken ct = default)
    {
        if (!AllowedFolders.Contains(folder))
        {
            throw new BadRequestException($"Folder '{folder}' is not allowed.");
        }

        var extension = await UploadSecurity.ValidateImageAsync(file, ct);

        var directory = Path.Combine(Root, "uploads", folder.ToLowerInvariant());
        Directory.CreateDirectory(directory);

        var fileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var fullPath = Path.Combine(directory, fileName);

        await using var stream = File.Create(fullPath);
        await file.CopyToAsync(stream, ct);

        return $"/uploads/{folder.ToLowerInvariant()}/{fileName}";
    }

    public IReadOnlyList<string> GetAll(string? folder = null)
    {
        var basePath = Path.Combine(Root, "uploads");
        var searchRoot = basePath;

        if (!string.IsNullOrWhiteSpace(folder))
        {
            if (!AllowedFolders.Contains(folder))
            {
                throw new BadRequestException($"Folder '{folder}' is not allowed.");
            }

            searchRoot = Path.Combine(basePath, folder.ToLowerInvariant());
        }

        if (!Directory.Exists(searchRoot))
        {
            return Array.Empty<string>();
        }

        return Directory.EnumerateFiles(searchRoot, "*", SearchOption.AllDirectories)
            .Where(p => !Path.GetFileName(p).Equals(".gitkeep", StringComparison.OrdinalIgnoreCase))
            .Select(p => "/uploads/" + Path.GetRelativePath(basePath, p).Replace('\\', '/'))
            .ToList();
    }

    public bool Delete(string relativeUrl)
    {
        if (string.IsNullOrWhiteSpace(relativeUrl) || !relativeUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var uploadsRoot = Path.GetFullPath(Path.Combine(Root, "uploads"));
        var uploadsRootPrefix = uploadsRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        var relative = relativeUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(Root, relative));

        if (!fullPath.StartsWith(uploadsRootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!File.Exists(fullPath))
        {
            return false;
        }

        File.Delete(fullPath);
        return true;
    }
}
