namespace SLib23T1080033.Models.DTOs;

/// <summary>
/// Thông tin bản sao sách phục vụ quét mã vạch / tìm kiếm khi lập phiếu mượn (Form 2).
/// </summary>
public class BookCopyBorrowLookupDTO
{
    public int BookCopyId { get; set; }
    public int BookId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string BookTitle { get; set; } = string.Empty;
    public string? ISBN { get; set; }
    public string AuthorsText { get; set; } = string.Empty;
    public bool BookIsActive { get; set; }
    public string CopyCondition { get; set; } = string.Empty;
    public string CopyStatus { get; set; } = string.Empty;
    public int? LocationId { get; set; }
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
