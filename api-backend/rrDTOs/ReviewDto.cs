//  (用於顯示評論)
using System.ComponentModel.DataAnnotations;

namespace api_backend.rrDOTs
{
    public class ReviewDto
    {
        public int ReviewId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } // 來自關聯的 Product Table
        public int UserId { get; set; }
        public string UserName { get; set; } // 來自關聯的 User Table
        public int Rating { get; set; }
        public string? Comment { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool Status { get; set; }

        // 官方回應相關
        public string? Response { get; set; }
        public string? AdminName { get; set; } // 來自關聯的 Admin Table
        public DateTime? RespondedAt { get; set; }

        // 附件列表
        public List<ReviewAttachmentDto> Attachments { get; set; } = new List<ReviewAttachmentDto>();

        // 有幫助 沒幫助
        public int HelpfulnessCount { get; set; }
    }

    public class ReviewAttachmentDto
    {
        public string FilePath { get; set; }
        public string FileName { get; set; }
    }

    // 用於「顯示」檢舉原因選項的 DTO
    public class ReportReasonDto
    {
        public int ReasonTypeId { get; set; }
        public string ReasonName { get; set; }
    }

    // 用於「接收」使用者提交檢舉的 DTO
    public class ReviewReportCreateDto
    {
        [Required]
        public int ReasonTypeId { get; set; }

        [StringLength(500)]
        public string? ReasonComment { get; set; }
    }
}