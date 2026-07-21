namespace Hassa_Backend.Services.Interfaces;

public interface IFileStorageService
{
    Task<string> SaveAsync(IFormFile file, string folder, CancellationToken ct = default);

    IReadOnlyList<string> GetAll(string? folder = null);

    bool Delete(string relativeUrl);
}
