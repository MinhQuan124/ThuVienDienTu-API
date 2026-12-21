using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class CartController : StaffBaseController
    {
        private readonly AppDbContext _context;

        public CartController(AppDbContext context)
        {
            _context = context;
        }

        // ======================================================
        // 📚 Danh sách giỏ sách
        // ======================================================
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var carts = await _context.Carts
                .Include(c => c.User)
                .Include(c => c.Items)
                .OrderByDescending(c => c.UpdatedAt)
                .ToListAsync();

            return View(carts);
        }

        // ======================================================
        // 📖 Chi tiết giỏ sách
        // ======================================================
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var cart = await _context.Carts
                .Include(c => c.User)
                .Include(c => c.Items)
                .ThenInclude(i => i.Book)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (cart == null)
                return NotFound();

            return View(cart);
        }

        // ======================================================
        // ❌ Xóa item khỏi cart
        // ======================================================
        [HttpPost]
        public async Task<IActionResult> RemoveItem(int id)
        {
            var item = await _context.CartItems.FindAsync(id);

            if (item == null)
                return Json(new { success = false, message = "Không tìm thấy item." });

            _context.CartItems.Remove(item);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Đã xóa khỏi giỏ." });
        }

        // ======================================================
        // 🧹 Clear toàn bộ cart
        // ======================================================
        [HttpPost]
        public async Task<IActionResult> Clear(int id)
        {
            var items = await _context.CartItems
                .Where(i => i.CartId == id)
                .ToListAsync();

            _context.CartItems.RemoveRange(items);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã xóa toàn bộ giỏ sách.";
            return RedirectToAction(nameof(Index));
        }

        // ======================================================
        // 🧹 Clear cart theo user
        // ======================================================
        [HttpPost]
        public async Task<IActionResult> ClearUserCart(string userId)
        {
            var items = await _context.CartItems
                .Include(i => i.Cart)
                .Where(i => i.Cart.UserId == userId && !i.Cart.IsCheckedOut)
                .ToListAsync();

            _context.CartItems.RemoveRange(items);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã xóa giỏ sách của người dùng.";
            return RedirectToAction(nameof(Index));
        }

        // ======================================================
        // 📊 Cart Statistics
        // ======================================================
        [HttpGet]
        public async Task<IActionResult> Statistics()
        {
            var totalCarts = await _context.Carts.CountAsync();

            var totalItems = await _context.CartItems.CountAsync();

            var activeCarts = await _context.Carts
                .CountAsync(c => !c.IsCheckedOut);

            // Top books
            var topBooks = await _context.CartItems
                .Include(x => x.Book)
                .GroupBy(x => new { x.BookId, x.Book.Title })
                .Select(g => new
                {
                    Title = g.Key.Title,
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Count)
                .Take(5)
                .ToListAsync();

            // Top users
            var topUsers = await _context.CartItems
                .Include(x => x.Cart)
                .ThenInclude(c => c.User)
                .GroupBy(x => new { x.Cart.UserId, x.Cart.User.FullName })
                .Select(g => new
                {
                    FullName = g.Key.FullName,
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Count)
                .Take(5)
                .ToListAsync();

            // Chart 7 ngày
            var cartChart = await _context.CartItems
                .GroupBy(x => x.CreatedAt.Date)
                .Select(g => new
                {
                    date = g.Key,
                    count = g.Count()
                })
                .OrderBy(x => x.date)
                .ToListAsync();

            ViewBag.TopBooks = topBooks;
            ViewBag.TopUsers = topUsers;
            ViewBag.CartChart = cartChart;

            return View(new
            {
                totalCarts,
                totalItems,
                activeCarts
            });
        }
    }
}