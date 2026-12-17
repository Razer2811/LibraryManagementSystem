using System;

namespace SLib23T1080033.Models.Entities
{
    /// <summary>
    /// Biểu diễn một phiếu tạm (yêu cầu lấy sách) trước khi độc giả cầm sách ra quầy quét mã vạch lập phiếu mượn chính thức.
    /// Ánh xạ tương ứng với bảng dbo.LoanRequests.
    /// </summary>
    public class LoanRequest
    {
        public int LoanRequestId { get; set; }
        public string RequestCode { get; set; } = string.Empty;
        public int MemberId { get; set; }
        public int? EmployeeId { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public string RequestStatus { get; set; } = "Pending";
        public int? ConvertedLoanId { get; set; }
        public DateTime? ConvertedAt { get; set; }
        public int? ConvertedByEmployeeId { get; set; }
        public string? Notes { get; set; }
    }
}
