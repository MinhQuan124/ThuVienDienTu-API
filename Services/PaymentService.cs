using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Models.Payments;

namespace ThuVienDienTuApi.Services;

public class PaymentService
{
    private readonly AppDbContext _context;

    private readonly WalletService _walletService;

    public PaymentService(
        AppDbContext context,
        WalletService walletService)
    {
        _context = context;
        _walletService = walletService;
    }

    /*
    =====================================
    CREATE TOPUP ORDER
    =====================================
    */
    public async Task<TopupOrder> CreateTopupOrder(
      string userId,
      int amount,
      int coinAmount)
    {
        /*
        =====================================
        VALIDATE
        =====================================
        */

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new Exception("Người dùng không hợp lệ");
        }

        if (amount <= 0)
        {
            throw new Exception("Số tiền nạp không hợp lệ");
        }

        if (coinAmount <= 0)
        {
            throw new Exception("Số xu không hợp lệ");
        }

        /*
        =====================================
        PAYMENT SETTINGS
        =====================================
        */

        var settings =
            await _context.PaymentSettings
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.Priority)
            .FirstOrDefaultAsync();

        if (settings == null)
        {
            throw new Exception(
                "Hệ thống chưa cấu hình tài khoản nhận thanh toán");
        }

        if (!settings.IsEnabled)
        {
            throw new Exception(
                "Chức năng nạp xu hiện đang tạm dừng");
        }

        /*
        =====================================
        CREATE ORDER
        =====================================
        */

        var order =
            new TopupOrder
            {
                UserId = userId,

                Amount = amount,

                CoinAmount = coinAmount,

                OrderCode = GenerateOrderCode(),

                Status = PaymentStatus.Pending,

                ProviderName =
                    settings.ProviderName,

                BankCode =
                    settings.BankCode,

                ExpiredAt =
                    DateTime.UtcNow.AddMinutes(15)
            };

        /*
        =====================================
        QR CONTENT
        =====================================
        */

        order.QrContent =
            GenerateQrContent(
                settings,
                order.OrderCode,
                amount);

        _context.TopupOrders.Add(order);

        await _context.SaveChangesAsync();

        return order;
    }

    /*
    =====================================
    GENERATE ORDER CODE
    =====================================
    */
    public string GenerateOrderCode()
    {
        return
            $"NAPXU{DateTime.UtcNow:yyMMddHHmmss}{Random.Shared.Next(100, 999)}";
    }

    /*
    =====================================
    GENERATE QR CONTENT
    =====================================
    */
    public string GenerateQrContent(
     PaymentSettings settings,
     string orderCode,
     int amount)
    {
        if (string.IsNullOrWhiteSpace(
            settings.TransferNote))
        {
            return $"NAPXU {orderCode}";
        }

        return settings.TransferNote
            .Replace(
                "{ORDER_CODE}",
                orderCode);
    }

    /*
    =====================================
    MARK ORDER AS PAID
    =====================================
    */
    public async Task MarkOrderAsPaid(
        string orderCode,
        string bankTransactionId,
        string providerName)
    {
        var order =
            await _context.TopupOrders
            .FirstOrDefaultAsync(x =>
                x.OrderCode == orderCode);

        if (order == null)
        {
            throw new Exception(
                "Order không tồn tại");
        }

        /*
        =====================================
        EXPIRED
        =====================================
        */

        if (order.IsExpired)
        {
            order.Status =
                PaymentStatus.Expired;

            await _context.SaveChangesAsync();

            return;
        }

        /*
        =====================================
        ALREADY PROCESSED
        =====================================
        */

        if (order.Status != PaymentStatus.Pending)
        {
            return;
        }

        /*
        =====================================
        MARK AS PAID
        =====================================
        */

        order.Status =
            PaymentStatus.Paid;

        order.BankTransactionId =
            bankTransactionId;

        order.ProviderName =
            providerName;

        order.PaidAt =
            DateTime.UtcNow;

        await _context.SaveChangesAsync();
    }
    /*
    =====================================
    CREDIT COINS
    =====================================
    */
    public async Task CreditCoins(
        string orderCode)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            var order =
                await _context.TopupOrders
                .FirstOrDefaultAsync(x =>
                    x.OrderCode == orderCode);

            if (order == null)
            {
                throw new Exception("Order không tồn tại");
            }

            /*
            =====================================
            ALREADY CREDITED
            =====================================
            */

            if (order.Status == PaymentStatus.Credited)
            {
                return;
            }

            /*
            =====================================
            DOUBLE CREDIT PROTECTION
            =====================================
            */

            var existedTransaction =
                await _context.WalletTransactions
                .AnyAsync(x =>
                    x.ReferenceId ==
                    order.OrderCode);

            if (existedTransaction)
            {
                order.Status =
                    PaymentStatus.Credited;

                order.CreditedAt =
                    DateTime.UtcNow;

                await _context.SaveChangesAsync();

                return;
            }

            /*
            =====================================
            NOT PAID
            =====================================
            */

            if (order.Status != PaymentStatus.Paid)
            {
                throw new Exception("Order chưa thanh toán");
            }

            /*
            =====================================
            CREDIT WALLET
            =====================================
            */

            await _walletService.AddTransaction(
                order.UserId,
                order.CoinAmount,
                "topup",
                $"Nạp {order.CoinAmount} xu",
                order.OrderCode,
                "topup"
            );

            /*
            =====================================
            UPDATE ORDER
            =====================================
            */

            order.Status =
                PaymentStatus.Credited;

            order.CreditedAt =
                DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    /*
    =====================================
    EXPIRE OLD ORDERS
    =====================================
    */
    public async Task ExpireOrders()
    {
        var now =
            DateTime.UtcNow;

        var expiredOrders =
            await _context.TopupOrders
            .Where(x =>
                x.Status == PaymentStatus.Pending
                &&
                x.ExpiredAt < now)
            .ToListAsync();

        if (expiredOrders.Count == 0)
        {
            return;
        }

        foreach (var order in expiredOrders)
        {
            order.Status =
                PaymentStatus.Expired;
        }

        await _context.SaveChangesAsync();
    }
}