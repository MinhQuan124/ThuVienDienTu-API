using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;
using System.Globalization;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using System.Text;

namespace ThuVienDienTuApi.Controllers
{
    public class BooksController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public BooksController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // Trang danh sách sách
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var books = await _context.Books
                .Where(b => !b.IsDeleted)
                .Include(b => b.Author)
                .Include(b => b.Category)
                .Include(b => b.Publisher)
                .OrderByDescending(b => b.UpdatedAt ?? b.CreatedAt) // Ưu tiên sách mới cập nhật
                .ToListAsync();

            return View(books);
        }



        //  Trang thêm mới sách
        [HttpGet]
        public IActionResult Create()
        {
            ViewBag.Authors = _context.Authors
                .Select(a => new SelectListItem
                {
                    Value = a.Id,
                    Text = a.Name
                }).ToList();

            ViewBag.Categories = _context.Categories
                .Select(c => new SelectListItem
                {
                    Value = c.Id,
                    Text = c.Name
                }).ToList();

            ViewBag.Publishers = _context.Publishers
                .Select(p => new SelectListItem
                {
                    Value = p.Id,
                    Text = p.Name
                }).ToList();

            return View();
        }

        // Xử lý form thêm sách
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Book book, IFormFile? ImageFile)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.Authors = _context.Authors.ToList();
                ViewBag.Categories = _context.Categories.ToList();
                ViewBag.Publishers = _context.Publishers.ToList();
                return View(book);
            }

            //  Upload ảnh
            if (ImageFile != null)
            {
                string fileName = Guid.NewGuid() + Path.GetExtension(ImageFile.FileName);
                string path = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/images/books", fileName);
                using (var stream = new FileStream(path, FileMode.Create))
                {
                    await ImageFile.CopyToAsync(stream);
                }
                book.Image = "/images/books/" + fileName;
            }

            // Tạo slug duy nhất từ tiêu đề
            book.Slug = GenerateUniqueSlug(book.Title);

            // Lưu sách
            _context.Books.Add(book);
            await _context.SaveChangesAsync();

            // Lưu các trang (nếu có)
            if (book.BookPages != null && book.BookPages.Count > 0)
            {
                int pageNum = 1;
                foreach (var p in book.BookPages)
                {
                    var page = new Page
                    {
                        Id = Guid.NewGuid().ToString(),
                        BookId = book.Id,
                        PageNumber = pageNum++,
                        Content = p.Content,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.Pages.Add(page);
                }
                await _context.SaveChangesAsync();
            }

            TempData["Success"] = "Thêm sách và nội dung thành công!";
            return RedirectToAction(nameof(Index));
        }

        // Tạo slug duy nhất
        private string GenerateUniqueSlug(string title)
        {
            string baseSlug = GenerateSlug(title);
            string slug = baseSlug;
            int count = 1;

            while (_context.Books.Any(b => b.Slug == slug))
            {
                slug = $"{baseSlug}-{count}";
                count++;
            }

            return slug;
        }

        // Xử lý slug từ tiêu đề
        private string GenerateSlug(string title)
        {
            string slug = title.ToLowerInvariant();
            slug = Regex.Replace(slug.Normalize(NormalizationForm.FormD), @"\p{IsCombiningDiacriticalMarks}+", "");
            slug = Regex.Replace(slug, @"[^a-z0-9\s-]", "");
            slug = Regex.Replace(slug, @"\s+", "-").Trim('-');
            return slug;
        }

        //  Xem chi tiết sách
        [HttpGet]
        public async Task<IActionResult> Details(string id)
        {
            if (id == null) return NotFound();

            var book = await _context.Books
                .Include(b => b.Author)
                .Include(b => b.Category)
                .Include(b => b.Publisher)
                .Include(b => b.Pages)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (book == null) return NotFound();

            return View(book);
        }

        // ✏️ Sửa sách
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (id == null) return NotFound();

            var book = await _context.Books
                .Include(b => b.Pages)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (book == null) return NotFound();

            ViewBag.Authors = new SelectList(_context.Authors, "Id", "Name", book.AuthorId);
            ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name", book.CategoryId);
            ViewBag.Publishers = new SelectList(_context.Publishers, "Id", "Name", book.PublisherId);

            return View(book);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, Book book, IFormFile? ImageFile)
        {
            if (id != book.Id) return NotFound();

            var existingBook = await _context.Books
                .Include(b => b.Pages)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (existingBook == null) return NotFound();

            // cập nhật thông tin cơ bản
            existingBook.Title = book.Title;
            existingBook.Description = book.Description;
            existingBook.CategoryId = book.CategoryId;
            existingBook.AuthorId = book.AuthorId;
            existingBook.PublisherId = book.PublisherId;
            existingBook.Type = book.Type;
            existingBook.Language = book.Language;
            existingBook.Quantity = book.Quantity;
            existingBook.Vip = book.Vip;
            existingBook.UpdatedAt = DateTime.UtcNow;

            // Ảnh mới (nếu có)
            if (ImageFile != null)
            {
                string fileName = Guid.NewGuid() + Path.GetExtension(ImageFile.FileName);
                string path = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/images/books", fileName);
                using (var stream = new FileStream(path, FileMode.Create))
                {
                    await ImageFile.CopyToAsync(stream);
                }
                existingBook.Image = "/images/books/" + fileName;
            }

            // cập nhật trang (nếu có)
            if (book.BookPages != null)
            {
                _context.Pages.RemoveRange(existingBook.Pages);
                int pageNum = 1;
                foreach (var p in book.BookPages)
                {
                    _context.Pages.Add(new Page
                    {
                        Id = Guid.NewGuid().ToString(),
                        BookId = book.Id,
                        PageNumber = pageNum++,
                        Content = p.Content,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật sách thành công!";
            return RedirectToAction(nameof(Index));
        }

        //  Soft Delete (ẩn sách)
        [HttpDelete]
        public async Task<IActionResult> DeleteAjax(string id)
        {
            var book = await _context.Books.FindAsync(id);
            if (book == null)
                return Json(new { success = false, message = "❌ Không tìm thấy sách!" });

            // 🖼️ Di chuyển ảnh sang thư mục backup
            if (!string.IsNullOrEmpty(book.Image))
            {
                try
                {
                    string oldPath = Path.Combine(_env.WebRootPath, book.Image.TrimStart('/'));
                    string backupDir = Path.Combine(_env.WebRootPath, "images/deleted_books");

                    if (!Directory.Exists(backupDir))
                        Directory.CreateDirectory(backupDir);

                    if (System.IO.File.Exists(oldPath))
                    {
                        string fileName = Path.GetFileName(oldPath);
                        string newPath = Path.Combine(backupDir, fileName);
                        System.IO.File.Move(oldPath, newPath, true);
                        book.Image = "/images/deleted_books/" + fileName;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠️ Lỗi khi di chuyển ảnh: {ex.Message}");
                }
            }

            book.IsDeleted = true;
            book.DeletedAt = DateTime.UtcNow;
            _context.Update(book);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = $"📕 Đã chuyển sách \"{book.Title}\" vào thùng rác." });
        }


        //  Hiển thị danh sách sách đã xóa
        public async Task<IActionResult> Deleted()
        {
            var deletedBooks = await _context.Books
                .Where(b => b.IsDeleted)
                .Include(b => b.Author)
                .Include(b => b.Category)
                .Include(b => b.Publisher)
                .ToListAsync();

            return View(deletedBooks);
        }

        //  Khôi phục sách
        [HttpPost]
        public async Task<IActionResult> Restore(string id)
        {
            var book = await _context.Books.FindAsync(id);
            if (book == null)
                return Json(new { success = false, message = "❌ Không tìm thấy sách để khôi phục!" });

            // 🖼️ Di chuyển lại ảnh về thư mục /books/
            if (!string.IsNullOrEmpty(book.Image) && book.Image.Contains("/images/deleted_books/"))
            {
                try
                {
                    string oldPath = Path.Combine(_env.WebRootPath, book.Image.TrimStart('/'));
                    string restoreDir = Path.Combine(_env.WebRootPath, "images/books");

                    if (!Directory.Exists(restoreDir))
                        Directory.CreateDirectory(restoreDir);

                    if (System.IO.File.Exists(oldPath))
                    {
                        string fileName = Path.GetFileName(oldPath);
                        string newPath = Path.Combine(restoreDir, fileName);
                        System.IO.File.Move(oldPath, newPath, true);
                        book.Image = "/images/books/" + fileName;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠️ Lỗi khi khôi phục ảnh: {ex.Message}");
                }
            }

            book.IsDeleted = false;
            book.DeletedAt = null;
            book.UpdatedAt = DateTime.UtcNow;

            _context.Update(book);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = $"✅ Đã khôi phục sách: {book.Title}" });
        }



        // Xóa vĩnh viễn (Hard Delete)
        [HttpDelete]
        public async Task<IActionResult> PermanentDelete(string id)
        {
            var book = await _context.Books
                .Include(b => b.Pages)
                .FirstOrDefaultAsync(b => b.Id == id);

            if (book == null)
                return Json(new { success = false, message = "❌ Không tìm thấy sách để xóa vĩnh viễn!" });

            // 🖼️ Xóa ảnh (bất kể đang ở đâu)
            if (!string.IsNullOrEmpty(book.Image))
            {
                var imagePath = Path.Combine(_env.WebRootPath, book.Image.TrimStart('/'));
                if (System.IO.File.Exists(imagePath))
                {
                    try { System.IO.File.Delete(imagePath); }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"⚠️ Lỗi khi xóa ảnh: {ex.Message}");
                    }
                }
            }

            // 🗒️ Xóa toàn bộ trang
            if (book.Pages != null && book.Pages.Any())
            {
                _context.Pages.RemoveRange(book.Pages);
            }

            _context.Books.Remove(book);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = $"🗑️ Đã xóa vĩnh viễn sách: {book.Title}" });
        }



    }
}
