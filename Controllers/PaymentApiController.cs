
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Services;

namespace ThuVienDienTuApi.Controllers;

[Route("api/payment")]
[ApiController]
[Authorize]
public class PaymentApiController : ControllerBase
{
    private readonly AppDbContext _context;

    private readonly PaymentService _paymentService;

    public PaymentApiController(
        AppDbContext context,
        PaymentService paymentService)
    {
        _context = context;
        _paymentService = paymentService;
    }

    /*
    =====================================
    DANH SÁCH GÓI NẠP
    =====================================
    */

    [HttpGet("packages")]
    public async Task<IActionResult> Packages()
    {
        var packages =
            await _context.PaymentPackages
            .AsNoTracking()
            .Where(x =>
                x.IsActive)
            .OrderBy(x =>
                x.Amount)
            .Select(x => new
            {
                x.Id,

                x.Name,

                x.Amount,

                x.CoinAmount,

                x.BonusCoin
            })
            .ToListAsync();

        return Ok(packages);
    }

    /*
    =====================================
    CẤU HÌNH THANH TOÁN
    =====================================
    */

    [HttpGet("settings")]
    public async Task<IActionResult> Settings()
    {
        var settings =
            await _context.PaymentSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                !x.IsDeleted);

        if (settings == null)
        {
            return NotFound(new
            {
                message =
                    "Chưa cấu hình thanh toán"
            });
        }

