using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    [ApiController]
    [Route("api/books/{bookId}/admin-pages")]
    public class PagesAdminController : ControllerBase
    {
        private readonly AppDbContext _context;
        public PagesAdminController(AppDbContext context) => _context = context;

        [HttpGet]
        public async Task<IActionResult> GetAllPages(string bookId)
        {
            var pages = await _context.Pages
                .Where(p => p.BookId == bookId)
                .OrderBy(p => p.PageNumber)
                .ToListAsync();
            return Ok(pages);
        }

        [HttpPost]
        public async Task<IActionResult> AddPage(string bookId, Page model)
        {
            model.Id = Guid.NewGuid().ToString();
            model.BookId = bookId;
            _context.Pages.Add(model);
            await _context.SaveChangesAsync();
            return Ok(model);
        }

        [HttpPut("{pageNumber}")]
        public async Task<IActionResult> UpdatePage(string bookId, int pageNumber, Page model)
        {
            var page = await _context.Pages
                .FirstOrDefaultAsync(p => p.BookId == bookId && p.PageNumber == pageNumber);
            if (page == null) return NotFound();

            page.Title = model.Title;
            page.Content = model.Content;
            await _context.SaveChangesAsync();
            return Ok(page);
        }

        [HttpDelete("{pageNumber}")]
        public async Task<IActionResult> DeletePage(string bookId, int pageNumber)
        {
            var page = await _context.Pages
                .FirstOrDefaultAsync(p => p.BookId == bookId && p.PageNumber == pageNumber);
            if (page == null) return NotFound();

            _context.Pages.Remove(page);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
