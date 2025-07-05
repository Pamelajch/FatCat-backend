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
        public async Task<ActionResult<ReviewDto>> PostReview([FromBody] ReviewCreateDto createDto)
        {
            var currentUserId = 1; // 之後從 Token 拿
            var productIdForReview = 1; // 假設是針對1號商品

            var review = new Review
            {
                Rating = createDto.Rating,
                Comment = createDto.Comment,
                UserId = currentUserId,
                ProductsId = productIdForReview,
                CreatedAt = System.DateTime.UtcNow,
                Status = true,
            };

            _context.Reviews.Add(review);
            await _context.SaveChangesAsync();

            // 為了回傳完整的 DTO，我們需要重新查詢一次以包含關聯資料
            var newReview = await _context.Reviews
                .Include(r => r.User)
                .FirstAsync(r => r.ReviewId == review.ReviewId);

            var reviewDto = new ReviewDto
            {
                ReviewId = newReview.ReviewId,
                ProductId = newReview.ProductsId,
                UserName = newReview.User.Name,
                Rating = newReview.Rating,
                Comment = newReview.Comment,
                CreatedAt = newReview.CreatedAt,
                Status = newReview.Status
            };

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