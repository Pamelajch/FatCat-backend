using System.ComponentModel.DataAnnotations;

namespace api_backend.rrDTOs
{
    // 用於「顯示」檢舉原因選項的 DTO
    public class ReportReasonDto
    {
        public int ReasonTypeId { get; set; }
        public string ReasonName { get; set; }
    }
}