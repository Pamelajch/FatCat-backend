// Hubs/ChatHub.cs 的完整檔案

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace api_backend.Hubs
{
    [Authorize] // 為整個 Hub 加上驗證，沒登入的用戶無法連線
    public class ChatHub : Hub
    {
        private static readonly ConcurrentDictionary<string, string> UserConnections = new();
        private static readonly ConcurrentDictionary<string, string> AdminConnections = new();
        private readonly ILogger<ChatHub> _logger;

        public ChatHub(ILogger<ChatHub> logger)
        {
            _logger = logger;
        }

        // 👇👇👇【這就是那個輔助方法】從 Token 中取得使用者或管理員的 ID 👇👇👇
        private string GetCurrentPrincipalId()
        {
            // 優先尋找 "AdminId"，如果找不到，再找 "UserId"
            var id = Context.User.FindFirst("AdminId")?.Value;
            if (string.IsNullOrEmpty(id))
            {
                id = Context.User.FindFirst("UserId")?.Value;
            }
            return id;
        }

        // 所有方法都不再需要前端傳入發送者自己的 ID
        public async Task JoinAsUser()
        {
            var userId = GetCurrentPrincipalId();
            if (string.IsNullOrEmpty(userId)) return;

            UserConnections[Context.ConnectionId] = userId;
            await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}");
            _logger.LogInformation("使用者 {UserId} 已上線", userId); 
            await Clients.Group("Admins").SendAsync("UserOnline", userId);
        }

        public async Task JoinAsAdmin()
        {
            // 未來可以加上更嚴格的角色驗證
            //if (!Context.User.IsInRole("Admin"))
            //{
            //    _logger.LogWarning("一個非管理員的連線嘗試加入管理員群組: {ConnectionId}", Context.ConnectionId);
            //    return;
            //}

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

        public override async Task OnDisconnectedAsync(Exception exception)
        {
            var principalId = GetCurrentPrincipalId();
            if (string.IsNullOrEmpty(principalId))
            {
                await base.OnDisconnectedAsync(exception);
                return;
            }

            // 處理用戶斷線
            if (UserConnections.TryRemove(Context.ConnectionId, out _))
            {
                if (!UserConnections.Values.Contains(principalId))
                {
                    _logger.LogInformation("使用者 {UserId} 已完全離線。", principalId);
                    await Clients.Group("Admins").SendAsync("UserOffline", principalId);
                }
            }

            // 處理管理員斷線
            if (AdminConnections.TryRemove(Context.ConnectionId, out _))
            {
                _logger.LogInformation("管理員 {AdminId} 已離線。", principalId);
            }

            await base.OnDisconnectedAsync(exception);
        }
    }
}