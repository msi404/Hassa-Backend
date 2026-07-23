using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class FileStorageService(IWebHostEnvironment env) : IFileStorageService
{
    private const long MaxBytes = 5 * 1024 * 1024;

    private static readonly HashSet<string> AllowedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "products", "brands", "platforms", "cards", "regions", "users"
    };

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".gif", ".svg"
    };

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/webp", "image/gif", "image/svg+xml"
    };

    private string Root => env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");

    public async Task<string> SaveAsync(IFormFile file, string folder, CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
        {
            throw new ArgumentException("No file was provided.");
        }

        if (file.Length > MaxBytes)
        {
            throw new ArgumentException("File exceeds the maximum allowed size of 5 MB.");
        }

        if (!AllowedFolders.Contains(folder))
        {
            throw new ArgumentException($"Folder '{folder}' is not allowed.");
        }

        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
        {
            throw new ArgumentException("File type is not allowed.");
        }

        if (!AllowedContentTypes.Contains(file.ContentType))
        {
            throw new ArgumentException("Content type is not allowed.");
        }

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
                throw new ArgumentException($"Folder '{folder}' is not allowed.");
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
        var relative = relativeUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(Root, relative));

        if (!fullPath.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase))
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
