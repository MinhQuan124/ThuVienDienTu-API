using ThuVienDienTuApi.Models.Audit;

namespace ThuVienDienTuApi.Services.Audit
{
    public interface IActivityLogService
    {
        Task LogAsync(
            ActivityLogRequest request,
            CancellationToken cancellationToken = default);
    }
}