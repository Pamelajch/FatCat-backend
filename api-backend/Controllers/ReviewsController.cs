using api_backend.Models;
using api_backend.rrDOTs;
using Microsoft.AspNetCore.Authorization;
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
        // [Authorize] //先不強制要求登入，讓所有人都能看評論
        public async Task<ActionResult<IEnumerable<ReviewDto>>> GetReviewsForProduct(int productId)
        {
            //  嘗試獲取 UserId
            int? currentUserId = null; // 預設為 null (未登入)
            var userIdStr = User.FindFirst("UserId")?.Value;
            if (!string.IsNullOrEmpty(userIdStr) && int.TryParse(userIdStr, out var parsedUserId))
            {
                currentUserId = parsedUserId; // 如果有登入且 Token 有效，就賦值
            }

            var reviewDtos = await _context.Reviews
                .Where(r => r.ProductsId == productId && r.Status == true)
                .Include(r => r.User)
                .Include(r => r.Admin) // 避免 Admin 為 null 時出錯
                .Include(r => r.Product)
                .Include(r => r.ReviewAttachments)
                .Include(r => r.ReviewHelpfulnesses)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ReviewDto
                {
                    ReviewId = r.ReviewId,
                    ProductId = r.ProductsId,
                    ProductName = r.Product.Name,
                    UserId = r.UserId,
                    UserName = r.User.Name,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    CreatedAt = r.CreatedAt,
                    Status = r.Status,
                    Response = r.Response,
                    AdminName = r.Admin != null ? r.Admin.Name : null, // 👈 加上 null 檢查
                    RespondedAt = r.RespondedAt,
                    HelpfulnessCount = r.ReviewHelpfulnesses.Count(h => h.VoteType == true),
                    CurrentUserVote = currentUserId.HasValue // 只有在 currentUserId 有值 (已登入) 的情況下才去計算
                        ? r.ReviewHelpfulnesses
                             .Where(h => h.UserId == currentUserId.Value)
                             .Select(h => (bool?)h.VoteType)
                             .FirstOrDefault()
                        : null, // 未登入則直接給 null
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
        [Authorize]
        public async Task<ActionResult<ReviewDto>> PostReview(int productId, [FromForm] ReviewCreateDto createDto)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var userIdStr = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var currentUserId))
            {
                return Unauthorized("無效的 Token 或找不到使用者 ID。");
            }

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
        [Authorize] // 強烈建議保持驗證，確保只有登入者能檢舉
        public async Task<IActionResult> ReportReview(int reviewId, [FromBody] ReportSubmissionDto reportDto)
        {
            // 1. 安全地獲取當前登入的使用者 ID
            var userIdStr = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var currentUserId))
            {
                return Unauthorized("無效的 Token 或找不到使用者 ID。");
            }

            // 2. 檢查被檢舉的評論是否存在
            var reviewExists = await _context.Reviews.AnyAsync(r => r.ReviewId == reviewId && r.Status == true);
            if (!reviewExists)
            {
                return NotFound("找不到要檢舉的評論。");
            }

            // 3. 建立新的檢舉報告
            var newReport = new ReviewReport
            {
                ReviewId = reviewId,
                UserId = currentUserId, // 永遠使用從 Token 解析出來的 ID，最安全
                ReasonTypeId = reportDto.ReasonTypeId,
                ReasonComment = reportDto.ReasonComment,
                CreatedAt = DateTime.Now, // 使用你決定的伺服器本地時間
                ReportStatusId = 0,       // 預設為「待處理」
            };

            // 4. 新增到資料庫並儲存
            _context.ReviewReports.Add(newReport);
            await _context.SaveChangesAsync();

            // 5. 回傳成功訊息給前端
            return Ok(new { message = "感謝您的檢舉，我們將會盡快處理。" });
        }

        // --- 👇👇👇【有用 沒用嚕】👇👇👇 
        // POST: api/reviews/5/helpfulness---路由改成以 / 開頭的絕對路徑，避免與 Controller 的路由衝突
        [HttpPost("reviews/{reviewId}/helpfulness")]
        [Authorize]
        public async Task<IActionResult> VoteForReview(int reviewId, [FromBody] ReviewHelpfulnessDto helpfulnessDto)
        {
            var userIdStr = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out var currentUserId))
            {
                return Unauthorized("無效的 Token 或找不到使用者 ID。");
            }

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
