using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;

namespace api_backend.Hubs
{
    public class ChatHub : Hub
    {
        // 儲存連線資訊 (ConnectionId -> UserId)
        private static readonly ConcurrentDictionary<string, string> UserConnections = new();

        // 儲存管理員連線
        private static readonly ConcurrentDictionary<string, string> AdminConnections = new();

        public async Task JoinAsUser(string userId)
        {
            UserConnections[Context.ConnectionId] = userId;
            await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}");

            // 通知所有管理員有新用戶上線
            await Clients.Group("Admins").SendAsync("UserOnline", userId);
        }

        public async Task JoinAsAdmin(string adminId)
        {
            AdminConnections[Context.ConnectionId] = adminId;
            await Groups.AddToGroupAsync(Context.ConnectionId, "Admins");

            // 發送當前在線用戶列表給管理員
            var onlineUsers = UserConnections.Values.Distinct().ToList();
            await Clients.Caller.SendAsync("OnlineUsersList", onlineUsers);
        }

        public async Task SendMessageToAdmin(string userId, string message)
        {
            var messageData = new
            {
                UserId = userId,
                Message = message,
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Type = "user"
            };

            // 發送給所有管理員
            await Clients.Group("Admins").SendAsync("ReceiveMessage", messageData);
        }

        public async Task SendMessageToUser(string adminId, string userId, string message)
        {
            var messageData = new
            {
                AdminId = adminId,
                Message = message,
                Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Type = "admin"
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
            }

            await base.OnDisconnectedAsync(exception);
        }
    }
}