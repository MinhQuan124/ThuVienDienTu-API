
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Models.Transactions;

namespace ThuVienDienTuApi.Controllers.Admin;

[Authorize(Roles = "Admin")]
public class TransactionsController : StaffBaseController
{
    private readonly AppDbContext _context;

    public TransactionsController(AppDbContext context)
    {
        _context = context;
    }

    /*
    =========================================
    LIST
    =========================================
    */
    public async Task<IActionResult> Index(
        string? keyword,
        string? type,
        string? fromDate,
        string? toDate,
        int page = 1,
        int pageSize = 20)
    {
        /*
        =========================================
        PAGING VALIDATION
        =========================================
        */
        page = page < 1 ? 1 : page;

        pageSize = pageSize switch
        {
            < 1 => 20,
            > 100 => 100,
            _ => pageSize
        };

        /*
        =========================================
        QUERY
        =========================================
        */
        var query = _context.WalletTransactions
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.User)
            .AsQueryable();

        /*
        =========================================
        FILTER KEYWORD
        =========================================
        */
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            keyword = keyword.Trim();

            query = query.Where(x =>
                x.User != null &&
                (
                    x.User.FullName.Contains(keyword) ||
                    x.User.Email.Contains(keyword)
                ));
        }

        /*
        =========================================
        FILTER TYPE
        =========================================
        */
        if (!string.IsNullOrWhiteSpace(type))
        {
            query = query.Where(x =>
                x.Type == type);
        }

        /*
        =========================================
        FILTER FROM DATE
        =========================================
        */
        if (DateTime.TryParse(fromDate, out var from))
        {
            from = from.Date;

            query = query.Where(x =>
                x.CreatedAt >= from);
        }

        /*
        =========================================
        FILTER TO DATE
        =========================================
        */
        if (DateTime.TryParse(toDate, out var to))
        {
            to = to.Date
                .AddDays(1)
                .AddTicks(-1);

            query = query.Where(x =>
                x.CreatedAt <= to);
        }

        /*
        =========================================
        TOTAL
        =========================================
        */
        var total = await query.CountAsync();

        /*
        =========================================
        DATA
        =========================================
        */
        var rawData = await query
            .OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        /*
        =========================================
        MAP VIEW MODEL
        =========================================
        */
        var data = rawData.Select(x =>
            new TransactionViewModel
            {
                Id = x.Id,

                UserName =
                    x.User?.FullName ?? "Unknown",

                Email =
                    x.User?.Email ?? "-",

                Amount = x.Amount,

                BalanceAfter = x.BalanceAfter,

                Type = x.Type,

                TypeLabel =
                    GetTypeLabel(x.Type),

                Description =
                    x.Description ?? string.Empty,

                CreatedAt = x.CreatedAt
            })
            .ToList();

        /*
        =========================================
        VIEWBAG
        =========================================
        */
        ViewBag.Total = total;
        ViewBag.Page = page;
        ViewBag.PageSize = pageSize;

        ViewBag.Keyword = keyword;
        ViewBag.Type = type;
        ViewBag.FromDate = fromDate;
        ViewBag.ToDate = toDate;

        return View(data);
    }

    /*
    =========================================
    DETAIL
    =========================================
    */

