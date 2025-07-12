using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging; // 引用 ILogger
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;

namespace api_backend.Hubs
{
    public class ChatHub : Hub
    {
        // 儲存連線資訊 (ConnectionId -> UserId)
        private static readonly ConcurrentDictionary<string, string> UserConnections = new();
        // 儲存管理員連線
        private static readonly ConcurrentDictionary<string, string> AdminConnections = new();

        // 宣告一個 logger 欄位
        private readonly ILogger<ChatHub> _logger;

        // 👇👇👇【最關鍵的部分】透過建構函式來接收並設定 _logger 👇👇👇
        public ChatHub(ILogger<ChatHub> logger)
        {
            _logger = logger;
        }

        public async Task JoinAsUser(string userId)
        {
            UserConnections[Context.ConnectionId] = userId;
            await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}");
            _logger.LogInformation("使用者 {UserId} 已上線，連線ID: {ConnectionId}", userId, Context.ConnectionId);

            // 通知所有管理員有新用戶上線
            await Clients.Group("Admins").SendAsync("UserOnline", userId);
        }

        public async Task JoinAsAdmin(string adminId)
        {
            AdminConnections[Context.ConnectionId] = adminId;
            await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");
            _logger.LogInformation("管理員 {AdminId} 已上線，連線ID: {ConnectionId}", adminId, Context.ConnectionId);

            // 發送當前在線用戶列表給管理員
            var onlineUsers = UserConnections.Values.Distinct().ToList();
            await Clients.Caller.SendAsync("OnlineUsersList", onlineUsers);
        }

        public async Task SendMessageToAdmin(string userId, string message)
        {
            _logger.LogInformation("[ChatHub] 收到使用者 {UserId} 的訊息: '{Message}'。準備發送給 Admins 群組。", userId, message);

            var messageData = new
            {
                userId = userId, // 改為小寫 u，讓前端 JS 好處理
                message = message,
                timestamp = DateTime.Now.ToString("o"), // 使用 ISO 8601 標準格式
                type = "user"
            };

            // 發送給所有管理員
            await Clients.Group("Admins").SendAsync("ReceiveMessage", messageData);
        }

        public async Task SendMessageToUser(string adminId, string userId, string message)
        {
            _logger.LogInformation("[ChatHub] 收到管理員 {AdminId} 給使用者 {UserId} 的訊息: '{Message}'。", adminId, userId, message);
            var messageData = new
            {
                adminId = adminId, // 改為小寫 a
                message = message,
                timestamp = DateTime.Now.ToString("o"), // 使用 ISO 8601 標準格式
                type = "admin"
            };

            // 發送給特定用戶
            await Clients.Group($"User_{userId}").SendAsync("ReceiveMessage", messageData);
        }

        public override async Task OnDisconnectedAsync(Exception exception)
        {
            // 處理用戶斷線
            if (UserConnections.TryRemove(Context.ConnectionId, out var userId))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"User_{userId}");
                _logger.LogInformation("使用者 {UserId} 已離線。", userId);

                // 檢查該用戶是否還有其他連線
                if (!UserConnections.Values.Contains(userId))
                {
                    await Clients.Group("Admins").SendAsync("UserOffline", userId);
                }
            }

            // 處理管理員斷線
            if (AdminConnections.TryRemove(Context.ConnectionId, out var adminId))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, "Admins");
                _logger.LogInformation("管理員 {AdminId} 已離線。", adminId);
            }

            await base.OnDisconnectedAsync(exception);
        }
    }
}