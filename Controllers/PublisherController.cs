using Microsoft.AspNetCore.Mvc;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    public class PublishersController : Controller
    {
        private readonly AppDbContext _context;
        public PublishersController(AppDbContext context) => _context = context;

        public IActionResult Index()
        {
            var publishers = _context.Publishers.ToList();
            return View(publishers);
        }

        [HttpGet]
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Publisher model)
        {
            if (!ModelState.IsValid) return View(model);

            try
            {
                _context.Publishers.Add(model);
                _context.SaveChanges();
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "❌ Lỗi khi lưu: " + ex.Message);
                return View(model);
            }
        }

        // ✅ API cho modal
        [HttpPost]
        public IActionResult CreateAjax([FromBody] Publisher publisher)
        {
            if (publisher == null || string.IsNullOrWhiteSpace(publisher.Name))
                return BadRequest("❌ Dữ liệu không hợp lệ");

            publisher.Id = Guid.NewGuid().ToString();
            _context.Publishers.Add(publisher);
            _context.SaveChanges();

            return Json(new { id = publisher.Id, name = publisher.Name });
        }

        [HttpPost]
        public async Task<IActionResult> CreateQuick([FromBody] Publisher publisher)
        {
            if (string.IsNullOrWhiteSpace(publisher.Name)) return BadRequest("Tên không hợp lệ.");
            _context.Publishers.Add(publisher);
            await _context.SaveChangesAsync();
            return Json(new { id = publisher.Id, name = publisher.Name });
        }

    }
}
