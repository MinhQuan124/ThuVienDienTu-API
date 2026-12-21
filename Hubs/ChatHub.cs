using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Social;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Hubs
{
    public class ChatHub : Hub
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ChatHub> _logger;

        private readonly IMembershipService _membershipService;

        public ChatHub(
            AppDbContext context,
            ILogger<ChatHub> logger,
            IMembershipService membershipService)
        {
            _context = context;
            _logger = logger;
            _membershipService = membershipService;
        }

        /*
        =====================================================
        JOIN GLOBAL USER CHANNEL
        để nhận notification kể cả khi chưa mở chat window
        =====================================================
        */
        public async Task JoinMyself()
        {
            var userId = Context.UserIdentifier;

            if (string.IsNullOrEmpty(userId))
                return;

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                userId
            );

            _logger.LogInformation(
                "User {UserId} joined personal channel",
                userId
            );
        }

        /*
        =====================================================
        JOIN CHAT ROOM
        khi mở chat window
        =====================================================
        */
        public async Task JoinChat(string otherUserId)
        {
            var currentUserId = Context.UserIdentifier;

            if (string.IsNullOrEmpty(currentUserId))
                throw new HubException("Unauthorized");

            var group =
                GetGroupName(currentUserId, otherUserId);

            await Groups.AddToGroupAsync(
                Context.ConnectionId,
                group
            );

            _logger.LogInformation(
                "User {UserId} joined chat {Group}",
                currentUserId,
                group
            );
        }

        /*
        =====================================================
        SEND MESSAGE
        =====================================================
        */
        public async Task SendMessage(
      string receiverId,
      string content)
        {
            var senderId = Context.UserIdentifier;

            if (string.IsNullOrEmpty(senderId))
                throw new HubException("Unauthorized");

            if (string.IsNullOrWhiteSpace(content))
                throw new HubException("Empty message");

            if (content.Length > 2000)
                throw new HubException("Message too long");

            /*
            ========================
            CHECK FRIEND
            ========================
            */

            var isFriend =
                await _context.Friends.AnyAsync(f =>
                    (f.UserId1 == senderId &&
                     f.UserId2 == receiverId)
                  ||
                    (f.UserId1 == receiverId &&
                     f.UserId2 == senderId));

            if (!isFriend)
                throw new HubException("Not friends");

            /*
            ========================
            RATE LIMIT theo membership
            ========================
            */

            var membership =
                await _membershipService
                .GetMembershipInfo(senderId);

            var limit =
                membership.PlanName switch
                {
                    "Free" => 5,
                    "Student" => 10,
                    "Silver" => 15,
                    "Gold" => 20,
                    "Diamond" => 40,
                    _ => 10
                };

            var recentCount =
                await _context.Messages
                .CountAsync(x =>
                    x.SenderId == senderId &&
                    x.CreatedAt >
                    DateTime.UtcNow.AddSeconds(-5));

            if (recentCount >= limit)
            {
                throw new HubException(
                    "Bạn gửi tin nhắn quá nhanh theo giới hạn gói hiện tại");
            }

            /*
            ========================
            SAVE MESSAGE
            ========================
            */

            var message =
                new Message
                {
                    SenderId = senderId,
                    ReceiverId = receiverId,
                    Content = content
                };

            _context.Messages.Add(message);

            await _context.SaveChangesAsync();

            /*
            ========================
            REALTIME
            ========================
            */

            var group =
                GetGroupName(senderId, receiverId);

            await Clients.Group(group)
                .SendAsync("ReceiveMessage", new
                {
                    message.Id,
                    message.Content,
                    message.SenderId,
                    message.ReceiverId,
                    message.CreatedAt,
                    message.IsRead
                });

            await Clients.Group(receiverId)
                .SendAsync("ReceiveMessage", new
                {
                    message.Id,
                    message.Content,
                    message.SenderId,
                    message.ReceiverId,
                    message.CreatedAt,
                    message.IsRead
                });

            _logger.LogInformation(
                "Message {MessageId} sent from {Sender} to {Receiver}",
                message.Id,
                senderId,
                receiverId
            );
        }

        /*
        =====================================================
        TYPING EVENT
        =====================================================
        */
        public async Task Typing(string receiverId)
        {
            var senderId = Context.UserIdentifier;

            if (string.IsNullOrEmpty(senderId))
                return;

            var group =
                GetGroupName(senderId, receiverId);

            await Clients.Group(group)
                .SendAsync(
                    "UserTyping",
                    senderId
                );
        }

        /*
        =====================================================
        READ STATUS
        =====================================================
        */
        public async Task MarkAsRead(string senderId)
        {
            var readerId = Context.UserIdentifier;

            if (string.IsNullOrEmpty(readerId))
                return;

            var messages =
                await _context.Messages
                    .Where(m =>
                        m.SenderId == senderId &&
                        m.ReceiverId == readerId &&
                        !m.IsRead)
                    .ToListAsync();

            foreach (var m in messages)
                m.IsRead = true;

            await _context.SaveChangesAsync();

            var group =
                GetGroupName(senderId, readerId);

            await Clients.Group(group)
                .SendAsync(
                    "MessagesRead",
                    readerId
                );
        }

        /*
        =====================================================
        UNIQUE ROOM NAME
        =====================================================
        */
        private string GetGroupName(
            string user1,
            string user2)
        {
            return string.CompareOrdinal(user1, user2) < 0
                ? $"{user1}-{user2}"
                : $"{user2}-{user1}";
        }
    }
}