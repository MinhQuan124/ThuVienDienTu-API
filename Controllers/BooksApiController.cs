using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using System.Security.Claims;
using System.Globalization;
using System.Text;


namespace ThuVienDienTuApi.ApiControllers
{
    [Route("api/books")]
    [ApiController]
    [Authorize]
    public class BooksApiController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public BooksApiController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        //  Lấy tất cả sách
        [HttpGet]
        [AllowAnonymous]
        public IActionResult GetAll([FromQuery] int? limit = null, [FromQuery] string? type = null, [FromQuery] bool? vip = null)
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var query = _context.Books
                .AsNoTracking() 
                .AsQueryable().Where(b => !b.IsDeleted);

            if (!string.IsNullOrEmpty(type))
                query = query.Where(b => b.Type == type);

            if (vip.HasValue)
                query = query.Where(b => b.Vip == vip.Value);

            query = query.OrderByDescending(b => b.Views);

            var projected = query.Select(b => new
            {
                b.Id,
                b.Title,
                b.Isbn,
                b.Language,
                b.Type,
                b.Quantity,
                b.Vip,
                b.Description,
                b.Views,
                b.Slug,
                b.CreatedAt,
                b.ReleaseDate,
                Author = b.Author != null ? b.Author.Name : null,
                Category = b.Category != null ? b.Category.Name : null,
                Publisher = b.Publisher != null ? b.Publisher.Name : null,
                ImageUrl = b.Image != null ? baseUrl + b.Image : null
            });

            if (limit.HasValue)
                projected = projected.Take(limit.Value); // 👈 chuyển Take xuống sau Select

