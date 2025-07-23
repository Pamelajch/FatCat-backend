// 檔案： Hubs/ChatHub.cs (最終修正版)

using api_backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace api_backend.Hubs
{
    [Authorize] // 為整個 Hub 加上驗證
    public class ChatHub : Hub
    {
        private static readonly ConcurrentDictionary<string, string> UserConnections = new();
        private static readonly ConcurrentDictionary<string, string> AdminConnections = new();
        private readonly ILogger<ChatHub> _logger;
        private readonly TeamDb2Context _context;

        // 【修改處】確認建構函式有注入 DbContext
        public ChatHub(ILogger<ChatHub> logger, TeamDb2Context context)
        {
            _logger = logger;
            _context = context;
        }

        private string GetCurrentPrincipalId()
        {
            var id = Context.User.FindFirst("AdminId")?.Value;
            if (string.IsNullOrEmpty(id))
            {
                id = Context.User.FindFirst("UserId")?.Value;
            }
            return id;
        }

        public async Task JoinAsUser()
        {
            var userId = GetCurrentPrincipalId();

            await Groups.AddToGroupAsync(Context.ConnectionId, "LiveStreamViewers");
            UserConnections[Context.ConnectionId] = userId;
            await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}");

            _logger.LogInformation("已登入使用者 {UserId} 已加入直播間", userId);
            await Clients.Group("Admins").SendAsync("UserOnline", userId);
        }

        public async Task JoinAsAdmin()
        {
            var adminId = GetCurrentPrincipalId();
            if (string.IsNullOrEmpty(adminId)) return;

            AdminConnections[Context.ConnectionId] = adminId;
            await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
            _logger.LogInformation("管理員 {AdminId} 已上線", adminId);

            var onlineUsers = UserConnections.Values.Distinct().ToList();
            await Clients.Caller.SendAsync("OnlineUsersList", onlineUsers);
        }

        public async Task SendMessageToAdmin(string message)
        {
            var userId = GetCurrentPrincipalId();
            if (string.IsNullOrEmpty(userId)) return;

            _logger.LogInformation("收到使用者 {UserId} 的訊息: '{Message}'", userId, message);
            var messageData = new { userId, message, timestamp = DateTime.Now.ToString("o"), type = "user" };
            await Clients.Group("Admins").SendAsync("ReceiveMessage", messageData);
        }

        public async Task SendMessageToUser(string targetUserId, string message)
        {
            var adminId = GetCurrentPrincipalId();
            if (string.IsNullOrEmpty(adminId)) return;

            _logger.LogInformation("管理員 {AdminId} 發送訊息給使用者 {UserId}", adminId, targetUserId);
            var messageData = new { adminId, message, timestamp = DateTime.Now.ToString("o"), type = "admin" };
            await Clients.Group($"User_{targetUserId}").SendAsync("ReceiveMessage", messageData);
        }

        // ========================================================================
        // 【新增的主打商品功能方法】
        // ========================================================================
        public async Task FeatureProduct(string productIdStr)
        {
            var adminId = GetCurrentPrincipalId();
            _logger.LogInformation("管理員 {AdminId} 嘗試主打商品 ID: {ProductId}", adminId, productIdStr);

            if (!int.TryParse(productIdStr, out var productId))
            {
                await Clients.Caller.SendAsync("FeatureProductFailed", "無效的商品 ID 格式。");
                return;
            }

            var product = await _context.Products
                .Where(p => p.ProductsId == productId)
                .Select(p => new {
                    Id = p.ProductsId,
                    Name = p.Name,
                    ImageUrl = p.ProductImages.OrderBy(img => img.IsMain == 1 ? 0 : 1).Select(img => img.ImageUrl).FirstOrDefault(),
                    Price = p.Price
                })
                .FirstOrDefaultAsync();

            if (product == null)
            {
                await Clients.Caller.SendAsync("FeatureProductFailed", $"找不到 ID 為 {productId} 的商品。");
                return;
            }

            await Clients.Group("LiveStreamViewers").SendAsync("ReceiveFeaturedProduct", product);
            _logger.LogInformation("已成功向所有觀眾主打商品: {ProductName}", product.Name);
        }

        public async Task ClearFeaturedProduct()
        {
            var adminId = GetCurrentPrincipalId();
            _logger.LogInformation("管理員 {AdminId} 清除主打商品", adminId);
            await Clients.Group("LiveStreamViewers").SendAsync("ReceiveClearProduct");
        }

        public override async Task OnDisconnectedAsync(Exception exception)
        {
            // ... (此方法維持不變)
        }
    }
}