        return Ok(new
        {
            settings.BankName,

            settings.BankCode,

            settings.BankBin,

            settings.AccountNumber,

            settings.AccountName,

            settings.TransferNote,

            settings.IsEnabled
        });
    }

    /*
    =====================================
    TẠO ĐƠN NẠP
    =====================================
    */

    [HttpPost("create")]
    public async Task<IActionResult> CreateOrder(
     [FromBody] CreateTopupRequest request)
    {
        /*
        =====================================
        USER
        =====================================
        */

        var userId =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        /*
        =====================================
        PAYMENT SETTINGS
        =====================================
        */

        var settings =
            await _context.PaymentSettings
            .FirstOrDefaultAsync(x =>
                !x.IsDeleted);

        if (settings == null)
        {
            return BadRequest(new
            {
                message =
                    "Hệ thống chưa cấu hình thanh toán"
            });
        }

        if (!settings.IsEnabled)
        {
            return BadRequest(new
            {
                message =
                    "Hệ thống đang tạm dừng nạp xu"
            });
        }

        /*
        =====================================
        PAYMENT PACKAGE
        =====================================
        */

        var package =
            await _context.PaymentPackages
            .FirstOrDefaultAsync(x =>
                x.Id == request.PackageId
                &&
                x.IsActive);

        if (package == null)
        {
            return BadRequest(new
            {
                message =
                    "Gói nạp không hợp lệ"
            });
        }

        /*
        =====================================
        CANCEL OLD PENDING ORDERS
        =====================================
        */

        var pendingOrders =
            await _context.TopupOrders
            .Where(x =>
                x.UserId == userId
                &&
                x.Status == PaymentStatus.Pending)
            .ToListAsync();

        foreach (var pendingOrder in pendingOrders)
        {
            if (pendingOrder.ExpiredAt <= DateTime.UtcNow)
            {
                pendingOrder.Status =
                    PaymentStatus.Expired;
            }
            else
            {
                pendingOrder.Status =
                    PaymentStatus.Cancelled;
            }
        }

        if (pendingOrders.Count > 0)
        {
            await _context.SaveChangesAsync();
        }

        /*
        =====================================
        CREATE ORDER
        =====================================
        */

        var totalCoin =
            package.CoinAmount
            +
            package.BonusCoin;

        var order =
            await _paymentService
            .CreateTopupOrder(
                userId,
                package.Amount,
                totalCoin);

        /*
        =====================================
        RESPONSE
        =====================================
        */

        return Ok(new
        {
            orderId =
                order.Id,

            orderCode =
                order.OrderCode,

            amount =
                order.Amount,

            coinAmount =
                order.CoinAmount,

            qrContent =
                order.QrContent,

            expiredAt =
                order.ExpiredAt,

            status =
                order.Status,

            bankName =
                settings.BankName,

            bankCode =
                settings.BankCode,

            bankBin =
                settings.BankBin,

            accountNumber =
                settings.AccountNumber,

            accountName =
                settings.AccountName
        });
    }

    /*
    =====================================
    LỊCH SỬ NẠP XU
    =====================================
    */

    [HttpGet("my-orders")]
    public async Task<IActionResult> MyOrders()
    {
        var userId =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        /*
        =====================================
        AUTO EXPIRE OLD PENDING
        =====================================
        */

        var expiredOrders =
            await _context.TopupOrders
            .Where(x =>
                x.UserId == userId
                &&
                x.Status == PaymentStatus.Pending
                &&
                x.ExpiredAt <= DateTime.UtcNow)
            .ToListAsync();

        foreach (var order in expiredOrders)
        {
            order.Status =
                PaymentStatus.Expired;
        }

        if (expiredOrders.Count > 0)
        {
            await _context.SaveChangesAsync();
        }

        /*
        =====================================
        PAYMENT SETTINGS
        =====================================
        */

        var settings =
            await _context.PaymentSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(x =>
                !x.IsDeleted);

        /*
        =====================================
        ORDERS
        =====================================
        */

        var orders =
            await _context.TopupOrders
            .AsNoTracking()
            .Where(x =>
                x.UserId == userId)
            .OrderByDescending(x =>
                x.CreatedAt)
            .Select(x => new
            {
                x.Id,

                x.OrderCode,

                x.Amount,

                x.CoinAmount,

                x.Status,

                x.QrContent,

                x.CreatedAt,

                x.ExpiredAt,

                x.PaidAt,

                x.CreditedAt,

                bankName =
                    settings != null
                        ? settings.BankName
                        : null,

                bankCode =
                    settings != null
                        ? settings.BankCode
                        : null,

                bankBin =
                    settings != null
                        ? settings.BankBin
                        : null,

                accountNumber =
                    settings != null
                        ? settings.AccountNumber
                        : null,

                accountName =
                    settings != null
                        ? settings.AccountName
                        : null
            })
            .ToListAsync();

        return Ok(orders);
    }

    /*
    =====================================
    CHI TIẾT ĐƠN NẠP
    =====================================
    */

    [HttpGet("{orderCode}")]
    public async Task<IActionResult> GetOrder(
        string orderCode)
    {
        var userId =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var order =
            await _context.TopupOrders
            .FirstOrDefaultAsync(x =>
                x.OrderCode == orderCode
                &&
                x.UserId == userId);

        if (order == null)
        {
            return NotFound(new
            {
                message =
                    "Không tìm thấy đơn nạp"
            });
        }

        /*
        =====================================
        AUTO EXPIRE
        =====================================
        */

        if (
            order.Status == PaymentStatus.Pending
            &&
            order.ExpiredAt < DateTime.UtcNow
        )
        {
            order.Status =
                PaymentStatus.Expired;

            await _context.SaveChangesAsync();
        }

        return Ok(new
        {
            order.Id,

            order.OrderCode,

            order.Amount,

            order.CoinAmount,

            order.Status,

            order.QrContent,

            order.CreatedAt,

            order.ExpiredAt,

            order.PaidAt,

            order.CreditedAt
        });
    }

    /*
    =====================================
    KIỂM TRA THANH TOÁN
    =====================================
    */

    [HttpGet("check/{orderCode}")]
    public async Task<IActionResult> CheckPayment(
        string orderCode)
    {
        var userId =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var order =
            await _context.TopupOrders
            .FirstOrDefaultAsync(x =>
                x.OrderCode == orderCode
                &&
                x.UserId == userId);

        if (order == null)
        {
            return NotFound(new
            {
                message =
                    "Không tìm thấy đơn nạp"
            });
        }

        /*
        =====================================
        AUTO EXPIRE
        =====================================
        */

        if (
            order.Status == PaymentStatus.Pending
            &&
            order.ExpiredAt < DateTime.UtcNow
        )
        {
            order.Status =
                PaymentStatus.Expired;

            await _context.SaveChangesAsync();
        }

        return Ok(new
        {
            status =
          order.Status,

            paid =
          order.Status == PaymentStatus.Paid
          ||
          order.Status == PaymentStatus.Credited,

            credited =
          order.Status == PaymentStatus.Credited,

            expired =
          order.Status == PaymentStatus.Expired,

            cancelled =
          order.Status == PaymentStatus.Cancelled,

            paidAt =
          order.PaidAt,

            creditedAt =
          order.CreditedAt,

            expiredAt =
          order.ExpiredAt
        });
    }

    /*
    =====================================
    HỦY ĐƠN
    =====================================
    */

    [HttpPost("cancel/{orderCode}")]
    public async Task<IActionResult> CancelOrder(
        string orderCode)
    {
        var userId =
            User.FindFirstValue(
                ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var order =
            await _context.TopupOrders
            .FirstOrDefaultAsync(x =>
                x.OrderCode == orderCode
                &&
                x.UserId == userId);

        if (order == null)
        {
            return NotFound(new
            {
                message =
                    "Không tìm thấy đơn nạp"
            });
        }

        /*
        =====================================
        AUTO EXPIRE
        =====================================
        */

        if (
            order.Status == PaymentStatus.Pending
            &&
            order.ExpiredAt < DateTime.UtcNow
        )
        {
            order.Status =
                PaymentStatus.Expired;
        }

        /*
        =====================================
        ONLY PENDING
        =====================================
        */

        if (order.Status != PaymentStatus.Pending)
        {
            return BadRequest(new
            {
                message =
                    "Không thể hủy đơn này"
            });
        }

        order.Status =
            PaymentStatus.Cancelled;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message =
                "Đã hủy đơn nạp"
        });
    }
}

/*
=====================================
REQUEST DTO
=====================================
*/

public class CreateTopupRequest
{
    public Guid PackageId { get; set; }
}