            var books = projected.ToList();
            return Ok(books);
        }


        //  Lấy chi tiết sách
        [HttpGet("{type}/{slug}")]
        [AllowAnonymous]
        public IActionResult GetByTypeAndSlug(string type, string slug)
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var book = _context.Books
                .Where(b => b.Type == type && b.Slug == slug && !b.IsDeleted)
                .Select(b => new
                {
                    b.Id,
                    b.Title,
                    b.Isbn,
                    b.Language,
                    b.Type,
                    b.Quantity,
                    b.Vip,
                    b.Description,
                    b.Views,
                    b.Slug,
                    b.CreatedAt,
                    b.ReleaseDate,
                    Author = b.Author != null ? b.Author.Name : null,
                    Category = b.Category != null ? b.Category.Name : null,
                    Publisher = b.Publisher != null ? b.Publisher.Name : null,
                    ImageUrl = b.Image != null ? baseUrl + b.Image : null
                })
                .FirstOrDefault();

            if (book == null) return NotFound();
            return Ok(book);
        }

        //  Lấy nội dung các trang
        [HttpGet("{type}/{slug}/pages")]
        [AllowAnonymous]
        public IActionResult GetPagesByBook(string type, string slug)
        {
            var book = _context.Books.FirstOrDefault(b => b.Type == type && b.Slug == slug);
            if (book == null) return NotFound();

            var pages = _context.Pages
                .Where(p => p.BookId == book.Id)
                .OrderBy(p => p.PageNumber)
                .Select(p => new { p.PageNumber, p.Content })
                .ToList();

            return Ok(pages);
        }

        // 📘 Lấy trạng thái đọc
        [HttpGet("{id}/status")]
        public IActionResult GetReadingStatus(string id)
        {
            var userId = User.FindFirst("id")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "Thiếu thông tin người dùng." });

            var read = _context.UserBookReads.FirstOrDefault(r => r.UserId == userId && r.BookId == id);

            return Ok(new
            {
                isReading = read?.IsReading ?? false,
                isFinished = read?.IsFinished ?? false,
                lastPage = read?.LastPage ?? 1
            });
        }

        //  Bắt đầu hoặc tiếp tục đọc sách
        [HttpPost("{id}/read")]
        public IActionResult ReadBook(string id)
        {
            var userId = User.FindFirst("id")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "Thiếu ID người dùng." });

            var book = _context.Books.FirstOrDefault(b => b.Id == id);
            if (book == null)
                return NotFound(new { message = "Không tìm thấy sách." });

            //Tăng view
            book.Views++;
            _context.SaveChanges();

            //  Kiểm tra user đang đọc sách khác
            var currentReading = _context.UserBookReads
                .FirstOrDefault(r => r.UserId == userId && r.IsReading && r.BookId != id);

            if (currentReading != null)
            {
                return BadRequest(new
                {
                    message = "Bạn đang đọc một quyển khác. Hãy hoàn thành hoặc trả trước khi đọc quyển mới."
                });
            }

            var existing = _context.UserBookReads
                .FirstOrDefault(r => r.UserId == userId && r.BookId == id);

            if (existing != null)
            {
                // Tiếp tục đọc
                if (!existing.IsReading)
                {
                    existing.IsReading = true;
                    existing.IsFinished = false;
                    existing.StartedAt = DateTime.Now;

                    if (book.Quantity <= 0)
                        return BadRequest(new { message = "Sách đã hết!" });

                    book.Quantity--;
                    _context.SaveChanges();
                }

                return Ok(new { message = "Tiếp tục đọc sách.", lastPage = existing.LastPage });
            }

            if (book.Quantity <= 0)
                return BadRequest(new { message = "Sách đã hết!" });

            // Bắt đầu đọc mới
            book.Quantity--;

            _context.UserBookReads.Add(new UserBookRead
            {
                UserId = userId,
                BookId = id,
                IsReading = true,
                IsFinished = false,
                StartedAt = DateTime.Now,
                LastPage = 1
            });

            _context.SaveChanges();
            return Ok(new { message = "Bắt đầu đọc sách." });
        }

        //  Hoàn thành đọc sách
        [HttpPost("{id}/finish")]
        public IActionResult FinishReading(string id)
        {
            var userId = User.FindFirst("id")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "Thiếu ID người dùng." });

            var book = _context.Books.FirstOrDefault(b => b.Id == id);
            if (book == null)
                return NotFound(new { message = "Không tìm thấy sách." });

            var record = _context.UserBookReads
                .FirstOrDefault(r => r.UserId == userId && r.BookId == id && r.IsReading);

            if (record == null)
                return BadRequest(new { message = "Người dùng chưa đọc hoặc đã hoàn thành/trả rồi." });

            // Đánh dấu hoàn thành
            record.IsFinished = true;
            record.IsReading = false;
            record.EndedAt = DateTime.Now;

            // ✅ Tăng số lượng (vì user đã “trả” xong khi hoàn thành)
            book.Quantity++;

            _context.SaveChanges();

            return Ok(new { message = "Đã hoàn thành đọc sách!" });
        }

        // ↩️ Trả sách (khi chưa hoàn thành)
        [HttpPost("{id}/return")]
        public IActionResult ReturnBook(string id)
        {
            var userId = User.FindFirst("id")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "Thiếu ID người dùng." });

            var book = _context.Books.FirstOrDefault(b => b.Id == id);
            if (book == null)
                return NotFound(new { message = "Không tìm thấy sách." });

            var record = _context.UserBookReads
                .FirstOrDefault(r => r.UserId == userId && r.BookId == id && r.IsReading);

            if (record == null)
                return BadRequest(new { message = "Người dùng chưa đọc hoặc đã hoàn thành." });

            record.IsReading = false;
            record.IsFinished = false;
            record.EndedAt = DateTime.Now;

            //  Trả lại 1 cuốn
            book.Quantity++;

            _context.SaveChanges();

            return Ok(new { message = "Trả sách thành công!" });
        }

        // Tìm kiếm sách
        [HttpGet("search")]
        [AllowAnonymous]
        public IActionResult Search([FromQuery] string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return BadRequest(new { message = "Thiếu từ khóa tìm kiếm." });

            string normalizedQuery = RemoveDiacritics(query.ToLower());

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            var books = _context.Books
                .Include(b => b.Author)
                .Include(b => b.Category)
                .Include(b => b.Publisher)
                .Where(b => !b.IsDeleted) // lọc ở DB
                .AsEnumerable()           // chuyển sang C# để xử lý bỏ dấu
                .Where(b =>
                {
                    string title = RemoveDiacritics(b.Title?.ToLower() ?? "");
                    string author = RemoveDiacritics(b.Author?.Name?.ToLower() ?? "");
                    string category = RemoveDiacritics(b.Category?.Name?.ToLower() ?? "");
                    string publisher = RemoveDiacritics(b.Publisher?.Name?.ToLower() ?? "");
                    string description = RemoveDiacritics(b.Description?.ToLower() ?? "");

                    return title.Contains(normalizedQuery)
                        || author.Contains(normalizedQuery)
                        || category.Contains(normalizedQuery)
                        || publisher.Contains(normalizedQuery)
                        || description.Contains(normalizedQuery);
                })
                .OrderByDescending(b => b.Views)
                .Take(20)
                .Select(b => new
                {
                    b.Id,
                    b.Title,
                    Author = b.Author?.Name,
                    Category = b.Category?.Name,
                    Publisher = b.Publisher?.Name,
                    b.Slug,
                    b.Type,
                    b.Description,
                    b.Views,
                    ImageUrl = !string.IsNullOrEmpty(b.Image)
                        ? $"{baseUrl}{b.Image}"
                        : null
                })
                .ToList();

            return Ok(books);
        }


        private static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var normalizedString = text.Normalize(NormalizationForm.FormD);
            var stringBuilder = new StringBuilder();

            foreach (var c in normalizedString)
            {
                var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            return stringBuilder.ToString().Normalize(NormalizationForm.FormC);
        }

    }
}
