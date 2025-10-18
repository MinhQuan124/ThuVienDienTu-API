using Microsoft.AspNetCore.Mvc;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    public class AuthorsController : Controller
    {
        private readonly AppDbContext _context;
        public AuthorsController(AppDbContext context) => _context = context;

        public IActionResult Index()
        {
            var authors = _context.Authors.ToList();
            return View(authors);
        }

        [HttpGet]
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Author model)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                _context.Authors.Add(model);
                _context.SaveChanges();
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "❌ Lỗi khi lưu: " + ex.Message);
                return View(model);
            }
        }

        // ✅ API cho modal (JSON)
        [HttpPost]
        public IActionResult CreateAjax([FromBody] Author author)
        {
            if (author == null || string.IsNullOrWhiteSpace(author.Name))
                return BadRequest("❌ Dữ liệu không hợp lệ");

            author.Id = Guid.NewGuid().ToString();
            _context.Authors.Add(author);
            _context.SaveChanges();

            return Json(new { id = author.Id, name = author.Name });
        }
    }
}
