// Controllers/jjTESTController.cs
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using api_backend.Models;

namespace api_backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class jjTESTController : ControllerBase
    {
        private readonly TeamDb2Context _context;

        public jjTESTController(TeamDb2Context context)
        {
            _context = context;
        }

        // GET: api/jjTEST/my-orders
        [HttpGet("my-orders")]
        [Authorize]
        public async Task<IActionResult> GetMyOrders()
        {
            try
            {
                // 從JWT Token取得UserId
                var userIdClaim = User.FindFirst("UserId")?.Value;
                if (string.IsNullOrEmpty(userIdClaim) || !int.TryParse(userIdClaim, out int userId))
                {
                    return Unauthorized(new
                    {
                        success = false,
                        message = "無效的認證Token"
                    });
                }

                // 查詢該用戶的訂單（只取前5筆作為範例）
                var orders = await _context.Orders
                    .Where(o => o.UserId == userId)
                    .OrderByDescending(o => o.Orderdate)
                    .Take(5)
                    .Select(o => new
                    {
                        orderId = o.OrderId,
                        orderDate = o.Orderdate.ToString("yyyy-MM-dd"),
                        totalAmount = o.TotalAmount,
                        payableAmount = o.PayableAmount,
                        location = o.Location
                    })
                    .ToListAsync();

                // 回傳簡單的JSON格式
                return Ok(new
                {
                    success = true,
                    message = $"取得用戶ID {userId} 的訂單成功",
                    data = new
                    {
                        userId = userId,
                        orderCount = orders.Count,
                        orders = orders
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "伺服器錯誤",
                    error = ex.Message
                });
            }
        }
    }
}