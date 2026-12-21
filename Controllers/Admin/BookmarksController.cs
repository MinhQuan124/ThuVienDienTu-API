using Microsoft.AspNetCore.Mvc;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using Microsoft.EntityFrameworkCore;


namespace ThuVienDienTuApi.Controllers.Admin
{
    [ApiController]
    [Route("api/[controller]")]
    public class BookmarksController : StaffBaseController
    {
        private readonly AppDbContext _context;
        public BookmarksController(AppDbContext context) => _context = context;

        [HttpPost]
        public async Task<IActionResult> SetBookmark(Bookmark model)
        {
            var existing = await _context.Bookmarks
                .FirstOrDefaultAsync(b => b.UserId == model.UserId && b.BookId == model.BookId);

            if (existing != null)
            {
                existing.PageNumber = model.PageNumber;
                existing.UpdatedAt = DateTime.UtcNow;
            }
            else
            {
                model.Id = Guid.NewGuid().ToString();
                _context.Bookmarks.Add(model);
            }

            await _context.SaveChangesAsync();
            return Ok(model);
        }

        [HttpGet("{userId}/{bookId}")]
        public async Task<IActionResult> GetBookmark(string userId, string bookId)
        {
            var bookmark = await _context.Bookmarks
                .FirstOrDefaultAsync(b => b.UserId == userId && b.BookId == bookId);
            return bookmark == null ? NotFound() : Ok(bookmark);
        }
    }

}
