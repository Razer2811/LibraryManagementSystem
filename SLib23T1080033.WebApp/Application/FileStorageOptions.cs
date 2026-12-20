namespace SLib23T1080033.WebApp.Application;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string RootPath { get; set; } = string.Empty;
    public string RequestPath { get; set; } = "/uploads";
    public string BookCoversFolder { get; set; } = "books";
    public string AvatarsFolder { get; set; } = "avatar";
    public long MaxImageSizeBytes { get; set; } = 5 * 1024 * 1024;

    public string NormalizedRequestPath
    {
        get
        {
            var trimmed = (RequestPath ?? "/uploads").Trim().Trim('/');
            return string.IsNullOrEmpty(trimmed) ? "/uploads" : $"/{trimmed}";
        }
    }

    public string ResolveRootPath(string contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(RootPath))
        {
            throw new InvalidOperationException(
                $"Chưa cấu hình '{SectionName}:RootPath' trong appsettings.json.");
        }

        var trimmed = RootPath.Trim();
        return Path.IsPathRooted(trimmed)
            ? Path.GetFullPath(trimmed)
            : Path.GetFullPath(Path.Combine(contentRootPath, trimmed));
    }

    public static string NormalizeSubFolder(string folder, string fallback)
    {
        var cleaned = (folder ?? string.Empty).Trim().Trim('/', '\\');
        if (string.IsNullOrWhiteSpace(cleaned)
            || cleaned.Contains("..", StringComparison.Ordinal)
            || cleaned.IndexOfAny(['/', '\\']) >= 0)
        {
            return fallback;
        }

        return cleaned;
    }
}
