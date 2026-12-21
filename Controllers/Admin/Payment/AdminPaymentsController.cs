using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Services;

namespace ThuVienDienTuApi.Controllers.Admin.Payment;

[Authorize(Roles = "Admin")]
public class AdminPaymentsController : AdminBaseController
{
    private readonly AppDbContext _context;

    private readonly PaymentService _paymentService;

    public AdminPaymentsController(
        AppDbContext context,
        PaymentService paymentService)
    {
        _context = context;
        _paymentService = paymentService;
    }

    /*
  =====================================
  DASHBOARD
  =====================================
  */

    public async Task<IActionResult> Index()
    {
        ViewBag.TotalOrders =
            await _context.TopupOrders
            .CountAsync();

        ViewBag.TotalRevenue =
            await _context.TopupOrders
            .Where(x =>
                x.Status ==
                PaymentStatus.Credited)
            .SumAsync(x =>
                (decimal?)x.Amount) ?? 0;

        /*
        =====================================
        PENDING
        =====================================
        */

        ViewBag.PendingPayments =
            await _context.TopupOrders
            .CountAsync(x =>
                x.Status ==
                PaymentStatus.Pending);

        /*
        =====================================
        FAILED
        =====================================
        */

        ViewBag.FailedPayments =
            await _context.TopupOrders
            .CountAsync(x =>
                x.Status ==
                PaymentStatus.Failed);

        return View();
    }

    /*
    =====================================
    TOPUP ORDERS
    =====================================
    */

    public async Task<IActionResult> Orders(
        string? keyword,
        string? status)
    {
        var query =
            _context.TopupOrders
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query =
                query.Where(x =>
                    x.OrderCode.Contains(keyword)
                    ||
                    x.UserId.Contains(keyword));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query =
                query.Where(x =>
                    x.Status == status);
        }

        var orders =
      await query
      .Include(x => x.User)
      .OrderByDescending(x =>
          x.CreatedAt)
      .ToListAsync();

        return View(orders);
    }

    /*
    =====================================
    ORDER DETAIL
    =====================================
    */

    public async Task<IActionResult> Detail(
        Guid id)
    {
        var order =
    await _context.TopupOrders
    .Include(x => x.User)
    .FirstOrDefaultAsync(x =>
        x.Id == id);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
    }

    /*
    =====================================
    MANUAL CREDIT
    =====================================
    */

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManualCredit(
        string orderCode)
    {
        try
        {
            await _paymentService
                .CreditCoins(orderCode);

            TempData["Success"] =
                "Đã cộng xu thành công";
        }
        catch (Exception ex)
        {
            TempData["Error"] =
                ex.Message;
        }

        return RedirectToAction(nameof(Orders));
    }

    /*
    =====================================
    TRANSACTIONS
    =====================================
    */

    /*
  =====================================
  LỊCH SỬ GIAO DỊCH XU
  =====================================
  */

    /*
 =====================================
 LỊCH SỬ THANH TOÁN NẠP XU
 =====================================
 */

    /*
=====================================
LỊCH SỬ THANH TOÁN NẠP XU
=====================================
*/

    public async Task<IActionResult> Transactions(
        string? keyword,
        string? status)
    {
        var query =
            _context.PaymentTransactions
            .AsQueryable();

        /*
        =====================================
        TÌM KIẾM
        =====================================
        */

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query =
                query.Where(x =>

                    x.OrderCode.Contains(keyword)

                    ||

                    (
                        x.BankTransactionId != null
                        &&
                        x.BankTransactionId.Contains(keyword)
                    )

                    ||

                    (
                        x.BankCode != null
                        &&
                        x.BankCode.Contains(keyword)
                    )
                );
        }

        /*
        =====================================
        LỌC TRẠNG THÁI
        =====================================
        */

        if (!string.IsNullOrWhiteSpace(status))
        {
            query =
                query.Where(x =>
                    x.Status == status);
        }

        /*
        =====================================
        DATA
        =====================================
        */

        var transactions =
            await query
            .OrderByDescending(x =>
                x.CreatedAt)
            .Take(500)
            .ToListAsync();

        return View(transactions);
    }

}