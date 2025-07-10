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
            // --- 👇👇👇會員ID 記得改👇👇👇 ---
            var currentUserId = 1; // 之後從 Token 拿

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
                    CurrentUserVote = r.ReviewHelpfulnesses
                               .Where(h => h.UserId == currentUserId)
                               .Select(h => (bool?)h.VoteType)
                               .FirstOrDefault(),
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
        [HttpPost]
        public async Task<ActionResult<ReviewDto>> PostReview(int productId, [FromForm] ReviewCreateDto createDto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var currentUserId = 1; // 之後從 Token 拿

            // 建立主要的 Review 物件
            var review = new Review
            {
                Rating = createDto.Rating,
                Comment = createDto.Comment,
                UserId = currentUserId,
                ProductsId = productId,
                CreatedAt = DateTime.UtcNow,
                Status = true, // 新評論預設為公開
            };
            _context.Reviews.Add(review);
            await _context.SaveChangesAsync(); // 第一次儲存，目的是為了取得 review.ReviewId

            // 處理檔案上傳 (如果使用者有提供檔案)
            if (createDto.Files != null && createDto.Files.Count > 0)
            {
                foreach (var file in createDto.Files)
                {
                    if (file.Length > 0)
                    {
                        var uniqueFileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);
                        var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "reviews");
                        Directory.CreateDirectory(uploadsFolder);
                        var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                        using (var fileStream = new FileStream(filePath, FileMode.Create))
                        {
                            await file.CopyToAsync(fileStream);
                        }

                        var attachment = new ReviewAttachment
                        {
                            ReviewId = review.ReviewId, // 關聯到剛剛建立的 Review
                            FilePath = Path.Combine("/uploads/reviews", uniqueFileName).Replace('\\', '/'),
                            FileName = file.FileName,
                            FileType = file.ContentType,
                            UploadedAt = DateTime.UtcNow
                        };
                        _context.ReviewAttachments.Add(attachment);
                    }
                }
                await _context.SaveChangesAsync(); // 第二次儲存，寫入所有附件的紀錄
            }

            // 為了回傳完整的 DTO，重新查詢一次以包含所有關聯資料
            var newReviewWithDetails = await _context.Reviews
                .Include(r => r.User)
                .Include(r => r.Product)
                .Include(r => r.ReviewAttachments)
                .AsNoTracking() // 因為只是為了讀取，不需要追蹤變化，效能較好
                .FirstOrDefaultAsync(r => r.ReviewId == review.ReviewId);

            // 將最終結果轉換成 DTO
            var reviewDto = new ReviewDto
            {
                ReviewId = newReviewWithDetails.ReviewId,
                ProductId = newReviewWithDetails.ProductsId,
                ProductName = newReviewWithDetails.Product.Name,
                UserId = newReviewWithDetails.UserId,
                UserName = newReviewWithDetails.User.Name,
                Rating = newReviewWithDetails.Rating,
                Comment = newReviewWithDetails.Comment,
                CreatedAt = newReviewWithDetails.CreatedAt,
                Status = newReviewWithDetails.Status,
                Attachments = newReviewWithDetails.ReviewAttachments.Select(a => new ReviewAttachmentDto
                {
                    FilePath = a.FilePath,
                    FileName = a.FileName
                }).ToList()
            };

            // 回傳 201 Created，並附上新資源的資料與位置
            return CreatedAtAction(nameof(GetReviewsForProduct), new { productId = review.ProductsId }, reviewDto);
        }
    

        // --- 👇👇👇【檢舉嚕】👇👇👇 ---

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

        // POST: api/reviews/5/report (使用者檢舉一則評論)
        [HttpPost("reviews/{reviewId}/report")]
        public async Task<IActionResult> ReportReview(int reviewId, [FromBody] ReviewReportCreateDto reportDto)
        {
            // 【重要】這裡需要拿到當前登入的使用者 ID
            // 現在你用的是固定的 1，未來會從 JWT Token 或 Session 中解析出來
            var currentUserId = 1;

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

        // --- 👇👇👇【有用 沒用嚕】👇👇👇 
        // POST: api/reviews/5/helpfulness---路由改成以 / 開頭的絕對路徑，避免與 Controller 的路由衝突
        [HttpPost("reviews/{reviewId}/helpfulness")]
        public async Task<IActionResult> VoteForReview(int reviewId, [FromBody] ReviewHelpfulnessDto helpfulnessDto)
        {
            // 【重要】這裡需要拿到當前登入的使用者 ID
            var currentUserId = 1; // 之後從 JWT Token 或 Session 中解析

            var reviewExists = await _context.Reviews.AnyAsync(r => r.ReviewId == reviewId);
            if (!reviewExists)
            {
                return NotFound("找不到指定的評論。");
            }

            var existingVote = await _context.ReviewHelpfulnesses
                .FirstOrDefaultAsync(h => h.ReviewId == reviewId && h.UserId == currentUserId);

            if (existingVote != null)
            {
                // 【優化】只有在投票狀態改變時才更新，避免不必要的資料庫寫入
                if (existingVote.VoteType != helpfulnessDto.IsHelpful)
                {
                    existingVote.VoteType = helpfulnessDto.IsHelpful;
                }
            }
            else
            {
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

            // --- 👇👇👇【核心修改】👇👇👇 ---
            // 在儲存變更後，重新計算一次這則評論最新的「讚」總數
            var newHelpfulnessCount = await _context.ReviewHelpfulnesses
                .CountAsync(h => h.ReviewId == reviewId && h.VoteType == true);

            // 將最新的讚數連同成功訊息一起回傳給前端
            return Ok(new
            {
                message = "投票成功！",
                newCount = newHelpfulnessCount // 前端可以從 response.data.newCount 拿到這個值
            });
        }
    }
}
