using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Controllers.Admin;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Payments;

namespace ThuVienDienTuApi.Controllers.Admin.Payment;

[Authorize(Roles = "Admin")]
public class AdminPaymentPackagesController
    : AdminBaseController
{
    private readonly AppDbContext _context;

    public AdminPaymentPackagesController(
        AppDbContext context)
    {
        _context = context;
    }

    /*
    =====================================
    DANH SÁCH GÓI NẠP
    =====================================
    */

    public async Task<IActionResult> Index()
    {
        var packages =
            await _context.PaymentPackages
            .OrderBy(x => x.DisplayOrder)
            .ThenBy(x => x.Amount)
            .ToListAsync();

        return View(packages);
    }

    /*
    =====================================
    THÊM GÓI NẠP
    =====================================
    */

    public IActionResult Create()
    {
        return View(
            new PaymentPackage
            {
                IsActive = true,
                DisplayOrder = 1
            });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        PaymentPackage model)
    {
        if (!ValidatePackage(model))
        {
            return View(model);
        }

        model.Id =
            Guid.NewGuid();

        model.CreatedAt =
            DateTime.UtcNow;

        model.UpdatedAt =
            DateTime.UtcNow;

        _context.PaymentPackages
            .Add(model);

        await _context.SaveChangesAsync();

        TempData["Success"] =
            "Đã thêm gói nạp xu";

        return RedirectToAction(
            nameof(Index));
    }

    /*
    =====================================
    SỬA GÓI NẠP
    =====================================
    */

    public async Task<IActionResult> Edit(
        Guid id)
    {
        var package =
            await _context.PaymentPackages
            .FirstOrDefaultAsync(x =>
                x.Id == id);

        if (package == null)
        {
            return NotFound();
        }

        return View(package);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        Guid id,
        PaymentPackage model)
    {
        var package =
            await _context.PaymentPackages
            .FirstOrDefaultAsync(x =>
                x.Id == id);

        if (package == null)
        {
            return NotFound();
        }

        if (!ValidatePackage(model))
        {
            return View(model);
        }

        package.Name =
            model.Name.Trim();

        package.Amount =
            model.Amount;

        package.CoinAmount =
            model.CoinAmount;

        package.BonusCoin =
            model.BonusCoin;

        package.DisplayOrder =
            model.DisplayOrder;

        package.IsActive =
            model.IsActive;

        package.UpdatedAt =
            DateTime.UtcNow;

        await _context.SaveChangesAsync();

        TempData["Success"] =
            "Đã cập nhật gói nạp xu";

        return RedirectToAction(
            nameof(Index));
    }

    /*
    =====================================
    BẬT / TẮT
    =====================================
    */

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(
        Guid id)
    {
        var package =
            await _context.PaymentPackages
            .FirstOrDefaultAsync(x =>
                x.Id == id);

        if (package == null)
        {
            return NotFound();
        }

        package.IsActive =
            !package.IsActive;

        package.UpdatedAt =
            DateTime.UtcNow;

        await _context.SaveChangesAsync();

        TempData["Success"] =
            package.IsActive
                ? "Đã bật gói nạp"
                : "Đã tạm dừng gói nạp";

        return RedirectToAction(
            nameof(Index));
    }

    /*
    =====================================
    XÓA
    =====================================
    */

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        Guid id)
    {
        var package =
            await _context.PaymentPackages
            .FirstOrDefaultAsync(x =>
                x.Id == id);

        if (package == null)
        {
            return NotFound();
        }

        _context.PaymentPackages
            .Remove(package);

        await _context.SaveChangesAsync();

        TempData["Success"] =
            "Đã xóa gói nạp xu";

        return RedirectToAction(
            nameof(Index));
    }

    /*
    =====================================
    VALIDATE
    =====================================
    */

    private bool ValidatePackage(
        PaymentPackage model)
    {
        if (string.IsNullOrWhiteSpace(
            model.Name))
        {
            ModelState.AddModelError(
                nameof(model.Name),
                "Vui lòng nhập tên gói");
        }

        if (model.Amount <= 0)
        {
            ModelState.AddModelError(
                nameof(model.Amount),
                "Số tiền phải lớn hơn 0");
        }

        if (model.CoinAmount <= 0)
        {
            ModelState.AddModelError(
                nameof(model.CoinAmount),
                "Số xu phải lớn hơn 0");
        }

        if (model.BonusCoin < 0)
        {
            ModelState.AddModelError(
                nameof(model.BonusCoin),
                "Xu thưởng không hợp lệ");
        }

        return ModelState.IsValid;
    }
}