
using ThuVienDienTuApi.Models.UserSecurity;

namespace ThuVienDienTuApi.Services.Security
{
    public interface IMfaRecoveryCodeService
    {
        /// <summary>
        /// Tạo bộ 10 mã khôi phục mới.
        /// Mã gốc chỉ được trả về một lần cho giao diện.
        /// </summary>
        Task<IReadOnlyList<string>> GenerateAsync(
            string userId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Kiểm tra và sử dụng một mã khôi phục.
        /// Mỗi mã chỉ được sử dụng thành công một lần.
        /// </summary>
        Task<bool> TryUseCodeAsync(
            string userId,
            string code,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Đếm số mã khôi phục chưa sử dụng.
        /// </summary>
        Task<int> GetRemainingCountAsync(
            string userId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Vô hiệu hóa toàn bộ mã khôi phục của tài khoản.
        /// </summary>
        Task<int> InvalidateAllAsync(
            string userId,
            CancellationToken cancellationToken = default);
    }
}
