using Hassa_Backend.Exceptions;

namespace Hassa_Backend.Services;

internal static class UploadSecurity
{
    public const long MaxBytes = 5 * 1024 * 1024;

    private static readonly Dictionary<string, string> ImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp"
    };

    public static async Task<string> ValidateImageAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        ValidateCommon(file);
        var extension = Path.GetExtension(Path.GetFileName(file.FileName)).ToLowerInvariant();
        if (!ImageContentTypes.TryGetValue(extension, out var expectedContentType) ||
            !string.Equals(file.ContentType, expectedContentType, StringComparison.OrdinalIgnoreCase))
            throw new BadRequestException("Only JPEG, PNG, GIF, and WebP images are allowed.");

        var prefix = await ReadPrefixAsync(file, 12, cancellationToken);
        var valid = extension switch
        {
            ".jpg" or ".jpeg" => prefix.Length >= 3 && prefix[0] == 0xFF && prefix[1] == 0xD8 && prefix[2] == 0xFF,
            ".png" => prefix.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".gif" => prefix.AsSpan().StartsWith("GIF87a"u8) || prefix.AsSpan().StartsWith("GIF89a"u8),
            ".webp" => prefix.Length >= 12 && prefix.AsSpan().StartsWith("RIFF"u8) && prefix.AsSpan(8).StartsWith("WEBP"u8),
            _ => false
        };
        if (!valid)
            throw new BadRequestException("The uploaded file content does not match its image type.");

        return extension;
    }

    public static async Task ValidatePdfAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        ValidateCommon(file);
        var extension = Path.GetExtension(Path.GetFileName(file.FileName));
        if (!extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase) ||
            !file.ContentType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase))
            throw new BadRequestException("Only PDF documents are allowed.");

        var prefix = await ReadPrefixAsync(file, 5, cancellationToken);
        if (!prefix.AsSpan().StartsWith("%PDF-"u8))
            throw new BadRequestException("The uploaded file is not a valid PDF document.");
    }

    private static void ValidateCommon(IFormFile file)
    {
        if (file is null || file.Length == 0)
            throw new BadRequestException("No file was provided.");
        if (file.Length > MaxBytes)
            throw new BadRequestException("File exceeds the maximum allowed size of 5 MB.");
    }

    private static async Task<byte[]> ReadPrefixAsync(IFormFile file, int length, CancellationToken cancellationToken)
    {
        var buffer = new byte[length];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAsync(buffer.AsMemory(0, length), cancellationToken);
        return buffer[..read];
    }
}
