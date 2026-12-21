using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers.Api
{
    [Route("api/[controller]")]
    [ApiController]
    public class CategoryApiController : ControllerBase
    {
        private readonly AppDbContext _context;

        // =====================================================
        // 🔐 PAGINATION LIMITS - PRODUCTION HARDENING
        // =====================================================
        private const int MinPage = 1;
        private const int MaxPage = 100000;

        private const int MinPageSize = 1;
        private const int MaxPageSize = 100;

        public CategoryApiController(AppDbContext context)
        {
            _context = context;
        }

        // =====================================================
        // 📚 LẤY TẤT CẢ THỂ LOẠI
        // =====================================================
        [HttpGet]
        public IActionResult GetAll()
        {
            var categories = _context.Categories
                .AsNoTracking()
                .Select(c => new
                {
                    c.Id,
                    c.Name
                })
                .ToList();

            return Ok(categories);
        }

        // =====================================================
        // 📖 LẤY SÁCH THEO THỂ LOẠI
        // =====================================================
        [HttpGet("{id}/books")]
        public IActionResult GetBooksByCategory(
            string id,
            int page = 1,
            int pageSize = 10)
        {
            // =================================================
            // 🔐 VALIDATE CATEGORY ID
            // =================================================
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    message = "Mã thể loại không hợp lệ."
                });
            }

            // =================================================
            // 🔐 HARDEN PAGINATION
            // Không cho client gửi page/pageSize quá lớn
            // =================================================
            page = Math.Clamp(page, MinPage, MaxPage);
            pageSize = Math.Clamp(
                pageSize,
                MinPageSize,
                MaxPageSize
            );

            var baseUrl = $"{Request.Scheme}://{Request.Host}";

            // =================================================
            // 🔎 KIỂM TRA THỂ LOẠI
            // =================================================
            var categoryExists = _context.Categories
                .AsNoTracking()
                .Any(c => c.Id == id);

            if (!categoryExists)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy thể loại."
                });
            }

            // =================================================
            // 📚 QUERY SÁCH
            // =================================================
            var query = _context.Books
                .AsNoTracking()
                .Where(b =>
                    b.CategoryId == id &&
                    !b.IsDeleted
                )
                .Include(b => b.Category)
                .OrderByDescending(b => b.Id);

            // =================================================
            // 📊 TỔNG SỐ SÁCH
            // =================================================
            var totalBooks = query.Count();

            // =================================================
            // 📄 PHÂN TRANG
            // =================================================
            var pagedBooks = query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(b => new
                {
                    b.Id,
                    b.Title,
                    b.Author,
                    b.Image,
                    b.Slug,
                    b.Views,
                    b.Type,
                    b.Quantity,
                    b.CategoryId,

                    Category = b.Category != null
                        ? b.Category.Name
                        : null,

                    ImageUrl = b.Image != null
                        ? baseUrl + b.Image
                        : null
                })
                .ToList();

            // =================================================
            // 📦 RESPONSE
            // =================================================
            return Ok(new
            {
                totalBooks,
                page,
                pageSize,
                totalPages = (int)Math.Ceiling(
                    totalBooks / (double)pageSize
                ),
                books = pagedBooks
            });
        }
    }
}