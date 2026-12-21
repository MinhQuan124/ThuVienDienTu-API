using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.Membership;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Services;

namespace ThuVienDienTuApi.Controllers
{
    [Route("api/membership")]
    [ApiController]
    public class MembershipApiController : ControllerBase
    {
        private readonly AppDbContext _context;

        private readonly IMembershipService _membershipService;

        private readonly INotificationService _notificationService;

        private readonly WalletService _walletService;

        public MembershipApiController(
            AppDbContext context,
            IMembershipService membershipService,
            INotificationService notificationService,
            WalletService walletService)
        {
            _context = context;
            _membershipService = membershipService;
            _notificationService = notificationService;
            _walletService = walletService;
        }

        /*
        =====================================
        PUBLIC PLANS
        =====================================
        */

        [HttpGet("plans")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPlans()
        {
            var plans =
                await _context.MembershipPlans
                .Where(x => x.IsActive)
                .OrderBy(x => x.SortOrder)
                .Select(x => new MembershipPlanDto
                {
                    Id = x.Id,

                    Name = x.Name,

                    PlanCode = x.PlanCode,

                    Type = x.Type,

                    Price = x.Price,

                    Description = x.Description,

                    BadgeColor = x.BadgeColor,

                    Icon = x.Icon,

                    SortOrder = x.SortOrder,


                    /*
                    ========= READING =========
                    */

                    MaxConcurrentReading =
                        x.MaxConcurrentReading,

                    AllowVipBooks =
                        x.AllowVipBooks,


                    /*
                    ========= BORROW =========
                    */

                    AllowPhysicalBooks =
                        x.AllowPhysicalBooks,

                    MaxPhysicalBooks =
                        x.MaxPhysicalBooks,

                    MaxBorrowDays =
                        x.MaxBorrowDays,

                    MaxReservations =
                        x.MaxReservations,


                    /*
                    ========= SOCIAL =========
                    */

                    MaxFriends =
                        x.MaxFriends,

                    MaxTopicsPerWeek =
                        x.MaxTopicsPerWeek,

                    AllowGroupChat =
                        x.AllowGroupChat,


                    /*
                    ========= COIN =========
                    */

                    MonthlyCoins =
                        x.MonthlyCoins,


                    /*
                    ========= LEGACY =========
                    */

                    MaxBooksPerMonth =
                        x.MaxBooksPerMonth,
                    DurationDays = x.DurationDays
                })
                .ToListAsync();

            return Ok(plans);
        }

        /*
        =====================================
        MY PLAN
        =====================================
        */
        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> MyPlan()
        {
            var userId =
                User.FindFirstValue(
                    ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var now = DateTime.UtcNow;

            // 🔥 LẤY SỐ DƯ
            var balance = await _walletService.GetBalance(userId);

            var active =
                await _context.UserMemberships
                .Include(x => x.Plan)
                .Where(x =>
                    x.UserId == userId &&
                    x.IsActive)
                .OrderByDescending(x =>
                    x.ExpireDate)
                .FirstOrDefaultAsync();

            var scheduled =
                await _context.UserMemberships
                .Include(x => x.Plan)
                .Where(x =>
                    x.UserId == userId &&
                    !x.IsActive &&
                    x.StartDate > now)
                .OrderBy(x =>
                    x.StartDate)
                .FirstOrDefaultAsync();

            /*
            ======================
            FREE PLAN
            ======================
            */

            if (active == null)
            {
                var free =
                    await _context.MembershipPlans
                    .FirstAsync(x =>
                        x.PlanCode == "free");

                return Ok(new
                {
                    planCode = "free",
                    planName = free.Name,
                    badgeColor = free.BadgeColor,

                    price = 0, // 🔥 FIX QUAN TRỌNG

                    coins = balance,

                    startDate = (DateTime?)null,
                    expireDate = (DateTime?)null,
                    autoRenew = false,

                    maxConcurrentReading = 1,
                    maxBooksPerMonth = 1,

                    maxPhysicalBooks = 0,
                    maxBorrowDays = 0,
                    maxReservations = 0,

                    maxFriends = 10,
                    maxTopicsPerWeek = 3,

                    monthlyCoins = 0,

                    remainingReadingSlots = 1,
                    remainingPhysicalSlots = 0,
                    remainingReservations = 0,

                    nextPlanCode = scheduled?.Plan.PlanCode,
                    nextPlanName = scheduled?.Plan.Name,
                    nextPlanStart = scheduled?.StartDate
                });
            }

            var plan = active.Plan;

            var remainingReading =
                await _membershipService
                .GetRemainingReadingSlots(userId);

            var remainingPhysical =
                await _membershipService
                .GetRemainingPhysicalSlots(userId);

            var remainingReservations =
                await _membershipService
                .GetRemainingReservations(userId);

            /*
            ======================
            RESPONSE
            ======================
            */

            return Ok(new
            {
                planCode = plan.PlanCode,
                planName = plan.Name,
                badgeColor = plan.BadgeColor,

                price = plan.Price, // 🔥 FIX QUAN TRỌNG NHẤT

                coins = balance,

                startDate = active.StartDate,
                expireDate = active.ExpireDate,
                autoRenew = active.AutoRenew,

                maxConcurrentReading = plan.MaxConcurrentReading,
                maxBooksPerMonth = plan.MaxBooksPerMonth,

                maxPhysicalBooks = plan.MaxPhysicalBooks,
                maxBorrowDays = plan.MaxBorrowDays,
                maxReservations = plan.MaxReservations,

                maxFriends = plan.MaxFriends,
                maxTopicsPerWeek = plan.MaxTopicsPerWeek,

                monthlyCoins = plan.MonthlyCoins,

                remainingReadingSlots = remainingReading,
                remainingPhysicalSlots = remainingPhysical,
                remainingReservations = remainingReservations,

                nextPlanCode = scheduled?.Plan.PlanCode,
                nextPlanName = scheduled?.Plan.Name,
                nextPlanStart = scheduled?.StartDate
            });
        }

        /*
        =====================================
        SUBSCRIBE
        =====================================
        */
        [Authorize]
        [HttpPost("subscribe")]
        public async Task<IActionResult> Subscribe(SubscribeMembershipDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var plan = await _context.MembershipPlans
                    .FirstOrDefaultAsync(x => x.Id == dto.PlanId && x.IsActive);

                if (plan == null)
                    return BadRequest("Gói không tồn tại");

                if (plan.Type == "Organization")
                    return BadRequest("Gói tổ chức do admin cấp");

                var now = DateTime.UtcNow;

                var current = await _context.UserMemberships
                    .Include(x => x.Plan)
                    .FirstOrDefaultAsync(x => x.UserId == userId && x.IsActive);

                var duration = plan.DurationDays > 0 ? plan.DurationDays : 36500;
                var maxExpire = now.AddYears(2);

                var balance = await _walletService.GetBalance(userId);

                if (balance < plan.Price)
                    return BadRequest("Không đủ xu");

                var refKey = $"membership_{userId}_{plan.Id}_{DateTime.UtcNow:yyyyMMddHHmmss}";

                /*
                ======================
                NO PLAN → MUA MỚI
                ======================
                */
                if (current == null)
                {
                    await _walletService.AddTransaction(
                        userId,
                        -plan.Price,
                        "membership_purchase",
                        $"Mua gói {plan.Name}",
                        refKey,
                        "membership"
                    );

                    var expire = now.AddDays(duration);
                    if (expire > maxExpire) expire = maxExpire;

                    var membership = new UserMembership
                    {
                        UserId = userId,
                        PlanId = plan.Id,
                        StartDate = now,
                        ExpireDate = expire,
                        AutoRenew = dto.AutoRenew,
                        IsActive = true,
                        LastQuotaResetAt = now,
                        CurrentCycleStart = now
                    };

                    _context.UserMemberships.Add(membership);

                    await _context.SaveChangesAsync();
                    _membershipService.ClearMembershipCache(userId);

                    await transaction.CommitAsync();

                    return Ok(new
                    {
                        message = "Mua gói thành công",
                        expireDate = membership.ExpireDate
                    });
                }

                /*
                ======================
                SAME PLAN → RENEW
                ======================
                */
                if (current.Plan.Id == plan.Id)
                {
                    await _walletService.AddTransaction(
                        userId,
                        -plan.Price,
                        "membership_renew",
                        $"Gia hạn gói {plan.Name}",
                        refKey,
                        "membership"
                    );

                    var newExpire = current.ExpireDate > now
                        ? current.ExpireDate.AddDays(duration)
                        : now.AddDays(duration);

                    current.ExpireDate = newExpire > maxExpire
                        ? maxExpire
                        : newExpire;

                    await _context.SaveChangesAsync();
                    _membershipService.ClearMembershipCache(userId);

                    await transaction.CommitAsync();

                    return Ok(new
                    {
                        message = "Gia hạn thành công",
                        expireDate = current.ExpireDate
                    });
                }

                /*
                ======================
                RANK
                ======================
                */
                var currentRank = current.Plan.Rank;
                var newRank = plan.Rank;

                /*
                ======================
                UPGRADE / SAME → APPLY NOW
                ======================
                */
                if (newRank >= currentRank)
                {
                    await _walletService.AddTransaction(
                        userId,
                        -plan.Price,
                        newRank > currentRank ? "membership_upgrade" : "membership_switch",
                        newRank > currentRank
                            ? $"Nâng cấp lên {plan.Name}"
                            : $"Chuyển sang gói {plan.Name}",
                        refKey,
                        "membership"
                    );

                    var remainingDays = (current.ExpireDate - now).TotalDays;
                    if (remainingDays < 0) remainingDays = 0;

                    var oldPricePerDay =
                        current.Plan.Price / (double)Math.Max(1, current.Plan.DurationDays);

                    var remainingValue = remainingDays * oldPricePerDay;

                    var newPricePerDay =
                        plan.Price / (double)Math.Max(1, plan.DurationDays);

                    var convertedDays = remainingValue / newPricePerDay;

                    var totalDays = duration + convertedDays;

                    var expire = now.AddDays(totalDays);
                    if (expire > maxExpire) expire = maxExpire;

                    current.IsActive = false;

                    var membership = new UserMembership
                    {
                        UserId = userId,
                        PlanId = plan.Id,
                        StartDate = now,
                        ExpireDate = expire,
                        AutoRenew = dto.AutoRenew,
                        IsActive = true,
                        LastQuotaResetAt = now,
                        CurrentCycleStart = now
                    };

                    _context.UserMemberships.Add(membership);

                    await _context.SaveChangesAsync();
                    _membershipService.ClearMembershipCache(userId);

                    await transaction.CommitAsync();

                    return Ok(new
                    {
                        message = newRank > currentRank
                            ? "Nâng cấp thành công"
                            : "Chuyển gói thành công",
                        expireDate = membership.ExpireDate
                    });
                }

                /*
                ======================
                DOWNGRADE → SCHEDULE (FIX SPAM)
                ======================
                */
                current.AutoRenew = false;

                // 🔥 FIX: XÓA scheduled cũ
                var existingScheduled = await _context.UserMemberships
                    .Where(x =>
                        x.UserId == userId &&
                        !x.IsActive &&
                        x.StartDate > now)
                    .ToListAsync();

                if (existingScheduled.Any())
                {
                    _context.UserMemberships.RemoveRange(existingScheduled);
                }

                await _walletService.AddTransaction(
                    userId,
                    -plan.Price,
                    "membership_schedule",
                    $"Đặt lịch chuyển sang {plan.Name}",
                    refKey,
                    "membership"
                );

                var nextExpire = current.ExpireDate.AddDays(duration);
                if (nextExpire > maxExpire) nextExpire = maxExpire;

                var nextMembership = new UserMembership
                {
                    UserId = userId,
                    PlanId = plan.Id,
                    StartDate = current.ExpireDate,
                    ExpireDate = nextExpire,
                    AutoRenew = dto.AutoRenew,
                    IsActive = false,
                    LastQuotaResetAt = current.ExpireDate,
                    CurrentCycleStart = current.ExpireDate
                };

                _context.UserMemberships.Add(nextMembership);

                await _context.SaveChangesAsync();
                _membershipService.ClearMembershipCache(userId);

                await transaction.CommitAsync();

                return Ok(new
                {
                    message = "Đã lên lịch đổi gói",
                    startDate = nextMembership.StartDate
                });
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
        /*
        =====================================
        CANCEL AUTO RENEW
        =====================================
        */

        [Authorize]
        [HttpPost("cancel")]
        public async Task<IActionResult> Cancel()
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var membership =
                await _context.UserMemberships
                .Include(x => x.Plan)
                .FirstOrDefaultAsync(x =>
                    x.UserId == userId &&
                    x.IsActive);

            if (membership == null)
                return BadRequest("Không có gói đang dùng");

            membership.AutoRenew = false;

            await _notificationService.CreateAsync(
                userId,
                "membership_auto_renew_cancelled",
                "Đã tắt tự động gia hạn",
                $"Gói {membership.Plan.Name} sẽ kết thúc vào {membership.ExpireDate:dd/MM/yyyy}.",
                membership.PlanId,
                "/goi-thanh-vien"
            );

            // 🔥 SAVE DUY NHẤT 1 LẦN
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message =
                    $"Gói {membership.Plan.Name} sẽ kết thúc vào {membership.ExpireDate:dd/MM/yyyy}",
                expireDate = membership.ExpireDate
            });
        }

        [Authorize]
        [HttpPost("cancel-scheduled")]
        public async Task<IActionResult> CancelScheduled()
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var scheduled =
                await _context.UserMemberships
                .Include(x => x.Plan)
                .FirstOrDefaultAsync(x =>
                    x.UserId == userId &&
                    !x.IsActive &&
                    x.StartDate > DateTime.UtcNow);

            if (scheduled == null)
                return BadRequest("Không có thay đổi nào được đặt trước");

            _context.UserMemberships.Remove(scheduled);

            await _notificationService.CreateAsync(
                userId,
                "membership_schedule_cancelled",
                "Đã hủy thay đổi gói",
                $"Đã hủy chuyển sang gói {scheduled.Plan.Name}.",
                scheduled.PlanId,
                "/goi-thanh-vien"
            );

            // 🔥 SAVE DUY NHẤT 1 LẦN
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message =
                    $"Đã hủy thay đổi sang gói {scheduled.Plan.Name}"
            });
        }
    }
}