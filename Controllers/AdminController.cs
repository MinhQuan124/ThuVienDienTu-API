using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    public class AdminController : Controller
    {
        private readonly AppDbContext _context;

        public AdminController(AppDbContext context)
        {
            _context = context;
        }

        // ========== LOGIN ==========
        [HttpGet]
        public IActionResult Login()
        {
            if (HttpContext.Session.GetString("Email") != null)
                return RedirectToAction("Index", "Admin");

            if (Request.Cookies["Email"] != null)
            {
                HttpContext.Session.SetString("Email", Request.Cookies["Email"]);
                HttpContext.Session.SetString("Role", Request.Cookies["Role"]);
                HttpContext.Session.SetString("FullName", Request.Cookies["FullName"]);
                return RedirectToAction("Index", "Admin");
            }

            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(string email, string password, bool rememberMe)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                ViewData["ErrorEmail"] = "Vui lòng nhập email!";
                return View();
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                ViewData["ErrorPassword"] = "Vui lòng nhập mật khẩu!";
                return View();
            }

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);

            if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                ViewData["ErrorPassword"] = "Email hoặc mật khẩu không đúng!";
                return View();
            }

            if (user.Role != "Admin")
            {
                ViewData["ErrorEmail"] = "Tài khoản này không có quyền quản trị!";
                return View();
            }

            // => Nếu đăng nhập đúng
            HttpContext.Session.SetString("Email", user.Email);
            HttpContext.Session.SetString("Role", user.Role);
            HttpContext.Session.SetString("FullName", user.FullName);


            if (rememberMe)
            {
                CookieOptions option = new CookieOptions
                {
                    Expires = DateTime.Now.AddDays(7),
                    HttpOnly = true
                };

                Response.Cookies.Append("Email", user.Email, option);
                Response.Cookies.Append("Role", user.Role, option);
                Response.Cookies.Append("FullName", user.FullName, option);
            }

            return RedirectToAction("Index", "Books");
        }


        [HttpGet]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            Response.Cookies.Delete("Email");
            Response.Cookies.Delete("Role");

            TempData["Success"] = "Đã đăng xuất!";
            return RedirectToAction("Login", "Admin");
        }

        // ========== CRUD ADMIN ==========
        public IActionResult Index()
        {
            var admins = _context.Users.Where(u => u.Role == "Admin").ToList();
            return View(admins);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(User user)
        {
            if (!ModelState.IsValid)
                return View(user);

            if (_context.Users.Any(u => u.Email == user.Email))
            {
                TempData["Error"] = "Email này đã tồn tại!";
                return View(user);
            }

            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                ModelState.AddModelError("PasswordHash", "Mật khẩu không được để trống!");
                return View(user);
            }

            user.Id = Guid.NewGuid().ToString();
            user.Role = "Admin";
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(user.PasswordHash);

            _context.Users.Add(user);
            _context.SaveChanges();

            TempData["Success"] = "Thêm quản trị viên thành công!";
            return RedirectToAction(nameof(Index));
        }


        [HttpGet]
        public IActionResult Edit(string id)
        {
            var admin = _context.Users.FirstOrDefault(u => u.Id == id && u.Role == "Admin");
            if (admin == null) return NotFound();

            var model = new UserEditViewModel
            {
                Id = admin.Id,
                FullName = admin.FullName,
                Email = admin.Email,
                Role = admin.Role
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(UserEditViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var existing = _context.Users.FirstOrDefault(u => u.Id == model.Id && u.Role == "Admin");
            if (existing == null) return NotFound();

            // Cập nhật thông tin cơ bản
            existing.FullName = model.FullName;
            existing.Email = model.Email;

            //  Nếu có nhập mật khẩu mới thì cập nhật hash
            if (!string.IsNullOrWhiteSpace(model.Password))
            {
                existing.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password);
            }

            // Dùng Update() thay vì Attach() để EF không validate lại [Required]
            _context.Users.Update(existing);

            //  Báo EF chỉ cập nhật những trường cần thiết
            _context.Entry(existing).Property(u => u.FullName).IsModified = true;
            _context.Entry(existing).Property(u => u.Email).IsModified = true;

            // Nếu có mật khẩu mới thì update field đó
            if (!string.IsNullOrWhiteSpace(model.Password))
            {
                _context.Entry(existing).Property(u => u.PasswordHash).IsModified = true;
            }
            else
            {
                // Không nhập mật khẩu → không động vào trường PasswordHash
                _context.Entry(existing).Property(u => u.PasswordHash).IsModified = false;
            }

            //  Lưu thay đổi
            _context.SaveChanges();

            TempData["Success"] = "Cập nhật thông tin quản trị viên thành công!";
            return RedirectToAction(nameof(Index));
        }



        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(string id)
        {
            var admin = _context.Users.FirstOrDefault(u => u.Id == id && u.Role == "Admin");
            if (admin == null)
            {
                TempData["Error"] = "Không tìm thấy quản trị viên!";
                return RedirectToAction(nameof(Index));
            }

            _context.Users.Remove(admin);
            _context.SaveChanges();

            TempData["Success"] = "Xóa quản trị viên thành công!";
            return RedirectToAction(nameof(Index));
        }
    }
}
