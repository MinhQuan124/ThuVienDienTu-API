using Microsoft.AspNetCore.Mvc;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    public class CategoriesController : Controller
    {
        private readonly AppDbContext _context;
        public CategoriesController(AppDbContext context) => _context = context;

        public IActionResult Index()
        {
            var categories = _context.Categories.ToList();
            return View(categories);
        }

        [HttpGet]
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Category model)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                _context.Categories.Add(model);
                _context.SaveChanges();
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "❌ Lỗi khi lưu: " + ex.Message);
                return View(model);
            }
        }

        //  API cho modal
        [HttpPost]
        public IActionResult CreateAjax([FromBody] Category category)
        {
            if (category == null || string.IsNullOrWhiteSpace(category.Name))
                return BadRequest("❌ Dữ liệu không hợp lệ");

            category.Id = Guid.NewGuid().ToString();
            _context.Categories.Add(category);
            _context.SaveChanges();

            return Json(new { id = category.Id, name = category.Name });
        }

        [HttpPost]
        public async Task<IActionResult> CreateQuick([FromBody] Category category)
        {
            if (string.IsNullOrWhiteSpace(category.Name)) return BadRequest("Tên không hợp lệ.");
            _context.Categories.Add(category);
            await _context.SaveChangesAsync();
            return Json(new { id = category.Id, name = category.Name });
        }

    }
}
