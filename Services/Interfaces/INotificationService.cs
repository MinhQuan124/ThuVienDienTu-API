using ThuVienDienTuApi.Models.Notifications;

namespace ThuVienDienTuApi.Services.Interfaces
{
    public interface INotificationService
    {
        Task CreateAsync(
            string userId,
            string type,
            string title,
            string content,
            string? targetId = null,
            string? url = null,
            object? data = null,
            string? dedupKey = null,
            string? groupKey = null,
            int priority = 0
        );
    }
}