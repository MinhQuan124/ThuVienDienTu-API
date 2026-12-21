using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class PagesManagementController : StaffBaseController
    {
        private readonly AppDbContext _context;

        public PagesManagementController(AppDbContext context)
        {
            _context = context;
        }

        // =====================================
        // DANH SÁCH TRANG CỦA SÁCH
        // =====================================

        [HttpGet]
        public async Task<IActionResult> Index(string bookId)
        {
            if (string.IsNullOrWhiteSpace(bookId))
                return BadRequest();

            var book = await _context.Books
                .AsNoTracking()
                .Include(x => x.Author)
                .Include(x => x.Publisher)
                .FirstOrDefaultAsync(x =>
                    x.Id == bookId &&
                    !x.IsDeleted);

            if (book == null)
                return NotFound();

            ViewBag.BookId = book.Id;
            ViewBag.BookTitle = book.Title;
            ViewBag.AuthorName = book.Author?.Name;
            ViewBag.PublisherName = book.Publisher?.Name;
            ViewBag.TotalPages = await _context.Pages
                .CountAsync(x => x.BookId == bookId);

            return View();
        }
    }
}