public async Task<IActionResult> Detail(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        /*
        =========================================
        TRANSACTION
        =========================================
        */
        var transaction =
            await _context.WalletTransactions
            .AsNoTracking()
            .Include(x => x.User)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (transaction == null)
        {
            return NotFound();
        }

        /*
        =========================================
        CREATE VIEW MODEL
        =========================================
        */
        var model =
            new TransactionDetailViewModel
            {
                /*
                =========================================
                TRANSACTION
                =========================================
                */
                Id = transaction.Id,

                Type = transaction.Type,

                TypeLabel =
                    GetTypeLabel(transaction.Type),

                Amount = transaction.Amount,

                BalanceAfter = transaction.BalanceAfter,

                Description =
                    transaction.Description ?? string.Empty,

                CreatedAt = transaction.CreatedAt,

                /*
                =========================================
                USER
                =========================================
                */
                UserId = transaction.UserId,

                UserName =
                    transaction.User?.FullName ?? "-",

                Email =
                    transaction.User?.Email ?? "-",

                /*
                =========================================
                REFERENCE
                =========================================
                */
                ReferenceId =
                    transaction.ReferenceId,

                ReferenceType =
                    transaction.ReferenceType
            };

        /*
        =========================================
        RENTAL
        =========================================
        */
        if (
            string.Equals(
                transaction.ReferenceType,
                "rental",
                StringComparison.OrdinalIgnoreCase)
            &&
            !string.IsNullOrWhiteSpace(
                transaction.ReferenceId))
        {
            var rental =
                await _context.BookRentals
                .AsNoTracking()
                .Include(x => x.Book)
                .FirstOrDefaultAsync(x =>
                    x.Id == transaction.ReferenceId);

            if (rental != null)
            {
                model.BookTitle =
                    rental.Book?.Title;

                model.RentalStartDate =
                    rental.StartDate;

                model.RentalExpireDate =
                    rental.ExpireDate;

                model.RentalIsActive =
                    rental.IsActive;

                model.RentalCoinsPaid =
                    rental.CoinsPaid;
            }
        }

        /*
        =========================================
        MEMBERSHIP
        =========================================
        */
        if (
            string.Equals(
                transaction.ReferenceType,
                "membership",
                StringComparison.OrdinalIgnoreCase)
            &&
            !string.IsNullOrWhiteSpace(
                transaction.ReferenceId))
        {
            var membership =
                await _context.UserMemberships
                .AsNoTracking()
                .Include(x => x.Plan)
                .FirstOrDefaultAsync(x =>
                    x.Id == transaction.ReferenceId);

            if (membership != null)
            {
                model.MembershipPlanName =
                    membership.Plan?.Name;

                model.MembershipStartDate =
                    membership.StartDate;

                model.MembershipExpireDate =
                    membership.ExpireDate;

                model.MembershipIsActive =
                    membership.IsActive;
            }
        }

        return View(model);
    }



    /*
    =========================================
    TYPE LABEL
    =========================================
    */
    private static string GetTypeLabel(string? type)
    {
        return type switch
        {
            /*
            =========================================
            RENTAL
            =========================================
            */
            TransactionTypes.RentBook
                => "Thuê sách",

            TransactionTypes.ExtendRental
                => "Gia hạn thuê",

            /*
            =========================================
            MEMBERSHIP
            =========================================
            */
            TransactionTypes.MembershipPurchase
                => "Mua gói",

            TransactionTypes.MembershipUpgrade
                => "Nâng cấp gói",

TransactionTypes.MembershipSchedule
    => "Đặt lịch gói",


            /*
            =========================================
            WALLET
            =========================================
            */
            TransactionTypes.RegisterBonus
                => "Thưởng đăng ký",

            TransactionTypes.Topup
                => "Nạp xu",

            TransactionTypes.Refund
                => "Hoàn xu",

            /*
            =========================================
            PENALTY
            =========================================
            */
            TransactionTypes.LateFee
                => "Phạt trả trễ",

            /*
            =========================================
            ADMIN
            =========================================
            */
            TransactionTypes.AdminAdjust
                => "Điều chỉnh bởi Admin",

            /*
            =========================================
            DEFAULT
            =========================================
            */
            _ => "Khác"
        };
    }
    
}



/*
=========================================
VIEW MODEL
=========================================
*/
public class TransactionViewModel
{
    public string Id { get; set; } =
        string.Empty;

    public string UserName { get; set; } =
        string.Empty;

    public string Email { get; set; } =
        string.Empty;

    public int Amount { get; set; }

    public int BalanceAfter { get; set; }

    public string Type { get; set; } =
        string.Empty;

    public string TypeLabel { get; set; } =
        string.Empty;

    public string Description { get; set; } =
        string.Empty;

    public DateTime CreatedAt { get; set; }
}

