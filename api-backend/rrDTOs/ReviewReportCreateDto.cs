using System.ComponentModel.DataAnnotations;

namespace api_backend.rrDTOs
{
    // 用於「接收」使用者提交檢舉的 DTO
    public class ReviewReportCreateDto
    {
        [Required]
        public int ReasonTypeId { get; set; }

        [StringLength(500)]
        public string? ReasonComment { get; set; }
    }
}
