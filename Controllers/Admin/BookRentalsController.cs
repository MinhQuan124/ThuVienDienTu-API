using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class BookRentalsController : Controller
    {
        private readonly AppDbContext _context;

        public BookRentalsController(AppDbContext context)
        {
            _context = context;
        }

        // =============================
        // ĐANG THUÊ
        // =============================
        public async Task<IActionResult> Index()
        {
            var now = DateTime.UtcNow;

            var rentals = await _context.BookRentals
                .AsNoTracking()
                .Include(r => r.User)
                .Include(r => r.Book)
                .Where(r =>
                    r.IsActive &&
                    r.ExpireDate > now)
                .OrderBy(r => r.ExpireDate)
                .ToListAsync();

            return View(rentals);
        }

        // =============================
        // QUÁ HẠN (chỉ hiển thị)
        // =============================
        public async Task<IActionResult> Overdue()
        {
            var now = DateTime.UtcNow;

            var rentals = await _context.BookRentals
                .AsNoTracking()
                .Include(r => r.User)
                .Include(r => r.Book)
                .Where(r =>
                    r.IsActive &&
                    r.ExpireDate <= now)
                .OrderBy(r => r.ExpireDate)
                .ToListAsync();

            return View(rentals);
        }

        // =============================
        // LỊCH SỬ
        // =============================
        public async Task<IActionResult> History()
        {
            var rentals = await _context.BookRentals
                .AsNoTracking()
                .Include(r => r.User)
                .Include(r => r.Book)
                .OrderByDescending(r => r.StartDate)
                .ToListAsync();

            return View(rentals);
        }

        // =============================
        // CHI TIẾT
        // =============================
        public async Task<IActionResult> Details(string id)
        {
            var rental = await _context.BookRentals
                .AsNoTracking()
                .Include(r => r.User)
                .Include(r => r.Book)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rental == null)
                return NotFound();

            return View(rental);
        }

        // =============================
        // ADMIN TRẢ SÁCH
        // =============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Return(string id)
        {
            using var transaction =
                await _context.Database.BeginTransactionAsync();

            var rental = await _context.BookRentals
                .Include(r => r.Book)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (rental == null)
                return NotFound();

            if (!rental.IsActive)
            {
                TempData["error"] =
                    "Sách đã được trả hoặc hết hạn trước đó.";

                return RedirectToAction(nameof(Index));
            }

            rental.IsActive = false;

            if (rental.Book != null)
                rental.Book.Quantity += 1;

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            TempData["success"] =
                "Đã trả sách thành công.";

            return RedirectToAction(nameof(Index));
        }
    }
}