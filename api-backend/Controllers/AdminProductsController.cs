using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using api_backend.Models;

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

        // PUT: api/AdminProducts/5
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPut("{id}")]
        public async Task<IActionResult> PutProduct(int id, Product product)
        {
            if (id != product.ProductsId)
            {
                return BadRequest();
            }

            _context.Entry(product).State = EntityState.Modified;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ProductExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }

            return NoContent();
        }

        // POST: api/AdminProducts
        // To protect from overposting attacks, see https://go.microsoft.com/fwlink/?linkid=2123754
        [HttpPost]
        public async Task<ActionResult<Product>> PostProduct(Product product)
        {
            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return CreatedAtAction("GetProduct", new { id = product.ProductsId }, product);
        }

        // DELETE: api/AdminProducts/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        private bool ProductExists(int id)
        {
            return _context.Products.Any(e => e.ProductsId == id);
        }
    }
}
