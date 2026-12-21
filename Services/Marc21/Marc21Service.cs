using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Services.Books.Marc21
{
    /// <summary>
    /// Dịch vụ sinh và tái tạo biểu ghi MARC21 từ dữ liệu thư mục của tài liệu.
    ///
    /// Lưu ý:
    /// - Service chỉ chuẩn bị thay đổi trên DbContext.
    /// - Không gọi SaveChangesAsync tại đây.
    /// - Nơi gọi service chịu trách nhiệm SaveChanges/transaction.
    /// - Regenerate sẽ thay thế toàn bộ MARC thủ công hiện có của tài liệu.
    /// - Không sử dụng trường Description; 520 chỉ lấy từ Book.Summary.
    /// </summary>
    public sealed class Marc21Service : IMarc21Service
    {
        private readonly AppDbContext _context;
        private readonly ILogger<Marc21Service> _logger;

        public Marc21Service(
            AppDbContext context,
            ILogger<Marc21Service> logger)
        {
            _context = context;
            _logger = logger;
        }

        /// <summary>
        /// Xóa toàn bộ MARC cũ và sinh lại MARC từ thông tin hiện tại của Book.
        ///
        /// Không SaveChanges tại đây để giữ đúng transaction/lifecycle
        /// của nơi gọi service.
        /// </summary>
        public async Task RegenerateAsync(string bookId)
        {
            if (string.IsNullOrWhiteSpace(bookId))
            {
                throw new ArgumentException(
                    "BookId không hợp lệ.",
                    nameof(bookId));
            }

            var totalSw = System.Diagnostics.Stopwatch.StartNew();

            try
            {
                // =========================================================
                // 1. LOAD BOOK + DỮ LIỆU PHỤC VỤ SINH MARC
                // =========================================================

                var loadSw = System.Diagnostics.Stopwatch.StartNew();

                var book = await _context.Books
                    .AsSplitQuery()
                    .Include(x => x.Author)
                    .Include(x => x.Publisher)
                    .Include(x => x.BookSubjects)
                        .ThenInclude(x => x.Subject)
                    .FirstOrDefaultAsync(x => x.Id == bookId);

                loadSw.Stop();

                if (book == null)
                {
                    throw new KeyNotFoundException(
                        $"Không tìm thấy tài liệu có Id = {bookId}.");
                }

                // =========================================================
                // 2. LOAD MARC CŨ
                // =========================================================

                var oldMarcRecords = await _context.MarcRecords
                    .Where(x => x.BookId == bookId)
                    .ToListAsync();

                var oldMarcRecordIds = oldMarcRecords
                    .Select(x => x.Id)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .ToList();

                var oldMarcSubfields = oldMarcRecordIds.Count == 0
                    ? new List<MarcSubfield>()
                    : await _context.MarcSubfields
                        .Where(x => oldMarcRecordIds.Contains(x.MarcRecordId))
                        .ToListAsync();

                // =========================================================
                // 3. XÓA MARC CŨ
                // =========================================================
                //
                // Regenerate là thao tác thay thế toàn bộ biểu ghi.
                // Vì vậy các chỉnh sửa MARC thủ công trước đó sẽ mất.
                // =========================================================

                if (oldMarcSubfields.Count > 0)
                {
                    _context.MarcSubfields.RemoveRange(oldMarcSubfields);
                }

                if (oldMarcRecords.Count > 0)
                {
                    _context.MarcRecords.RemoveRange(oldMarcRecords);
                }

                // =========================================================
                // 4. LẤY SUBJECT
                // =========================================================

                var subjects = book.BookSubjects?
                    .Where(x => x.Subject != null)
                    .Select(x => x.Subject!)
                    .Where(x => !string.IsNullOrWhiteSpace(x.Name))
                    .GroupBy(
                        x => x.Id,
                        StringComparer.OrdinalIgnoreCase)
                    .Select(x => x.First())
                    .ToList()
                    ?? new List<Subject>();

                // =========================================================
                // 5. GENERATE MARC MỚI
                // =========================================================

                var marcRecords = Generate(
                    book,
                    book.Author,
                    book.Publisher,
                    subjects);

                // =========================================================
                // 6. MAPPING BOOK ID + SUBFIELD FK
                // =========================================================

                foreach (var record in marcRecords)
                {
                    record.BookId = book.Id;

                    foreach (var subfield in record.Subfields)
                    {
                        subfield.MarcRecordId = record.Id;
                    }
                }

                // =========================================================
                // 7. ADD MARC MỚI
                // =========================================================

                if (marcRecords.Count > 0)
                {
                    _context.MarcRecords.AddRange(marcRecords);
                }

                totalSw.Stop();

                _logger.LogInformation(
                    "Regenerated MARC21 for Book {BookId}. " +
                    "OldRecords={OldRecords}, OldSubfields={OldSubfields}, " +
                    "NewRecords={NewRecords}, NewSubfields={NewSubfields}, " +
                    "LoadMs={LoadMs}, TotalMs={TotalMs}",
                    bookId,
                    oldMarcRecords.Count,
                    oldMarcSubfields.Count,
                    marcRecords.Count,
                    marcRecords.Sum(x => x.Subfields.Count),
                    loadSw.ElapsedMilliseconds,
                    totalSw.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                totalSw.Stop();

                _logger.LogError(
                    ex,
                    "Regenerate MARC21 failed for Book {BookId}. ElapsedMs={ElapsedMs}",
                    bookId,
                    totalSw.ElapsedMilliseconds);

                throw;
            }
        }

        /// <summary>
        /// Sinh danh sách MARC từ thông tin thư mục hiện tại.
        /// </summary>
        private static List<MarcRecord> Generate(
            Book book,
            Author? author,
            Publisher? publisher,
            IEnumerable<Subject>? subjects)
        {
            var result = new List<MarcRecord>();
            var sortOrder = 1;

            // =========================================================
            // 008 - FIXED-LENGTH DATA ELEMENTS
            // =========================================================

            result.Add(
                CreateRecord(
                    sortOrder++,
                    "008",
                    "#",
                    "#",
                    ("a", Generate008(book))));

            // =========================================================
            // 040 - CATALOGING SOURCE
            // =========================================================

            result.Add(
                CreateRecord(
                    sortOrder++,
                    "040",
                    "#",
                    "#",
                    ("a", "TVPHUTHO"),
                    ("b", "vie"),
                    ("e", "rda"),
                    ("c", "TVPHUTHO")));

            // =========================================================
            // 020 - ISBN
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.Isbn))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "020",
                        "#",
                        "#",
                        ("a", book.Isbn.Trim())));
            }

            // =========================================================
            // 041 - LANGUAGE
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.Language))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "041",
                        "0",
                        "#",
                        ("a", ConvertLanguage(book.Language))));
            }

            // =========================================================
            // 082 - DEWEY DECIMAL CLASSIFICATION
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.DeweyCode))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "082",
                        "0",
                        "4",
                        ("a", book.DeweyCode.Trim()),
                        ("b", NormalizeOptional(book.CallNumber))));
            }

            // =========================================================
            // 090 - LOCAL CALL NUMBER
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.CallNumber))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "090",
                        "#",
                        "#",
                        ("a", book.CallNumber.Trim())));
            }

            // =========================================================
            // 100 - MAIN ENTRY - PERSONAL NAME
            // =========================================================

            if (author != null &&
                !string.IsNullOrWhiteSpace(author.Name))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "100",
                        "1",
                        "#",
                        ("a", author.Name.Trim())));
            }

            // =========================================================
            // 245 - TITLE STATEMENT
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.Title))
            {
                var titleSubfields =
                    new List<(string Code, string? Value)>
                    {
                        ("a", book.Title.Trim())
                    };

                if (author != null &&
                    !string.IsNullOrWhiteSpace(author.Name))
                {
                    titleSubfields.Add(
                        ("c", author.Name.Trim()));
                }

                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "245",
                        "1",
                        "0",
                        titleSubfields.ToArray()));
            }

            // =========================================================
            // 250 - EDITION STATEMENT
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.Edition))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "250",
                        "#",
                        "#",
                        ("a", book.Edition.Trim())));
            }

            // =========================================================
            // 264 - PUBLICATION / PRODUCTION / DISTRIBUTION
            // =========================================================

            var publicationPlace =
                NormalizeOptional(book.PlaceOfPublication);

            var publisherName =
                publisher != null
                    ? NormalizeOptional(publisher.Name)
                    : null;

            var publicationYear =
                book.PublishYear?.ToString()
                ?? book.ReleaseDate?.Year.ToString();

            if (!string.IsNullOrWhiteSpace(publicationPlace) ||
                !string.IsNullOrWhiteSpace(publisherName) ||
                !string.IsNullOrWhiteSpace(publicationYear))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "264",
                        "#",
                        "1",
                        ("a", publicationPlace),
                        ("b", publisherName),
                        ("c", publicationYear)));
            }

            // =========================================================
            // 300 - PHYSICAL DESCRIPTION
            // =========================================================

            var physicalDescription =
                NormalizeOptional(book.PhysicalDescription);

            var pageDescription =
                book.TotalPages.HasValue &&
                book.TotalPages.Value > 0
                    ? $"{book.TotalPages.Value} tr."
                    : null;

            if (!string.IsNullOrWhiteSpace(pageDescription) ||
                !string.IsNullOrWhiteSpace(physicalDescription))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "300",
                        "#",
                        "#",
                        ("a", pageDescription),
                        ("b", physicalDescription)));
            }

            // =========================================================
            // 856 - ELECTRONIC LOCATION / COVER IMAGE
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.Image))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "856",
                        "4",
                        "0",
                        ("u", book.Image.Trim()),
                        ("y", "Ảnh bìa")));
            }

            // =========================================================
            // 520 - SUMMARY / ABSTRACT
            //
            // Không sử dụng Description.
            // Chỉ lấy Summary của tài liệu.
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.Summary))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "520",
                        "#",
                        "#",
                        ("a", book.Summary.Trim())));
            }

            // =========================================================
            // 650 - SUBJECT ADDED ENTRY
            // =========================================================

            if (subjects != null)
            {
                foreach (var subject in subjects)
                {
                    if (subject == null ||
                        string.IsNullOrWhiteSpace(subject.Name))
                    {
                        continue;
                    }

                    result.Add(
                        CreateRecord(
                            sortOrder++,
                            "650",
                            "#",
                            "4",
                            ("a", subject.Name.Trim())));
                }
            }

            // =========================================================
            // 653 - INDEX TERM / KEYWORD
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.Keywords))
            {
                var keywords = book.Keywords
                    .Split(
                        new[] { ';', ',', '|' },
                        StringSplitOptions.RemoveEmptyEntries |
                        StringSplitOptions.TrimEntries)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (var keyword in keywords)
                {
                    result.Add(
                        CreateRecord(
                            sortOrder++,
                            "653",
                            "#",
                            "#",
                            ("a", keyword)));
                }
            }

            // =========================================================
            // 655 - GENRE / FORM
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.DocumentType))
            {
                var documentType =
                    ConvertDocumentType(book.DocumentType.Trim());

                if (!string.IsNullOrWhiteSpace(documentType))
                {
                    result.Add(
                        CreateRecord(
                            sortOrder++,
                            "655",
                            "#",
                            "4",
                            ("a", documentType)));
                }
            }

            // =========================================================
            // 930 - LOCAL ACCESSION NUMBER
            // =========================================================

            if (!string.IsNullOrWhiteSpace(book.AccessionNumber))
            {
                result.Add(
                    CreateRecord(
                        sortOrder++,
                        "930",
                        "#",
                        "#",
                        ("a", book.AccessionNumber.Trim())));
            }

            return result;
        }

        /// <summary>
        /// Tạo một MarcRecord cùng các Subfield.
        /// </summary>
        private static MarcRecord CreateRecord(
            int sortOrder,
            string tag,
            string indicator1,
            string indicator2,
            params (string Code, string? Value)[] subfields)
        {
            var record = new MarcRecord
            {
                Id = Guid.NewGuid().ToString(),
                Tag = tag,
                Indicator1 = NormalizeIndicator(indicator1),
                Indicator2 = NormalizeIndicator(indicator2),
                SortOrder = Math.Max(1, sortOrder),
                Subfields = new List<MarcSubfield>()
            };

            var subSortOrder = 1;

            foreach (var item in subfields)
            {
                var code = item.Code?.Trim();
                var value = NormalizeOptional(item.Value);

                if (string.IsNullOrWhiteSpace(code) ||
                    code.Length != 1 ||
                    string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                record.Subfields.Add(
                    new MarcSubfield
                    {
                        Id = Guid.NewGuid().ToString(),
                        MarcRecordId = record.Id,
                        Code = code,
                        Value = value,
                        SortOrder = subSortOrder++
                    });
            }

            return record;
        }

        /// <summary>
        /// Chuẩn hóa Indicator MARC.
        /// </summary>
        private static string NormalizeIndicator(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "#";
            }

            var normalized = value.Trim();

            return normalized.Length == 1
                ? normalized
                : normalized[..1];
        }

        /// <summary>
        /// Chuẩn hóa chuỗi tùy chọn, trả null nếu rỗng.
        /// </summary>
        private static string? NormalizeOptional(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return value.Trim();
        }

        /// <summary>
        /// Chuyển tên ngôn ngữ sang mã MARC 3 ký tự.
        /// </summary>
        private static string ConvertLanguage(string? language)
        {
            if (string.IsNullOrWhiteSpace(language))
            {
                return "vie";
            }

            var normalized =
                language.Trim().ToLowerInvariant();

            return normalized switch
            {
                "tiếng việt" => "vie",
                "tieng viet" => "vie",
                "vietnamese" => "vie",
                "vie" => "vie",

                "english" => "eng",
                "tiếng anh" => "eng",
                "tieng anh" => "eng",
                "eng" => "eng",

                "french" => "fre",
                "tiếng pháp" => "fre",
                "tieng phap" => "fre",
                "fre" => "fre",

                "chinese" => "chi",
                "tiếng trung" => "chi",
                "tieng trung" => "chi",
                "chi" => "chi",

                "japanese" => "jpn",
                "tiếng nhật" => "jpn",
                "tieng nhat" => "jpn",
                "jpn" => "jpn",

                "korean" => "kor",
                "tiếng hàn" => "kor",
                "tieng han" => "kor",
                "kor" => "kor",

                "german" => "ger",
                "tiếng đức" => "ger",
                "tieng duc" => "ger",
                "ger" => "ger",

                "russian" => "rus",
                "tiếng nga" => "rus",
                "tieng nga" => "rus",
                "rus" => "rus",

                "thai" => "tha",
                "tiếng thái" => "tha",
                "tieng thai" => "tha",
                "tha" => "tha",

                "lao" => "lao",

                _ => "vie"
            };
        }

        /// <summary>
        /// Sinh trường 008 dạng chuỗi fixed-length cơ bản.
        /// </summary>
        private static string Generate008(Book book)
        {
            var year =
                book.PublishYear
                ?? book.ReleaseDate?.Year
                ?? DateTime.UtcNow.Year;

            var yearText =
                Math.Clamp(year, 1, 9999)
                    .ToString("0000");

            var language =
                ConvertLanguage(book.Language);

            var formOfItem =
                GetFormOfItem(book);

            /*
             * MARC 008 cho tài liệu dạng Book có độ dài 40 ký tự.
             * Đây là biểu diễn fixed-length cơ bản của hệ thống hiện tại.
             */
            var value =
                $"{DateTime.UtcNow:yyMMdd}" +
                $"s{yearText}" +
                "    " +
                formOfItem +
                "m" +
                "                  " +
                language +
                " d";

            return value.Length > 40
                ? value[..40]
                : value.PadRight(40);
        }

        /// <summary>
        /// Xác định Form of Item cơ bản.
        /// </summary>
        private static string GetFormOfItem(Book book)
        {
            var type =
                book.Type?.Trim().ToLowerInvariant();

            return type switch
            {
                "ebook" => "o",
                "pdf" => "o",
                _ => " "
            };
        }

        /// <summary>
        /// Chuẩn hóa loại tài liệu sang nội dung 655.
        /// </summary>
        private static string ConvertDocumentType(string type)
        {
            if (string.IsNullOrWhiteSpace(type))
            {
                return string.Empty;
            }

            return type.Trim() switch
            {
                "TaiLieuDiaChi" => "Tài liệu địa chí",
                "Book" => "Sách",
                "Magazine" => "Tạp chí",
                "Newspaper" => "Báo",
                _ => type.Trim()
            };
        }
    }
}
