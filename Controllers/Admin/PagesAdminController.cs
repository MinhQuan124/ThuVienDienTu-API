using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.DTOs.Books;
using ThuVienDienTuApi.Services.Books;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [ApiController]
    [Route("api/books/{bookId}/admin-pages")]
    public class PagesAdminController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly IBookImportService _bookImportService;

        public PagesAdminController(
     AppDbContext context,
     IBookImportService bookImportService)
        {
            _context = context;
            _bookImportService = bookImportService;
        }

        // =====================================
        // DANH SÁCH TRANG
        // =====================================

        [HttpGet]
        public async Task<IActionResult> GetAllPages(string bookId)
        {
            bool bookExists = await _context.Books
                .AnyAsync(x => x.Id == bookId && !x.IsDeleted);

            if (!bookExists)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy tài liệu"
                });
            }

            var pages = await _context.Pages
                .AsNoTracking()
                .Where(x => x.BookId == bookId)
                .OrderBy(x => x.PageNumber)
                .ToListAsync();

            return Ok(pages);
        }

        // =====================================
        // THÊM TRANG
        // =====================================
        [HttpPost]
        public async Task<IActionResult> AddPage(
      string bookId,
      [FromBody] CreatePageRequest model)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    success = false,
                    errors = ModelState
                });
            }

            bool bookExists = await _context.Books
                .AnyAsync(x => x.Id == bookId && !x.IsDeleted);

            if (!bookExists)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu"
                });
            }

            if (model.PageNumber <= 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Số trang không hợp lệ"
                });
            }

            bool pageExists = await _context.Pages
                .AnyAsync(x =>
                    x.BookId == bookId &&
                    x.PageNumber == model.PageNumber);

            if (pageExists)
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"Trang {model.PageNumber} đã tồn tại"
                });
            }

            var page = new Page
            {
                Id = Guid.NewGuid().ToString(),
                BookId = bookId,
                PageNumber = model.PageNumber,
                Title = model.Title?.Trim() ?? "",
                Content = model.Content ?? "",
                CreatedAt = DateTime.UtcNow
            };

            _context.Pages.Add(page);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                message = "Thêm trang thành công",
                page
            });
        }

        // =====================================
        // CẬP NHẬT TRANG
        // =====================================

        [HttpPut("{pageNumber}")]
        public async Task<IActionResult> UpdatePage(
      string bookId,
      int pageNumber,
      [FromBody] UpdatePageRequest model)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    success = false,
                    errors = ModelState
                });
            }

            var page = await _context.Pages
                .FirstOrDefaultAsync(x =>
                    x.BookId == bookId &&
                    x.PageNumber == pageNumber);

            if (page == null)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy trang"
                });
            }

            page.Title = model.Title?.Trim() ?? "";
            page.Content = model.Content ?? "";
            page.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                message = "Cập nhật trang thành công",
                page
            });
        }

        // =====================================
        // XÓA TRANG
        // =====================================

        [HttpDelete("{pageNumber}")]
        public async Task<IActionResult> DeletePage(
            string bookId,
            int pageNumber)
        {
            var page = await _context.Pages
                .FirstOrDefaultAsync(x =>
                    x.BookId == bookId &&
                    x.PageNumber == pageNumber);

            if (page == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy trang"
                });
            }

            _context.Pages.Remove(page);

            await _context.SaveChangesAsync();

            // Đánh lại số trang
            var pages = await _context.Pages
                .Where(x => x.BookId == bookId)
                .OrderBy(x => x.PageNumber)
                .ToListAsync();

            int index = 1;

            foreach (var item in pages)
            {
                item.PageNumber = index++;
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Xóa trang thành công"
            });
        }
        // =====================================
        // IMPORT PDF
        // =====================================

        [HttpPost("import-pdf")]
        [RequestSizeLimit(100_000_000)]
        public async Task<IActionResult> ImportPdf(
     string bookId,
     IFormFile? file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Vui lòng chọn file PDF"
                });
            }

            bool bookExists = await _context.Books
                .AnyAsync(x => x.Id == bookId && !x.IsDeleted);

            if (!bookExists)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu"
                });
            }

            var pages =
                await _bookImportService
                    .ImportPdfAsync(
                        bookId,
                        file);

            if (!pages.Any())
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Không đọc được nội dung PDF"
                });
            }

            var oldPages = await _context.Pages
                .Where(x => x.BookId == bookId)
                .ToListAsync();

            _context.Pages.RemoveRange(oldPages);

            _context.Pages.AddRange(pages);

            var book = await _context.Books
    .FirstAsync(x => x.Id == bookId);

            book.TotalPages = pages.Count;
            book.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                totalPages = pages.Count,
                message = $"Đã nhập {pages.Count} trang từ PDF"
            });
        }


        // =====================================
        // IMPORT WORD
        // =====================================

        [HttpPost("import-word")]
        [RequestSizeLimit(100_000_000)]
        public async Task<IActionResult> ImportWord(
      string bookId,
      IFormFile? file)
        {
            if (file == null || file.Length == 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Vui lòng chọn file Word"
                });
            }

            bool bookExists = await _context.Books
                .AnyAsync(x => x.Id == bookId && !x.IsDeleted);

            if (!bookExists)
            {
                return NotFound(new
                {
                    success = false,
                    message = "Không tìm thấy tài liệu"
                });
            }

            var pages =
                await _bookImportService
                    .ImportWordAsync(
                        bookId,
                        file);

            if (!pages.Any())
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Không đọc được nội dung Word"
                });
            }

            var oldPages = await _context.Pages
                .Where(x => x.BookId == bookId)
                .ToListAsync();

            _context.Pages.RemoveRange(oldPages);

            _context.Pages.AddRange(pages);

            var book = await _context.Books
    .FirstAsync(x => x.Id == bookId);

            book.TotalPages = pages.Count;
            book.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                totalPages = pages.Count,
                message = $"Đã nhập {pages.Count} trang từ Word"
            });
        }
    }

}
