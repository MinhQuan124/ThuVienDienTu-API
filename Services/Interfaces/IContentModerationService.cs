namespace ThuVienDienTuApi.Services.Interfaces
{
    public interface IContentModerationService
    {
        /// <summary>
        /// Kiểm tra nội dung có chứa từ ngữ không phù hợp hay không.
        /// Trả về true nếu phát hiện từ ngữ cần chặn.
        /// </summary>
        Task<bool> ContainsInappropriateWordsAsync(
            string? content,
            CancellationToken cancellationToken = default);
    }
}