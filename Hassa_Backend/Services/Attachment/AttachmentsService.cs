namespace Hassa_Backend.Services.Attachment;

public interface IAttachmentsService
{
    Task<string> UploadImages(IFormFile file);
    Task<string> UploadFiles(IFormFile file);
}

public sealed class AttachmentsService(IWebHostEnvironment environment) : IAttachmentsService
{
    public async Task<string> UploadImages(IFormFile file)
    {
        var extension = await UploadSecurity.ValidateImageAsync(file);
        var root = environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot");
        var directory = Path.Combine(root, "Images");
        Directory.CreateDirectory(directory);

        var fileName = $"{Guid.NewGuid():N}{extension}";
        await SaveAsync(file, Path.Combine(directory, fileName));
        return fileName;
    }

    public async Task<string> UploadFiles(IFormFile file)
    {
        await UploadSecurity.ValidatePdfAsync(file);

        // Documents are intentionally outside wwwroot. A future download endpoint must enforce
        // ownership/role checks rather than exposing arbitrary files through static middleware.
        var directory = Path.Combine(environment.ContentRootPath, "ProtectedUploads");
        Directory.CreateDirectory(directory);

        var fileName = $"{Guid.NewGuid():N}.pdf";
        await SaveAsync(file, Path.Combine(directory, fileName));
        return fileName;
    }

    private static async Task SaveAsync(IFormFile file, string fullPath)
    {
        await using var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream);
    }
}
