using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CommentsController : ControllerBase
    {
        private readonly AppDbContext _context;
        public CommentsController(AppDbContext context) => _context = context;

        [HttpPost]
        public async Task<IActionResult> AddComment(Comment model)
        {
            model.Id = Guid.NewGuid().ToString();
            model.CreatedAt = DateTime.UtcNow;
            _context.Comments.Add(model);
            await _context.SaveChangesAsync();
            return Ok(model);
        }

        [HttpGet("book/{bookId}")]
        public async Task<IActionResult> GetComments(string bookId)
        {
            var comments = await _context.Comments
                .Where(c => c.BookId == bookId)
                .Include(c => c.User)
                .ToListAsync();
            return Ok(comments);
        }
    }

}
