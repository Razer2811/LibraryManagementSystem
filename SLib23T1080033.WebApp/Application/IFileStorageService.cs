namespace SLib23T1080033.WebApp.Application;

public interface IFileStorageService
{
    Task<string> SaveBookCoverAsync(IFormFile file, CancellationToken cancellationToken = default);
    Task<string> SaveAvatarAsync(IFormFile file, CancellationToken cancellationToken = default);
    void TryDelete(string? webPath);
}
