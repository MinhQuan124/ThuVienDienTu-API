using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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

        // CREATE 
        [HttpGet]
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Author model)
        {
            if (!ModelState.IsValid)
                return View(model);

            model.Id = Guid.NewGuid().ToString();
            _context.Authors.Add(model);
            _context.SaveChanges();

            TempData["Success"] = " Thêm tác giả thành công!";
            return RedirectToAction(nameof(Index));
        }

        //  API cho modal 
        [HttpPost]
        public IActionResult CreateAjax([FromBody] Author author)
        {
            if (author == null || string.IsNullOrWhiteSpace(author.Name))
                return BadRequest(" Dữ liệu không hợp lệ");

            author.Id = Guid.NewGuid().ToString();
            _context.Authors.Add(author);
            _context.SaveChanges();

            return Json(new { id = author.Id, name = author.Name });
        }

        // UPDATE 
        [HttpGet]
        public IActionResult Edit(string id)
        {
            if (id == null) return NotFound();

            var author = _context.Authors.FirstOrDefault(a => a.Id == id);
            if (author == null) return NotFound();

            return View(author);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(Author model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Message"] = "Dữ liệu không hợp lệ!";
                TempData["MessageType"] = "error";
                return View(model);
            }

            var existing = _context.Authors.FirstOrDefault(a => a.Id == model.Id);
            if (existing == null)
            {
                TempData["Message"] = "Không tìm thấy tác giả!";
                TempData["MessageType"] = "error";
                return RedirectToAction("Index");
            }

            existing.Name = model.Name;
            existing.Bio = model.Bio;
            _context.Authors.Update(existing);
            _context.SaveChanges();

            TempData["Message"] = "Cập nhật tác giả thành công!";
            TempData["MessageType"] = "success";
            return RedirectToAction(nameof(Edit), new { id = model.Id });
        }



        // DELETE 
        [HttpGet]
        public IActionResult Delete(string id)
        {
            if (id == null) return NotFound();

            var author = _context.Authors.FirstOrDefault(a => a.Id == id);
            if (author == null) return NotFound();

            return View(author);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteConfirmed(string id)
        {
            var author = _context.Authors.FirstOrDefault(a => a.Id == id);
            if (author == null)
            {
                TempData["Error"] = "❌ Không tìm thấy tác giả!";
                return RedirectToAction(nameof(Index));
            }

            _context.Authors.Remove(author);
            _context.SaveChanges();

            TempData["Success"] = "✅ Xóa tác giả thành công!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public IActionResult DeleteAjax([FromBody] string id)
        {
            var author = _context.Authors.FirstOrDefault(a => a.Id == id);
            if (author == null)
                return NotFound(new { success = false, message = " Không tìm thấy tác giả!" });

            _context.Authors.Remove(author);
            _context.SaveChanges();

            return Json(new { success = true, message = " Xóa tác giả thành công!" });
        }


        // DETAILS 
        [HttpGet]
        public IActionResult Details(string id)
        {
            if (id == null) return NotFound();

            var author = _context.Authors
                .Include(a => a.Books)
                .FirstOrDefault(a => a.Id == id);

            if (author == null) return NotFound();

            return View(author);
        }

        [HttpPost]
        public async Task<IActionResult> CreateQuick([FromBody] Author author)
        {
            if (string.IsNullOrWhiteSpace(author.Name)) return BadRequest("Tên không hợp lệ.");
            _context.Authors.Add(author);
            await _context.SaveChangesAsync();
            return Json(new { id = author.Id, name = author.Name });
        }

    }
}
