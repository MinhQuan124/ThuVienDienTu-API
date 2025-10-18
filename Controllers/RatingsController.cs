using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class RatingsController : ControllerBase
    {
        private readonly AppDbContext _context;
        public RatingsController(AppDbContext context) => _context = context;

        [HttpPost]
        public async Task<IActionResult> RateBook(Rating model)
        {
            model.Id = Guid.NewGuid().ToString();
            model.CreatedAt = DateTime.UtcNow;
            _context.Ratings.Add(model);
            await _context.SaveChangesAsync();
            return Ok(model);
        }

        [HttpGet("book/{bookId}")]
        public async Task<IActionResult> GetRatings(string bookId)
        {
            var ratings = await _context.Ratings
                .Where(r => r.BookId == bookId)
                .ToListAsync();
            return Ok(ratings);
        }
    }

}
