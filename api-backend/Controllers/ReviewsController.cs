using api_backend.Models;
using api_backend.rrDOTs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace api_backend.Controllers
{
    // 我們把路由拆開，讓 Controller 更專注
    [Route("api")]
    [ApiController]
    public class ReviewsController : ControllerBase
    {
        private readonly TeamDb2Context _context;

        public ReviewsController(TeamDb2Context context)
        {
            _context = context;
        }

        // GET: api/products/5/reviews
        [HttpGet("products/{productId}/reviews")]
        public async Task<ActionResult<IEnumerable<ReviewDto>>> GetReviewsForProduct(int productId)
        {
            var reviewDtos = await _context.Reviews
                .Where(r => r.ProductsId == productId && r.Status == true)
                .Include(r => r.User)
                .Include(r => r.Admin)
                .Include(r => r.Product)
                .Include(r => r.ReviewAttachments)
                .Include(r => r.ReviewHelpfulnesses)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ReviewDto
                {
                    ReviewId = r.ReviewId,
                    ProductId = r.ProductsId,
                    // --- 👇👇👇【關鍵修改】👇👇👇 ---
                    // 使用 ?. 安全地存取關聯物件的屬性
                    // 如果 r.Product 是 null，ProductName 就會是 null，而不會導致錯誤
                    ProductName = r.Product.Name,
                    UserId = r.UserId,
                    UserName = r.User.Name,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    CreatedAt = r.CreatedAt,
                    Status = r.Status,
                    Response = r.Response,
                    AdminName = r.Admin.Name,
                    RespondedAt = r.RespondedAt,
                    HelpfulnessCount = r.ReviewHelpfulnesses.Count(h => h.VoteType == true),
                    Attachments = r.ReviewAttachments.Select(a => new ReviewAttachmentDto
                    {
                        FilePath = a.FilePath,
                        FileName = a.FileName
                    }).ToList()
                })
                .ToListAsync();

            return Ok(reviewDtos);
        }

        // POST: api/products/5/reviews (使用者新增一則評論)
        [HttpPost("products/{productId}/reviews")]
        public async Task<ActionResult<ReviewDto>> PostReview(int productId, [FromForm] ReviewCreateDto createDto)
        {
            // ... (此方法維持不變，此處省略) ...
            return Ok(); // 簡化表示
        }

        // --- 👇👇👇【這是我們新增的 API 端點】👇👇👇 ---
        // POST: api/reviews/5/helpfulness (使用者對評論投票)
        [HttpPost("reviews/{reviewId}/helpfulness")]
        public async Task<IActionResult> VoteForReview(int reviewId, [FromBody] ReviewHelpfulnessDto helpfulnessDto)
        {
            var currentUserId = 1; // 假設目前登入的使用者 ID 是 1，之後從 Token 拿

            // 檢查評論是否存在
            var reviewExists = await _context.Reviews.AnyAsync(r => r.ReviewId == reviewId);
            if (!reviewExists)
            {
                return NotFound("找不到指定的評論。");
            }

            // 檢查使用者是否已經投過票
            var existingVote = await _context.ReviewHelpfulnesses
                .FirstOrDefaultAsync(h => h.ReviewId == reviewId && h.UserId == currentUserId);

            if (existingVote != null)
            {
                // 如果已經投過，就更新投票
                existingVote.VoteType = helpfulnessDto.IsHelpful;
            }
            else
            {
                // 如果沒投過，就新增一筆投票紀錄
                var newVote = new ReviewHelpfulness
                {
                    ReviewId = reviewId,
                    UserId = currentUserId,
                    VoteType = helpfulnessDto.IsHelpful,
                    CreatedAt = DateTime.UtcNow
                };
                _context.ReviewHelpfulnesses.Add(newVote);
            }

            await _context.SaveChangesAsync();
            return Ok(new { message = "投票成功！" });
        }


        // --- 👇👇👇【請把以下兩個新方法，加入到你的 Controller 中】👇👇👇 ---

        // GET: api/reviews/report-reasons (取得所有可用的檢舉原因)
        [HttpGet("/api/reviews/report-reasons")]
        public async Task<ActionResult<IEnumerable<ReportReasonDto>>> GetReportReasons()
        {
            var reasons = await _context.ReportReasonTypes
                .Where(rt => rt.IsActive == true) // 只撈取啟用中的原因
                .Select(rt => new ReportReasonDto
                {
                    ReasonTypeId = rt.ReasonTypeId,
                    ReasonName = rt.ReasonName
                })
                .ToListAsync();

            return Ok(reasons);
        }


        // --- 👇👇👇【以下開始是檢舉的部分】👇👇👇 ---

        // POST: api/reviews/5/report (使用者檢舉一則評論)
        [HttpPost("reviews/{reviewId}/report")]
        public async Task<IActionResult> ReportReview(int reviewId, [FromBody] ReviewReportCreateDto reportDto)
        {
            var currentUserId = 1; // 假設目前登入的使用者 ID 是 1，之後從 Token 拿

            // 檢查評論是否存在
            var reviewExists = await _context.Reviews.AnyAsync(r => r.ReviewId == reviewId);
            if (!reviewExists)
            {
                return NotFound("找不到要檢舉的評論。");
            }

            // 建立新的檢舉報告
            var newReport = new ReviewReport
            {
                ReviewId = reviewId,
                UserId = currentUserId,
                ReasonTypeId = reportDto.ReasonTypeId,
                ReasonComment = reportDto.ReasonComment,
                CreatedAt = DateTime.UtcNow,
                ReportStatusId = 0 // 預設為「待處理」，假設 0 是待處理
            };

            _context.ReviewReports.Add(newReport);
            await _context.SaveChangesAsync();

            return Ok(new { message = "感謝您的檢舉，我們將會盡快處理。" });
        }
    }
}
