using Microsoft.Extensions.Options;

namespace SLib23T1080033.WebApp.Application;

public sealed class ExternalDiskFileStorageService(
    IOptions<FileStorageOptions> optionsAccessor,
    IWebHostEnvironment webHostEnvironment,
    ILogger<ExternalDiskFileStorageService> logger) : IFileStorageService
{
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp", ".jfif", ".gif"
    };

    private readonly FileStorageOptions _options = optionsAccessor.Value;
    private readonly string _rootPath = optionsAccessor.Value.ResolveRootPath(webHostEnvironment.ContentRootPath);

    public Task<string> SaveBookCoverAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        var folder = FileStorageOptions.NormalizeSubFolder(_options.BookCoversFolder, "books");
        return SaveImageAsync(file, folder, cancellationToken);
    }

    public Task<string> SaveAvatarAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        var folder = FileStorageOptions.NormalizeSubFolder(_options.AvatarsFolder, "avatar");
        return SaveImageAsync(file, folder, cancellationToken);
    }

    public void TryDelete(string? webPath)
    {
        if (string.IsNullOrWhiteSpace(webPath))
            return;

        var prefix = $"{_options.NormalizedRequestPath}/";
        if (!webPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return;

        var relativePath = webPath[prefix.Length..].TrimStart('/');
        var segments = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != 2)
            return;

        var subFolder = segments[0];
        var fileName = segments[1];

        var bookCoversFolder = FileStorageOptions.NormalizeSubFolder(_options.BookCoversFolder, "books");
        var avatarsFolder = FileStorageOptions.NormalizeSubFolder(_options.AvatarsFolder, "avatar");

        string? matchedFolder = null;
        if (string.Equals(subFolder, bookCoversFolder, StringComparison.OrdinalIgnoreCase))
            matchedFolder = bookCoversFolder;
        else if (string.Equals(subFolder, avatarsFolder, StringComparison.OrdinalIgnoreCase))
            matchedFolder = avatarsFolder;

        if (matchedFolder is null)
            return;

        if (string.IsNullOrWhiteSpace(fileName)
            || !string.Equals(fileName, Path.GetFileName(fileName), StringComparison.Ordinal)
            || fileName.Contains("..", StringComparison.Ordinal))
        {
            return;
        }

        var folderFullPath = Path.GetFullPath(Path.Combine(_rootPath, matchedFolder));
        var physicalPath = Path.GetFullPath(Path.Combine(folderFullPath, fileName));

        if (!physicalPath.StartsWith(folderFullPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            if (File.Exists(physicalPath))
                File.Delete(physicalPath);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể xóa tệp lưu trữ cũ tại {PhysicalPath}", physicalPath);
        }
    }

    private async Task<string> SaveImageAsync(IFormFile file, string subFolder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(file);

        var maxBytes = _options.MaxImageSizeBytes > 0 ? _options.MaxImageSizeBytes : 5 * 1024 * 1024;
        if (file.Length <= 0)
            throw new ArgumentException("Tệp ảnh tải lên đang rỗng.");

        if (file.Length > maxBytes)
        {
            var maxMb = Math.Round(maxBytes / (1024d * 1024d), 1);
            throw new ArgumentException($"Ảnh không được vượt quá {maxMb} MB.");
        }

        var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext) || !AllowedImageExtensions.Contains(ext))
            throw new ArgumentException("Chỉ hỗ trợ ảnh định dạng JPG, JPEG, PNG, WEBP, JFIF hoặc GIF.");

        await ValidateImageSignatureAsync(file, ext, cancellationToken);

        var folderFullPath = Path.GetFullPath(Path.Combine(_rootPath, subFolder));
        Directory.CreateDirectory(folderFullPath);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var physicalPath = Path.GetFullPath(Path.Combine(folderFullPath, fileName));

        if (!physicalPath.StartsWith(folderFullPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Đường dẫn lưu tệp không hợp lệ.");

        await using var sourceStream = file.OpenReadStream();
        await using var targetStream = new FileStream(
            physicalPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true);

        await sourceStream.CopyToAsync(targetStream, cancellationToken);

        return $"{_options.NormalizedRequestPath}/{subFolder}/{fileName}";
    }

    private static async Task ValidateImageSignatureAsync(IFormFile file, string extension, CancellationToken cancellationToken)
    {
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var bytesRead = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);

        var isValid = extension switch
        {
            ".jpg" or ".jpeg" or ".jfif" => bytesRead >= 3
                && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,

            ".png" => bytesRead >= 8
                && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,

            ".gif" => bytesRead >= 6
                && header[0] == (byte)'G' && header[1] == (byte)'I' && header[2] == (byte)'F'
                && header[3] == (byte)'8' && (header[4] == (byte)'7' || header[4] == (byte)'9')
                && header[5] == (byte)'a',

            ".webp" => bytesRead >= 12
                && header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F'
                && header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P',

            _ => false
        };

        if (!isValid)
            throw new ArgumentException("Nội dung tệp không phải là ảnh hợp lệ hoặc không khớp với định dạng tệp.");
    }
}
