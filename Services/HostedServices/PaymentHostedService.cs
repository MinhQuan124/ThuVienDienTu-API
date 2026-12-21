using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Models.Payments;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Services.HostedServices;

public class PaymentHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<PaymentHostedService> _logger;

    public PaymentHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<PaymentHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "PaymentHostedService started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope =
                    _scopeFactory.CreateScope();

                var context =
                    scope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

                var paymentService =
                    scope.ServiceProvider
                    .GetRequiredService<PaymentService>();

                var sepayProvider =
                    scope.ServiceProvider
                    .GetRequiredService<ISePayProvider>();

                /*
                =====================================
                EXPIRE ORDERS
                =====================================
                */

                await paymentService.ExpireOrders();

                /*
                =====================================
                PAYMENT SETTINGS
                =====================================
                */

                var settings =
                    await context.PaymentSettings
                    .Where(x =>
                        !x.IsDeleted
                        &&
                        x.IsEnabled)
                    .OrderBy(x =>
                        x.Priority)
                    .FirstOrDefaultAsync(
                        stoppingToken);

                /*
                =====================================
                CHECK SEPAY
                =====================================
                */

                if (
                    settings != null
                    &&
                    settings.EnableBackgroundChecking
                )
                {
                    var pendingOrders =
                        await context.TopupOrders
                        .Where(x =>
                            x.Status ==
                            PaymentStatus.Pending)
                        .OrderBy(x =>
                            x.CreatedAt)
                        .Take(20)
                        .ToListAsync(
                            stoppingToken);

                    foreach (var order in pendingOrders)
                    {
                        try
                        {
                            /*
                            =====================================
                            FIND TRANSACTION
                            =====================================
                            */

                            var bankTransactionId =
                                await sepayProvider
                                    .FindBankTransactionIdByOrderCodeAsync(
                                        settings,
                                        order.OrderCode,
                                        stoppingToken);

                            if (
                                string.IsNullOrWhiteSpace(
                                    bankTransactionId)
                            )
                            {
                                continue;
                            }

                            /*
                            =====================================
                            EXISTS
                            =====================================
                            */

                            var existedTransaction =
                                await context
                                    .PaymentTransactions
                                    .AnyAsync(x =>
                                        x.BankTransactionId ==
                                        bankTransactionId,
                                        stoppingToken);

                            if (existedTransaction)
                            {
                                continue;
                            }

                            /*
                            =====================================
                            MARK PAID
                            =====================================
                            */

                            await paymentService
                                .MarkOrderAsPaid(
                                    order.OrderCode,
                                    bankTransactionId,
                                    "SePay");

                            /*
                            =====================================
                            CREATE TRANSACTION
                            =====================================
                            */

                            var paymentTransaction =
                                new PaymentTransaction
                                {
                                    Id = Guid.NewGuid(),

                                    OrderCode =
                                        order.OrderCode,

                                    Amount =
                                        order.Amount,

                                    BankTransactionId =
                                        bankTransactionId,

                                    ProviderName =
                                        "SePay",

                                    BankCode =
                                        settings.BankCode,

                                    Status =
                                        PaymentStatus.Paid,

                                    IsProcessed =
                                        false,

                                    CreatedAt =
                                        DateTime.UtcNow
                                };

                            context.PaymentTransactions
                                .Add(paymentTransaction);

                            await context.SaveChangesAsync(
                                stoppingToken);

                            /*
                            =====================================
                            CREATE QUEUE
                            =====================================
                            */

                            var queue =
                                new PaymentQueue
                                {
                                    Id = Guid.NewGuid(),

                                    PaymentTransactionId =
                                        paymentTransaction.Id,

                                    OrderCode =
                                        order.OrderCode,

                                    Status =
                                        PaymentQueueStatus.Ready,

                                    IsLocked =
                                        false,

                                    CreatedAt =
                                        DateTime.UtcNow
                                };

                            context.PaymentQueues
                                .Add(queue);

                            await context.SaveChangesAsync(
                                stoppingToken);

                            _logger.LogInformation(
                                "Payment detected: {OrderCode}",
                                order.OrderCode);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(
                                ex,
                                "Check payment failed: {OrderCode}",
                                order.OrderCode);
                        }
                    }
                }

                /*
                =====================================
                PROCESS PAYMENT QUEUE
                =====================================
                */

                var queues =
                    await context.PaymentQueues
                    .Include(x => x.PaymentTransaction)
                    .Where(x =>
                        x.Status ==
                        PaymentQueueStatus.Ready
                        &&
                        !x.IsLocked)
                    .OrderBy(x =>
                        x.CreatedAt)
                    .Take(20)
                    .ToListAsync(stoppingToken);

                foreach (var queue in queues)
                {
                    try
                    {
                        /*
                        =====================================
                        LOCK
                        =====================================
                        */

                        queue.IsLocked = true;

                        queue.LockedAt =
                            DateTime.UtcNow;

                        queue.Status =
                            PaymentQueueStatus.Processing;

                        await context.SaveChangesAsync(
                            stoppingToken);

                        /*
                        =====================================
                        CREDIT COINS
                        =====================================
                        */

                        await paymentService.CreditCoins(
                            queue.OrderCode);

                        /*
                        =====================================
                        DONE
                        =====================================
                        */

                        queue.Status =
                            PaymentQueueStatus.Done;

                        queue.ProcessedAt =
                            DateTime.UtcNow;

                        queue.IsLocked =
                            false;

                        if (queue.PaymentTransaction != null)
                        {
                            queue.PaymentTransaction
                                .IsProcessed = true;

                            queue.PaymentTransaction
                                .ProcessedAt =
                                DateTime.UtcNow;
                        }

                        await context.SaveChangesAsync(
                            stoppingToken);

                        _logger.LogInformation(
                            "Payment credited: {OrderCode}",
                            queue.OrderCode);
                    }
                    catch (Exception ex)
                    {
                        /*
                        =====================================
                        RETRY
                        =====================================
                        */

                        queue.RetryCount += 1;

                        queue.LastError =
                            ex.Message;

                        queue.IsLocked = false;

                        queue.Status =
                            queue.RetryCount >= 5
                                ? PaymentQueueStatus.Failed
                                : PaymentQueueStatus.Ready;

                        await context.SaveChangesAsync(
                            stoppingToken);

                        _logger.LogError(
                            ex,
                            "Payment process failed: {OrderCode}",
                            queue.OrderCode);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "PaymentHostedService loop error");
            }

            /*
            =====================================
            DELAY
            =====================================
            */

            await Task.Delay(
                TimeSpan.FromSeconds(30),
                stoppingToken);
        }
    }
}