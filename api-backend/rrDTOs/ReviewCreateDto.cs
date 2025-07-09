// ReviewCreateDto.cs   (用於使用者新增評論)
using System.ComponentModel.DataAnnotations;

namespace api_backend.rrDOTs
{
    public class ReviewCreateDto
    {
        [Required]
        [Range(1, 5)]
        public int Rating { get; set; }

        [MaxLength(2000)]
        public string? Comment { get; set; }

        // 讓前端可以透過 form-data 的形式上傳一或多個檔
        public List<IFormFile>? Files { get; set; }
    }
}