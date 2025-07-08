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
    // 路由設定為 /api/products/{productId}/reviews，非常語意化
    [Route("api/products/{productId}/reviews")]
    [ApiController]
    public class ReviewsController : ControllerBase
    {
        private readonly TeamDb2Context _context;

        public ReviewsController(TeamDb2Context context)
        {
            _context = context;
        }

        // GET: api/products/5/reviews (取得某個產品的所有公開評論)
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ReviewDto>>> GetReviewsForProduct(int productId)
        {
            var reviewDtos = await _context.Reviews
                .Where(r => r.ProductsId == productId && r.Status == true)
                .Include(r => r.User)
                .Include(r => r.Admin)
                .Include(r => r.Product) // 載入 Product 以取得 ProductName
                .Include(r => r.ReviewAttachments)
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new ReviewDto
                {
                    ReviewId = r.ReviewId,
                    ProductId = r.ProductsId,
                    ProductName = r.Product.Name, // 從關聯的 Product 物件取得名稱
                    UserId = r.UserId,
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

            var review = new Review
            {
                Rating = createDto.Rating,
                Comment = createDto.Comment,
                UserId = currentUserId,
                ProductsId = productId,
                CreatedAt = DateTime.UtcNow,
                Status = true,
            };
            _context.Reviews.Add(review);
            await _context.SaveChangesAsync();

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
                            ReviewId = review.ReviewId,
                            FilePath = Path.Combine("/uploads/reviews", uniqueFileName).Replace('\\', '/'),
                            FileName = file.FileName,
                            FileType = file.ContentType,
                            UploadedAt = DateTime.UtcNow
                        };
                        _context.ReviewAttachments.Add(attachment);
                    }
                }
                await _context.SaveChangesAsync();
            }

            var newReviewWithDetails = await _context.Reviews
                .Include(r => r.User)
                .Include(r => r.Product)
                .Include(r => r.ReviewAttachments)
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.ReviewId == review.ReviewId);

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

            // 我們需要一個可以取得單一評論詳情的方法來當作 CreatedAtAction 的目標
            // 這裡暫時指向 GetReviewsForProduct，並回傳新建立的物件
            return CreatedAtAction(nameof(GetReviewsForProduct), new { productId = review.ProductsId }, reviewDto);
        }
    }
}
