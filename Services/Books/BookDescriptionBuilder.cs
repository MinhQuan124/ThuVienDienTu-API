
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ThuVienDienTuApi.Services.Books
{
    /// <summary>
    /// Dữ liệu đầu vào để xây dựng mô tả thư mục.
    /// Không phụ thuộc Entity Framework hoặc database.
    /// </summary>
    public sealed class BookDescriptionInput
    {
        public string? Title { get; init; }
        public string? DocumentType { get; init; }

        public IEnumerable<string?> Authors { get; init; } = Array.Empty<string?>();
        public IEnumerable<string?> Publishers { get; init; } = Array.Empty<string?>();
        public IEnumerable<string?> Categories { get; init; } = Array.Empty<string?>();
        public IEnumerable<string?> Subjects { get; init; } = Array.Empty<string?>();

        public string? PlaceOfPublication { get; init; }
        public string? Edition { get; init; }
        public int? PublishYear { get; init; }

        public int? TotalPages { get; init; }
        public string? PhysicalDescription { get; init; }
        public string? Language { get; init; }

        public string? DeweyCode { get; init; }
        public string? CallNumber { get; init; }
    }

    public sealed class BookDescriptionResult
    {
        /// <summary>
        /// Mô tả thư mục đầy đủ.
        /// </summary>
        public string Full { get; init; } = string.Empty;

        /// <summary>
        /// Mô tả ngắn dùng cho SEO, Open Graph và danh sách tài liệu.
        /// </summary>
        public string Short { get; init; } = string.Empty;
    }

    /// <summary>
    /// Xây dựng mô tả thư mục tự động theo hướng chuẩn hóa nghiệp vụ thư viện.
    ///
    /// Nguyên tắc:
    /// - Không tự suy diễn thông tin còn thiếu.
    /// - Không nhầm DocumentType với Category hoặc Subject.
    /// - Không lặp lại số trang.
    /// - Không đưa mã nội bộ chưa được ánh xạ ra giao diện.
    /// - Giữ tương thích với API hiện tại.
    /// </summary>
    public static class BookDescriptionBuilder
    {
        private static readonly CultureInfo Vi = new("vi-VN");

        private const int ShortMaxLength = 160;
        private const int MaxAuthors = 3;
        private const int MaxPublishers = 2;
        private const int MaxSubjects = 5;

        private static readonly Dictionary<string, string> DocumentTypeLabels =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["sach"] = "Sách",
                ["book"] = "Sách",

                ["tapchi"] = "Tạp chí",
                ["tapchikhoa hoc"] = "Tạp chí khoa học",
                ["journal"] = "Tạp chí",

                ["bao"] = "Báo",
                ["newspaper"] = "Báo",

                ["kyyeu"] = "Kỷ yếu hội thảo",
                ["kyyeuhoithao"] = "Kỷ yếu hội thảo",
                ["proceedings"] = "Kỷ yếu hội thảo",

                ["tailieudiachi"] = "Tài liệu địa chí",
                ["diachi"] = "Tài liệu địa chí",

                ["luanvan"] = "Luận văn",
                ["luanan"] = "Luận án",
                ["luantien si"] = "Luận án tiến sĩ",
                ["luanthacsi"] = "Luận văn thạc sĩ",

                ["baocao"] = "Báo cáo",
                ["tailieuthamkhao"] = "Tài liệu tham khảo",
                ["tailieunoibo"] = "Tài liệu nội bộ",

                ["ban do"] = "Bản đồ",
                ["bando"] = "Bản đồ",

                ["tranh anh"] = "Tranh, ảnh",
                ["tranh"] = "Tranh, ảnh",

                ["tailieudientu"] = "Tài liệu điện tử",
                ["electronicresource"] = "Tài liệu điện tử"
            };

        // ============================================================
        // 1. CHUẨN HÓA LOẠI HÌNH TÀI LIỆU
        // ============================================================

        /// <summary>
        /// Chuyển mã DocumentType thành tên tiếng Việt.
        /// Ví dụ: Sach -> Sách, TapChi -> Tạp chí.
        /// Hỗ trợ cả mã cũ và tên đã có dấu.
        /// </summary>
        public static string? GetDocumentTypeLabel(string? code)
        {
            var value = Clean(code);

            if (value == null)
                return null;

            var key = NormalizeKey(value);

            if (DocumentTypeLabels.TryGetValue(key, out var label))
                return label;

            // Không để lộ các mã nội bộ kiểu PascalCase.
            // Với giá trị tự do chưa ánh xạ, giữ nguyên nội dung.
            return value;
        }

        // ============================================================
        // 2. XÂY DỰNG MÔ TẢ ĐẦY ĐỦ
        // ============================================================

        public static BookDescriptionResult Build(BookDescriptionInput b)
        {
            ArgumentNullException.ThrowIfNull(b);

            var title = Clean(b.Title);

            if (title == null)
                return new BookDescriptionResult();

            var paragraphs = new List<string>();

            var documentType =
                GetDocumentTypeLabel(b.DocumentType);

            var authors =
                JoinNames(b.Authors, MaxAuthors);

            var publishers =
                JoinNames(b.Publishers, MaxPublishers);

            var categories =
                CleanList(b.Categories);

            var subjects =
                CleanList(b.Subjects);

            // --------------------------------------------------------
            // A. NHAN ĐỀ VÀ TRÁCH NHIỆM TÁC GIẢ
            // --------------------------------------------------------

            var titleSentence = new StringBuilder();

            if (documentType != null)
                titleSentence.Append(documentType).Append(": ");

            titleSentence.Append("«").Append(title).Append("».");

            paragraphs.Add(titleSentence.ToString());

            if (authors != null)
            {
                paragraphs.Add(
                    $"Tác giả: {authors}.");
            }

            // --------------------------------------------------------
            // B. THÔNG TIN XUẤT BẢN
            // --------------------------------------------------------

            var publicationParts = new List<string>();

            var place = Clean(b.PlaceOfPublication);
            var edition = NormalizeEdition(b.Edition);

            if (place != null)
                publicationParts.Add(place);

            if (publishers != null)
                publicationParts.Add(publishers);

            if (edition != null)
                publicationParts.Add(edition);

            if (b.PublishYear is > 0)
                publicationParts.Add(b.PublishYear.Value.ToString(Vi));

            if (publicationParts.Count > 0)
            {
                paragraphs.Add(
                    "Thông tin xuất bản: " +
                    string.Join(", ", publicationParts) +
                    ".");
            }

            // --------------------------------------------------------
            // C. ĐẶC ĐIỂM VẬT LÝ
            // --------------------------------------------------------

            var physicalParts = new List<string>();

            var physical = Clean(b.PhysicalDescription);

            bool physicalContainsPageCount =
                physical != null &&
                Regex.IsMatch(
                    physical,
                    @"\b\d+\s*(trang|tr\.)",
                    RegexOptions.IgnoreCase);

            if (b.TotalPages is > 0 && !physicalContainsPageCount)
            {
                physicalParts.Add(
                    $"{b.TotalPages.Value} trang");
            }

            if (physical != null)
            {
                physicalParts.Add(
                    physical.TrimEnd('.', ';', ' '));
            }

            if (physicalParts.Count > 0)
            {
                paragraphs.Add(
                    "Mô tả vật lý: " +
                    string.Join("; ", physicalParts) +
                    ".");
            }

            // --------------------------------------------------------
            // D. NGÔN NGỮ
            // --------------------------------------------------------

            var language = Clean(b.Language);

            if (language != null)
            {
                paragraphs.Add(
                    $"Ngôn ngữ: {language}.");
            }

            // --------------------------------------------------------
            // E. CHỦ ĐỀ VÀ THỂ LOẠI
            // --------------------------------------------------------

            var topicList = categories
                .Concat(subjects)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxSubjects)
                .ToList();

            if (topicList.Count > 0)
            {
                paragraphs.Add(
                    "Chủ đề và thể loại: " +
                    string.Join(", ", topicList) +
                    ".");
            }

            // --------------------------------------------------------
            // F. THÔNG TIN PHÂN LOẠI
            // --------------------------------------------------------

            // DDC và ký hiệu xếp giá là dữ liệu nghiệp vụ thư mục.
            // Chúng đã có khu vực hiển thị riêng trong hồ sơ tài liệu.
            // Không lặp lại trong đoạn mô tả giới thiệu.

            var full = string.Join(" ", paragraphs);

            // --------------------------------------------------------
            // G. MÔ TẢ NGẮN CHO SEO
            // --------------------------------------------------------

            var shortParts = new List<string>();

            var shortTitle = documentType != null
                ? $"{documentType}: {title}"
                : title;

            shortParts.Add(shortTitle);

            if (authors != null)
                shortParts.Add($"Tác giả: {authors}");

            if (b.PublishYear is > 0)
                shortParts.Add($"Năm xuất bản: {b.PublishYear.Value}");

            var shortSource = string.Join(". ", shortParts) + ".";

            return new BookDescriptionResult
            {
                Full = full,
                Short = Truncate(
                    shortSource,
                    ShortMaxLength)
            };
        }

        // ============================================================
        // 3. NORMALIZE TEXT
        // ============================================================

        private static string NormalizeKey(string value)
        {
            var normalized = value
                .Normalize(NormalizationForm.FormD);

            var builder = new StringBuilder();

            foreach (var c in normalized)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) ==
                    UnicodeCategory.NonSpacingMark)
                {
                    continue;
                }

                builder.Append(c);
            }

            return builder
                .ToString()
                .Replace('đ', 'd')
                .Replace('Đ', 'D')
                .ToLowerInvariant()
                .Replace(" ", "")
                .Replace("_", "")
                .Replace("-", "")
                .Trim();
        }

        private static string? Clean(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var result = Regex.Replace(
                value.Trim(),
                @"\s+",
                " ");

            return result.Length == 0
                ? null
                : result;
        }

        private static List<string> CleanList(
            IEnumerable<string?>? values)
        {
            if (values == null)
                return new List<string>();

            return values
                .Select(Clean)
                .Where(x => x != null)
                .Select(x => x!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // ============================================================
        // 4. JOIN AUTHORS / PUBLISHERS
        // ============================================================

        private static string? JoinNames(
            IEnumerable<string?>? values,
            int max)
        {
            var list = CleanList(values);

            if (list.Count == 0)
                return null;

            if (list.Count == 1)
                return list[0];

            if (list.Count == 2)
                return $"{list[0]} và {list[1]}";

            if (list.Count <= max)
            {
                return string.Join(
                    ", ",
                    list.Take(list.Count - 1)) +
                    " và " +
                    list[^1];
            }

            return string.Join(", ", list.Take(max)) +
                   " và các tác giả khác";
        }

        // ============================================================
        // 5. NORMALIZE EDITION
        // ============================================================

        private static string? NormalizeEdition(string? edition)
        {
            var value = Clean(edition);

            if (value == null)
                return null;

            if (value.All(char.IsDigit))
                return $"Lần xuất bản thứ {value}";

            return value;
        }

        // ============================================================
        // 6. SEO DESCRIPTION
        // ============================================================

        private static string Truncate(
            string value,
            int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            if (value.Length <= maxLength)
                return value;

            var cut = value[..(maxLength - 1)];

            var lastSpace = cut.LastIndexOf(' ');

            if (lastSpace > maxLength * 0.6)
                cut = cut[..lastSpace];

            return cut.TrimEnd(
                ' ',
                ',',
                '.',
                ';',
                ':',
                '-') + "…";
        }
    }
}
