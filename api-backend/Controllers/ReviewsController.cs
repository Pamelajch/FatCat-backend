using api_backend.Models;
using api_backend.rrDOTs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace api_backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ReviewsController : ControllerBase
    {
        private readonly TeamDb2Context _context;

        public ReviewsController(TeamDb2Context context)
        {
            _context = context;
        }

        // GET: api/Reviews
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ReviewDto>>> GetReviews()
        {
            var reviewDtos = await _context.Reviews
                .Where(r => r.Status == true) // 通常只顯示公開的評論
                .Include(r => r.User)
                .Include(r => r.Admin)
                .Include(r => r.ReviewAttachments)
                .Select(r => new ReviewDto
                {
                    ReviewId = r.ReviewId,
                    ProductId = r.ProductsId,
                    UserName = r.User.Name,
                    Rating = r.Rating,
                    Comment = r.Comment,
                    CreatedAt = r.CreatedAt,
                    Status = r.Status,
                    Response = r.Response,
                    AdminName = r.Admin.Name,
                    RespondedAt = r.RespondedAt,
                    Attachments = r.ReviewAttachments.Select(a => new ReviewAttachmentDto
                    {
                        FilePath = a.FilePath,
                        FileName = a.FileName
                    }).ToList()
                })
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            return Ok(reviewDtos);
        }

        // GET: api/Reviews/5
        [HttpGet("{id}")]
        public async Task<ActionResult<ReviewDto>> GetReview(int id)
        {
            var review = await _context.Reviews
                .Include(r => r.User)
                .Include(r => r.Admin)
                .Include(r => r.ReviewAttachments)
                .FirstOrDefaultAsync(r => r.ReviewId == id);

            if (review == null)
            {
                return NotFound();
            }

            var reviewDto = new ReviewDto
            {
                ReviewId = review.ReviewId,
                ProductId = review.ProductsId,
                UserName = review.User.Name,
                Rating = review.Rating,
                Comment = review.Comment,
                CreatedAt = review.CreatedAt,
                Status = review.Status,
                Response = review.Response,
                AdminName = review.Admin?.Name,
                RespondedAt = review.RespondedAt,
                Attachments = review.ReviewAttachments.Select(a => new ReviewAttachmentDto
                {
                    FilePath = a.FilePath,
                    FileName = a.FileName
                }).ToList()
            };

            return Ok(reviewDto);
        }

        // POST: api/Reviews (假設使用者新增，路由可再依需求調整)
        [HttpPost]
        public async Task<ActionResult<ReviewDto>> PostReview([FromForm] ReviewCreateDto createDto)
        {
            // --- 步驟 1: 驗證輸入 ---
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            // --- 步驟 2: 準備並儲存主要的評論資料 ---
            var currentUserId = 1; // 之後從 Token 拿
            var productIdForReview = 1; // 假設是針對1號商品

            var review = new Review
            {
                Rating = createDto.Rating,
                Comment = createDto.Comment,
                UserId = currentUserId,
                ProductsId = productIdForReview,
                CreatedAt = DateTime.UtcNow,
                Status = true,
            };

            _context.Reviews.Add(review);
            await _context.SaveChangesAsync(); // 第一次儲存，目的是為了取得 review.ReviewId

            // --- 步驟 3: 處理檔案上傳 (如果使用者有提供檔案) ---
            if (createDto.Files != null && createDto.Files.Count > 0)
            {
                foreach (var file in createDto.Files)
                {
                    if (file.Length > 0)
                    {
                        // 為了安全，產生一個獨一無二的檔名
                        var uniqueFileName = Guid.NewGuid().ToString() + "_" + Path.GetExtension(file.FileName);

                        // 設定檔案儲存的路徑 (例如：專案根目錄下的 wwwroot/uploads/reviews)
                        var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "reviews");
                        Directory.CreateDirectory(uploadsFolder); // 確保資料夾存在
                        var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                        // 將使用者上傳的檔案寫入到伺服器的指定路徑
                        using (var fileStream = new FileStream(filePath, FileMode.Create))
                        {
                            await file.CopyToAsync(fileStream);
                        }

                        // 建立對應的附件紀錄
                        var attachment = new ReviewAttachment
                        {
                            ReviewId = review.ReviewId, // 關聯到剛剛建立的 Review
                            FilePath = Path.Combine("/uploads/reviews", uniqueFileName).Replace('\\', '/'), // 儲存相對路徑給前端用
                            FileName = file.FileName, // 儲存原始檔名
                            FileType = file.ContentType,
                            UploadedAt = DateTime.UtcNow
                        };
                        _context.ReviewAttachments.Add(attachment);
                    }
                }
                await _context.SaveChangesAsync(); // 第二次儲存，寫入所有附件的紀錄
            }

            // --- 步驟 4: 為了回傳完整的 DTO，重新查詢一次以包含所有關聯資料 ---
            var newReviewWithDetails = await _context.Reviews
                .Include(r => r.User)
                .Include(r => r.ReviewAttachments) // 包含剛剛新增的附件
                .AsNoTracking() // 因為只是為了讀取，不需要追蹤變化，效能較好
                .FirstOrDefaultAsync(r => r.ReviewId == review.ReviewId);

            // --- 步驟 5: 將最終結果轉換成 DTO ---
            var reviewDto = new ReviewDto
            {
                ReviewId = newReviewWithDetails.ReviewId,
                ProductId = newReviewWithDetails.ProductsId,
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

            // --- 步驟 6: 回傳 201 Created，並附上新資源的資料與位置 ---
            return CreatedAtAction(nameof(GetReview), new { id = review.ReviewId }, reviewDto);
        }

        // PUT: api/reviews/admin-response/5 (管理員回覆)
        [HttpPut("admin-response/{id}")]
        public async Task<IActionResult> UpdateAdminResponse(int id, [FromBody] AdminReviewResponseDto responseDto)
        {
            var review = await _context.Reviews.FindAsync(id);
            if (review == null)
            {
                return NotFound();
            }

            var adminId = 2; // 之後從 Token 拿

            review.Response = responseDto.Response;
            review.Status = responseDto.Status;
            review.AdminId = adminId;
            review.RespondedAt = System.DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/Reviews/5 (軟刪除)
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteReview(int id)
        {
            var review = await _context.Reviews.FindAsync(id);
            if (review == null)
            {
                return NotFound();
            }

            review.Status = false; // 軟刪除
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool ReviewExists(int id)
        {
            return _context.Reviews.Any(e => e.ReviewId == id);
        }
    }
}