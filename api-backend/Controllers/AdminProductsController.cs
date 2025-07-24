using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using api_backend.Models;
using api_backend.Models.DTO;

namespace api_backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AdminProductsController : ControllerBase
    {
        private readonly TeamDb2Context _context;

        public AdminProductsController(TeamDb2Context context)
        {
            _context = context;
        }

        // GET: api/AdminProducts
        [HttpGet]
        public async Task<ActionResult<IEnumerable<object>>> GetProducts()
        {
            var products = await _context.Products
                .Where(p => p.IsDeleted == 0) // 篩掉被軟刪的
                .Include(p => p.Category)
                .Include(p => p.Sort)
                .Include(p => p.ProductImages)
                .Select(p => new
                {
                    p.ProductsId,
                    p.Name,
                    p.Price,
                    p.Stock,
                    p.Status,
                    IsAvailable = p.Status == 1,
                    StatusText = p.Status == 1 ? "上架中" : "已下架",
                    CategoryId = p.CategoryId,
                    CategoryName = p.Category.Name,
                    SortId = p.SortId,
                    SortName = p.Sort.Name,
                    MainImage = "/ProductImages/" +
                        (p.ProductImages.FirstOrDefault(i => i.IsMain == 1).ImageUrl ?? "default.jpg")
                })
                .ToListAsync();

            return Ok(products);
        }

        // PATCH: api/AdminProducts/ToggleStatus/5
        [HttpPatch("ToggleStatus/{id}")]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            // 切換 Status（1 = 上架, 0 = 下架）
            product.Status = (byte)(product.Status == 1 ? 0 : 1);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "狀態已更新",
                newStatus = product.Status,
                isAvailable = product.Status == 1,
                statusText = product.Status == 1 ? "上架中" : "已下架"
            });
        }

        // GET: api/AdminProducts/5
        [HttpGet("{id}")]
        public async Task<ActionResult<object>> GetProduct(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Sort)
                .Include(p => p.ProductImages)
                .Where(p => p.ProductsId == id)
                .Select(p => new
                {
                    p.ProductsId,
                    p.Name,
                    p.Description,
                    p.Price,
                    p.Stock,
                    Status = p.Status, // 0 or 1
                    CategoryId = p.CategoryId,
                    SortId = p.SortId,
                    StockAlert = p.StockAlert,
                    LowerthanAlert = p.LowerthanAlert,
                    Images = p.ProductImages.Select(img => new
                    {
                        img.ProductImagesId,
                        ImageUrl = "/ProductImages/" + img.ImageUrl,
                        img.IsMain
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            if (product == null)
            {
                return NotFound();
            }

            return Ok(product);
        }

        // GET: api/AdminProducts/{id}/tags
        [HttpGet("{id}/tags")]
        public async Task<ActionResult<IEnumerable<object>>> GetProductTags(int id)
        {
            var tags = await _context.ProductTags
                .Where(pt => pt.ProductId == id)
                .Include(pt => pt.Tag)
                .Select(pt => new {
                    pt.Tag.TagsId,
                    pt.Tag.Name
                })
                .ToListAsync();

            return Ok(tags);
        }

        //廚餘桶功能
        // GET: api/AdminProducts/deleted
        [HttpGet("deleted")]
        public async Task<ActionResult<IEnumerable<object>>> GetDeletedProducts()
        {
            return await _context.Products
                .Where(p => p.IsDeleted == 1)
                .Include(p => p.Category)
                .Include(p => p.Sort)
                .Select(p => new {
                    p.ProductsId,
                    p.Name,
                    p.Price,
                    p.Stock,
                    CategoryName = p.Category.Name,
                    SortName = p.Sort.Name,
                    p.UpdatedAt
                })
                .ToListAsync();
        }

        //復原被刪除的商品
        // POST: api/AdminProducts/{id}/restore
        [HttpPost("{id}/restore")]
        public async Task<IActionResult> RestoreProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            product.IsDeleted = 0;
            product.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // PUT: api/AdminProducts/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        public async Task<IActionResult> PutProduct(int id, AdminProductEditDto dto)
        {
            var product = await _context.Products
                .Include(p => p.ProductImages)
                .FirstOrDefaultAsync(p => p.ProductsId == id);

            if (product == null) return NotFound();

            // 更新基本欄位
            product.Name = dto.Name;
            product.Description = dto.Description;
            product.Price = dto.Price;
            product.Stock = dto.Stock;
            product.Status = dto.Status;
            product.CategoryId = dto.CategoryId;
            product.SortId = dto.SortId;
            product.StockAlert = dto.StockAlert;
            product.LowerthanAlert = dto.LowerthanAlert;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        // 更新商品標籤
        // PUT: api/AdminProducts/{id}/tags
        [HttpPut("{id}/tags")]
        public async Task<IActionResult> UpdateProductTags(int id, [FromBody] List<int> tagIds)
        {
            // 先刪除現有的關聯
            var existingTags = _context.ProductTags.Where(pt => pt.ProductId == id);
            _context.ProductTags.RemoveRange(existingTags);

            // 新增新的關聯
            foreach (var tagId in tagIds.Distinct())
            {
                _context.ProductTags.Add(new ProductTag
                {
                    ProductId = id,
                    TagId = tagId
                });
            }

            await _context.SaveChangesAsync();
            return NoContent();
        }

        //上傳新圖片
        [HttpPost("{id}/images")]
        public async Task<IActionResult> UploadProductImage(int id, IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("請提供圖片");

            // ✅ 確保沒有夾帶路徑
            var safeFileName = Path.GetFileName(file.FileName);

            var savePath = Path.Combine("wwwroot", "ProductImages", safeFileName);

            using (var stream = new FileStream(savePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var image = new ProductImage
            {
                ProductId = id,
                ImageUrl = safeFileName, // ← 只儲存檔名
                IsMain = 0
            };

            _context.ProductImages.Add(image);
            await _context.SaveChangesAsync();

            return Ok(image);
        }

        //設定主圖片
        [HttpPost("images/{imageId}/set-main")]
        public async Task<IActionResult> SetMainImage(int imageId)
        {
            var image = await _context.ProductImages.FindAsync(imageId);
            if (image == null) return NotFound();

            // 先把同商品的所有圖片 IsMain 設為 0
            var images = _context.ProductImages
                .Where(i => i.ProductId == image.ProductId);

            foreach (var img in images)
            {
                img.IsMain = 0;
            }

            image.IsMain = 1;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        //刪除圖片
        [HttpDelete("images/{imageId}")]
        public async Task<IActionResult> DeleteImage(int imageId)
        {
            var image = await _context.ProductImages.FindAsync(imageId);
            if (image == null) return NotFound();

            // === 刪除實體圖片檔案 ===
            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "ProductImages", image.ImageUrl);

            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            // === 刪除資料庫紀錄 ===
            _context.ProductImages.Remove(image);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // POST: api/AdminProducts
        // 新增商品
        [HttpPost]
        public async Task<IActionResult> CreateProduct([FromBody] CreateProductDto dto)
        {
            var product = new Product
            {
                Name = dto.Name,
                Description = dto.Description,
                Price = dto.Price,
                Stock = dto.Stock,
                Status = dto.Status,               // ← 對應 Status byte 欄位
                CategoryId = dto.CategoryId,
                SortId = dto.SortId,
                SortOrder = dto.SortOrder,
                StockAlert = dto.StockAlert,
                LowerthanAlert = dto.LowerthanAlert,
                IsDeleted = 0,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync(); // 要先 Save 才有 ProductId 可用

            foreach (var img in dto.Images)
            {
                // 確保只保留檔名，移除任何資料夾路徑
                var fileName = Path.GetFileName(img.ImageUrl);

                _context.ProductImages.Add(new ProductImage
                {
                    ProductId = product.ProductsId,
                    ImageUrl = fileName,
                    IsMain = (byte)(img.IsMain ? 1 : 0)
                });
            }

            foreach (var tagId in dto.Tags)
            {
                _context.ProductTags.Add(new ProductTag
                {
                    ProductId = product.ProductsId,
                    TagId = tagId
                });
            }

            await _context.SaveChangesAsync();

            return Ok(new { message = "商品新增成功", productId = product.ProductsId });
        }

        // POST: api/AdminProducts
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        //[HttpPost]
        //public async Task<ActionResult<Product>> PostProduct(Product product)
        //{
        //    _context.Products.Add(product);
        //    await _context.SaveChangesAsync();

        //    return CreatedAtAction("GetProduct", new { id = product.ProductsId }, product);
        //}

        // DELETE: api/AdminProducts/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            // 改成軟刪除
            product.IsDeleted = 1; // byte 型別，用 1 表示刪除
            product.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool ProductExists(int id)
        {
            return _context.Products.Any(e => e.ProductsId == id);
        }
    }
}
