namespace SLib23T1080033.Models.Entities
{
    /// <summary>
    /// Biểu diễn một đầu sách yêu cầu lấy trong phiếu tạm, kèm vị trí kệ gợi ý và bản sao thực tế khớp được khi chốt phiếu.
    /// Ánh xạ tương ứng với bảng dbo.LoanRequestItems.
    /// </summary>
    public class LoanRequestItem
    {
        public int LoanRequestItemId { get; set; }
        public int LoanRequestId { get; set; }
        public int BookId { get; set; }
        public string? LocationSummary { get; set; }
        public int? MatchedBookCopyId { get; set; }
        public string ItemStatus { get; set; } = "Pending";
        public string? Notes { get; set; }
    }
}
