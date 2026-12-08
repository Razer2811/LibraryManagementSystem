using SLib23T1080033.Models.Entities;

namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// DTO mở rộng từ <see cref="BookCopy"/> kèm tên đầu sách và thông tin vị trí lưu trữ.
/// </summary>
public class BookCopyDTO : BookCopy
{
    public string BookTitle { get; set; } = string.Empty;
    public string? LocationCode { get; set; }
    public string? LocationName { get; set; }
    public string? Floor { get; set; }
    public string? Room { get; set; }
    public string? Shelf { get; set; }

    public string LocationDisplay
    {
        get
        {
            if (LocationId is null)
                return "Chưa xếp vị trí";

            var parts = new[] { Floor, Room, Shelf }
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToArray();

            if (parts.Length > 0)
                return string.Join(" · ", parts);

            return string.IsNullOrWhiteSpace(LocationName)
                ? $"Vị trí #{LocationId}"
                : LocationName;
        }
    }
}
