
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Services
{
    /// <summary>
    /// Dịch vụ kiểm duyệt nội dung dùng chung cho toàn hệ thống.
    /// Kiểm tra nội dung có chứa từ hoặc cụm từ bị cấm hay không.
    /// Không tự động che, xóa hoặc sửa nội dung người dùng nhập.
    /// </summary>
    public sealed class ContentModerationService : IContentModerationService
    {
        private static readonly TimeSpan RegexTimeout =
            TimeSpan.FromMilliseconds(250);

        private readonly AppDbContext _context;

        public ContentModerationService(AppDbContext context)
        {
            _context = context
                ?? throw new ArgumentNullException(nameof(context));
        }

        /// <inheritdoc />
        public async Task<bool> ContainsInappropriateWordsAsync(
            string? content,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return false;
            }

            cancellationToken.ThrowIfCancellationRequested();

            // Chuẩn hóa nội dung cần kiểm tra.
            var normalizedContent = NormalizeText(content);

            if (string.IsNullOrWhiteSpace(normalizedContent))
            {
                return false;
            }

            // Chỉ lấy các từ đang được bật kiểm duyệt.
            // Không tải toàn bộ entity để giảm lượng dữ liệu truy vấn.
            var bannedWords = await _context.BannedWords
                .AsNoTracking()
                .Where(x => x.IsActive)
                .Select(x => x.NormalizedWord)
                .ToListAsync(cancellationToken);

            if (bannedWords.Count == 0)
            {
                return false;
            }

            foreach (var bannedWord in bannedWords)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(bannedWord))
                {
                    continue;
                }

                // NormalizedWord được tạo khi thêm hoặc cập nhật
                // từ cấm. Chuẩn hóa lại để phòng dữ liệu cũ chưa đồng nhất.
                var normalizedWord = NormalizeText(bannedWord);

                if (string.IsNullOrWhiteSpace(normalizedWord))
                {
                    continue;
                }

                // Chỉ khớp nguyên từ hoặc nguyên cụm từ.
                // Không khớp một từ nằm bên trong từ dài hơn.
                var pattern =
                    $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(normalizedWord)}(?![\p{{L}}\p{{N}}])";

                try
                {
                    if (Regex.IsMatch(
                        normalizedContent,
                        pattern,
                        RegexOptions.CultureInvariant,
                        RegexTimeout))
                    {
                        return true;
                    }
                }
                catch (RegexMatchTimeoutException)
                {
                    // Không được âm thầm coi nội dung là hợp lệ khi
                    // việc kiểm tra bị timeout. Ném lỗi để tầng gọi
                    // xử lý và ghi log theo chính sách của hệ thống.
                    throw;
                }
            }

            return false;
        }

        /// <summary>
        /// Chuẩn hóa văn bản để so sánh từ ngữ tiếng Việt:
        /// - Chuyển chữ về chữ thường.
        /// - Bỏ dấu thanh và dấu phụ tiếng Việt.
        /// - Chuyển đ thành d.
        /// - Chuyển dấu câu và ký tự phân cách thành khoảng trắng.
        /// - Gộp các khoảng trắng liên tiếp.
        ///
        /// Chỉ dùng cho mục đích so sánh, không sửa nội dung gốc.
        /// </summary>
        private static string NormalizeText(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            var text = input
                .Normalize(NormalizationForm.FormD)
                .ToLowerInvariant()
                .Replace('đ', 'd');

            var builder = new StringBuilder(text.Length);

            foreach (var character in text)
            {
                var category =
                    CharUnicodeInfo.GetUnicodeCategory(character);

                // Loại bỏ các dấu kết hợp Unicode.
                if (category == UnicodeCategory.NonSpacingMark ||
                    category == UnicodeCategory.SpacingCombiningMark ||
                    category == UnicodeCategory.EnclosingMark)
                {
                    continue;
                }

                // Giữ chữ cái và chữ số; các ký tự khác trở thành
                // khoảng trắng để tránh ghép các từ cạnh nhau.
                if (char.IsLetterOrDigit(character))
                {
                    builder.Append(character);
                }
                else
                {
                    builder.Append(' ');
                }
            }

            return Regex.Replace(
                builder.ToString(),
                @"\s+",
                " ").Trim();
        }
    }
}