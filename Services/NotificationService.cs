using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Notifications;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Services
{
    public class NotificationService : INotificationService
    {
        private readonly AppDbContext _context;

        public NotificationService(AppDbContext context)
        {
            _context = context;
        }

        public async Task CreateAsync(
            string userId,
            string type,
            string title,
            string content,
            string? targetId = null,
            string? url = null,
            object? data = null,
            string? dedupKey = null,
            string? groupKey = null,
            int priority = 0)
        {
            try
            {
                /*
                =====================
                ⚡ FAST CHECK DUPLICATE (NO TRACKING)
                =====================
                */
                if (!string.IsNullOrEmpty(dedupKey))
                {
                    var exists =
                        await _context.Notifications
                        .AsNoTracking()
                        .AnyAsync(x =>
                            x.UserId == userId &&
                            x.DeduplicationKey == dedupKey);

                    if (exists)
                        return;
                }

                /*
                =====================
                CREATE ENTITY
                =====================
                */

                var notification = new Notification
                {
                    UserId = userId,
                    Type = type,
                    Title = title,
                    Content = content,
                    TargetId = targetId,
                    Url = url,
                    GroupKey = groupKey,
                    Priority = priority,
                    DeduplicationKey = dedupKey,
                    DataJson = data != null
                        ? JsonSerializer.Serialize(data)
                        : null,
                    CreatedAt = DateTime.UtcNow
                };

                /*
                =====================
                ⚡ ADD ONLY (NO SAVE)
                =====================
                */

                _context.Notifications.Add(notification);

                // ❌ KHÔNG SaveChanges ở đây nữa
            }
            catch
            {
                // 🔥 không throw để tránh ảnh hưởng API chính
            }
        }
    }
}