using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [ApiController]
    [Route("api/[controller]")]
    public class FavoritesController : StaffBaseController
    {
        private readonly AppDbContext _context;
        public FavoritesController(AppDbContext context) => _context = context;

        [HttpPost]
        public async Task<IActionResult> AddFavorite(Favorite model)
        {
            var exists = await _context.Favorites
                .AnyAsync(f => f.UserId == model.UserId && f.BookId == model.BookId);

            if (exists) return BadRequest("Đã yêu thích sách này.");

            model.Id = Guid.NewGuid().ToString();
            model.CreatedAt = DateTime.UtcNow;
            _context.Favorites.Add(model);
            await _context.SaveChangesAsync();
            return Ok(model);
        }

        [HttpGet("{userId}")]
        public async Task<IActionResult> GetFavorites(string userId)
        {
            var favorites = await _context.Favorites
                .Where(f => f.UserId == userId)
                .Include(f => f.Book)
                .ToListAsync();
            return Ok(favorites);
        }
    }

}
