using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Controllers.Admin;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Enums;

namespace ThuVienDienTuApi.Controllers.Admin.Payment;

[Authorize(Roles = "Admin")]
public class AdminPaymentQueuesController
    : AdminBaseController
{
    private readonly AppDbContext _context;
    private readonly ILogger<AdminPaymentQueuesController> _logger;

    public AdminPaymentQueuesController(
        AppDbContext context,
        ILogger<AdminPaymentQueuesController> logger)
    {
        _context = context;
        _logger = logger;
    }

    /*
 =====================================
 PAYMENT QUEUES
 =====================================
 */

    public async Task<IActionResult> Index()
    {
        var queues =
            await _context.TopupOrders
                .AsNoTracking()
                .Include(x => x.User)
                .Where(x =>
                    x.Status == PaymentStatus.Pending
                    ||
                    x.Status == PaymentStatus.Paid)
                .OrderBy(x =>
                    x.Status == PaymentStatus.Pending
                        ? 0
                        : 1)
                .ThenByDescending(x =>
                    x.CreatedAt)
                .Take(500)
                .ToListAsync();

        return View(queues);
    }

    /*
    =====================================
    RETRY
    =====================================
    */

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Retry(
        Guid id)
    {
        var queue =
            await _context.PaymentQueues
                .FirstOrDefaultAsync(x =>
                    x.Id == id);

        if (queue == null)
        {
            TempData["Error"] =
                "Không tìm thấy giao dịch.";

            return RedirectToAction(nameof(Index));
        }

        /*
        =====================================
        CHỈ RETRY QUEUE BỊ LỖI
        =====================================
        */

        if (queue.Status != PaymentQueueStatus.Failed)
        {
            TempData["Warning"] =
                "Chỉ có thể xử lý lại giao dịch đang ở trạng thái lỗi.";

            return RedirectToAction(nameof(Index));
        }

        /*
        =====================================
        RESET QUEUE
        =====================================
        */

        queue.Status =
            PaymentQueueStatus.Ready;

        queue.IsLocked = false;

        queue.LockedAt = null;

        queue.ProcessedAt = null;

        queue.LastError = null;

        queue.RetryCount++;

        await _context.SaveChangesAsync();

        _logger.LogInformation(
            "Admin retried queue {QueueId} - OrderCode {OrderCode}",
            queue.Id,
            queue.OrderCode);

        TempData["Success"] =
            $"Đã đưa đơn [{queue.OrderCode}] trở lại hàng đợi xử lý.";

        return RedirectToAction(nameof(Index));
    }
}