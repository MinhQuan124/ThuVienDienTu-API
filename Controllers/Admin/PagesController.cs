using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [ApiController]
    [Route("api/books/{bookId}/pages")]
    public class PagesController : StaffBaseController
    {
        private readonly AppDbContext _context;
        public PagesController(AppDbContext context) => _context = context;

        [HttpGet("{pageNumber}")]
        public async Task<IActionResult> GetPage(string bookId, int pageNumber)
        {
            var page = await _context.Pages
                .FirstOrDefaultAsync(p => p.BookId == bookId && p.PageNumber == pageNumber);
            return page == null ? NotFound() : Ok(page);
        }
    }

}
