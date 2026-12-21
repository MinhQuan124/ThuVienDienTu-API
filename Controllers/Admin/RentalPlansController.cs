using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class RentalPlansController : StaffBaseController
    {
        private readonly AppDbContext _context;

        public RentalPlansController(AppDbContext context)
        {
            _context = context;
        }

        // =========================================================
        // 📋 DANH SÁCH GÓI (có paging)
        // =========================================================
        public async Task<IActionResult> Index(int page = 1, int pageSize = 10)
        {
            var query = _context.RentalPlans
     .Where(p => p.IsActive)
     .OrderBy(p => p.SortOrder)
     .ThenBy(p => p.CreatedAt);

            var total = await query.CountAsync();

            var plans = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalPages = (int)Math.Ceiling((double)total / pageSize);
            ViewBag.TotalItems = total;

            return View(plans);
        }

        // =========================================================
        // ➕ TẠO GÓI
        // =========================================================
        public IActionResult Create() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RentalPlan model)
        {
            if (!ModelState.IsValid)
                return View(model);

            model.Id = Guid.NewGuid().ToString();
            model.CreatedAt = DateTime.UtcNow;

            _context.Add(model);
            await _context.SaveChangesAsync();

            TempData["success"] = "Tạo gói thuê thành công";
            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // ✏️ SỬA GÓI
        // =========================================================
        public async Task<IActionResult> Edit(string id)
        {
            var plan = await _context.RentalPlans.FindAsync(id);
            if (plan == null) return NotFound();

            return View(plan);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, RentalPlan model)
        {
            if (id != model.Id) return NotFound();

            if (!ModelState.IsValid)
                return View(model);

            var plan = await _context.RentalPlans.FindAsync(id);
            if (plan == null) return NotFound();

            plan.Name = model.Name;
            plan.Coins = model.Coins;
            plan.Days = model.Days;
            plan.BonusDays = model.BonusDays;
            plan.SortOrder = model.SortOrder;
            plan.IsActive = model.IsActive;

            await _context.SaveChangesAsync();

            TempData["success"] = "Cập nhật gói thành công";
            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // ❌ SOFT DELETE (AJAX)
        // =========================================================
        [HttpDelete]
        public async Task<IActionResult> DeleteAjax(string id)
        {
            var plan = await _context.RentalPlans.FindAsync(id);
            if (plan == null)
                return Json(new { success = false, message = "Không tìm thấy gói!" });

            plan.IsActive = false;
            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                message = $"Đã ẩn gói: {plan.Name}"
            });
        }

        // =========================================================
        // 🗑️ DANH SÁCH ĐÃ ẨN
        // =========================================================
        public async Task<IActionResult> Deleted()
        {
            var plans = await _context.RentalPlans
                .Where(p => !p.IsActive)
                .OrderBy(p => p.SortOrder)
                .ToListAsync();

            return View(plans);
        }

        // =========================================================
        // ♻️ KHÔI PHỤC
        // =========================================================
        [HttpPost]
        public async Task<IActionResult> Restore(string id)
        {
            var plan = await _context.RentalPlans.FindAsync(id);
            if (plan == null)
                return Json(new { success = false, message = "Không tìm thấy gói!" });

            plan.IsActive = true;
            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                message = $"Đã khôi phục gói: {plan.Name}"
            });
        }

        // =========================================================
        // 🔥 XÓA VĨNH VIỄN
        // =========================================================
        [HttpDelete]
        public async Task<IActionResult> PermanentDelete(string id)
        {
            var plan = await _context.RentalPlans.FindAsync(id);
            if (plan == null)
                return Json(new { success = false, message = "Không tìm thấy gói!" });

            _context.RentalPlans.Remove(plan);
            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                message = $"Đã xóa vĩnh viễn gói: {plan.Name}"
            });
        }

        // =========================================================
        // 🔄 BẬT / TẮT TRẠNG THÁI
        // =========================================================
        [HttpPost]
        public async Task<IActionResult> ToggleStatus(string id)
        {
            var plan = await _context.RentalPlans.FindAsync(id);
            if (plan == null) return NotFound();

            plan.IsActive = !plan.IsActive;
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // 🔼 CẬP NHẬT THỨ TỰ (AJAX)
        // =========================================================
        [HttpPost]
        public async Task<IActionResult> UpdateOrder(string id, int order)
        {
            var plan = await _context.RentalPlans.FindAsync(id);
            if (plan == null) return NotFound();

            plan.SortOrder = order;
            await _context.SaveChangesAsync();

            return Ok();
        }

        // =========================================================
        // 🔎 SEARCH AJAX
        // =========================================================
        [HttpGet]
        public async Task<IActionResult> SearchAjax(string? keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return Json(new { success = true, data = new List<object>() });

            string search = keyword.Trim().ToLower();

            var plans = await _context.RentalPlans
               .Where(p => p.Name.ToLower().Contains(search))
                .OrderBy(p => p.SortOrder)
                .Take(20)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Coins,
                    p.Days,
                    BonusDays = p.BonusDays ?? 0,
                    TotalDays = p.Days + (p.BonusDays ?? 0),
                    p.SortOrder
                })
                .ToListAsync();

            return Json(new { success = true, data = plans });
        }

        // =========================================================
        // 🗑️ XÓA (SOFT DELETE - POST)
        // =========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var plan = await _context.RentalPlans.FindAsync(id);
            if (plan == null) return NotFound();

            plan.IsActive = false;

            await _context.SaveChangesAsync();

            TempData["success"] = $"Đã chuyển gói '{plan.Name}' vào Thùng rác.";
            return RedirectToAction(nameof(Index));
        }
    }
}