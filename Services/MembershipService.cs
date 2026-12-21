using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Models.Membership;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Services
{
    public class MembershipService : IMembershipService
    {
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;

        public MembershipService(
            AppDbContext context,
            IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        // =====================================================
        // GET ACTIVE PLAN (CACHED)
        // =====================================================

        public async Task<MembershipPlan?> GetActivePlan(string userId)
        {
            await EnsureQuotaReset(userId);

            var cacheKey = $"membership:{userId}";

            if (_cache.TryGetValue(cacheKey, out MembershipPlan? cached) && cached != null)
                return cached;

            var now = DateTime.UtcNow;

            var individual =
                await _context.UserMemberships
                .AsNoTracking()
                .Include(x => x.Plan)
                .Where(x =>
                    x.UserId == userId &&
                    x.IsActive &&
                    x.ExpireDate > now)
                .Select(x => x.Plan)
                .FirstOrDefaultAsync();

            var orgPlans =
                await _context.UserOrganizations
                .AsNoTracking()
                .Where(x => x.UserId == userId)
                .SelectMany(x =>
                    _context.MembershipPlans
                    .Where(p =>
                        p.OrganizationId == x.OrganizationId &&
                        p.IsActive))
                .ToListAsync();

            var merged = MergePlans(individual, orgPlans);

            // 🔥 giảm cache TTL
            _cache.Set(cacheKey, merged, TimeSpan.FromSeconds(60));

            return merged;
        }
        // =====================================================
        // MERGE PLAN
        // =====================================================

        private MembershipPlan MergePlans(
     MembershipPlan? individual,
     List<MembershipPlan> orgPlans)
        {
            var plans = new List<MembershipPlan>();

            if (individual != null)
                plans.Add(individual);

            plans.AddRange(orgPlans);

            /*
            ======================
            FREE PLAN FALLBACK
            ======================
            */
            if (!plans.Any())
            {
                return new MembershipPlan
                {
                    Name = "Miễn phí",
                    PlanCode = "free",
                    Rank = 0, // 🔥 IMPORTANT

                    Icon = "book",
                    BadgeColor = "gray",

                    MaxConcurrentReading = 1,
                    AllowVipBooks = false,

                    AllowPhysicalBooks = false,
                    MaxPhysicalBooks = 0,
                    MaxBorrowDays = 0,
                    MaxReservations = 0,

                    MaxFriends = 10,
                    MaxBooksPerMonth = 0,
                    MaxTopicsPerWeek = 3,
                    AllowGroupChat = false,

                    MonthlyCoins = 0
                };
            }

            /*
            ======================
            PRIMARY PLAN (BY RANK)
            ======================
            */
            var primary =
                plans.OrderByDescending(x => x.Rank)
                     .FirstOrDefault() ?? new MembershipPlan();

            /*
            ======================
            MERGE LOGIC
            ======================
            */
            return new MembershipPlan
            {
                Name = primary.Name,
                PlanCode = primary.PlanCode ?? "free",
                Icon = primary.Icon ?? "book",
                BadgeColor = primary.BadgeColor ?? "gray",

                MaxFriends = plans.Max(x => x.MaxFriends),
                MaxBooksPerMonth = plans.Max(x => x.MaxBooksPerMonth),
                MaxConcurrentReading = plans.Max(x => x.MaxConcurrentReading),
                MaxTopicsPerWeek = plans.Max(x => x.MaxTopicsPerWeek),

                AllowVipBooks = plans.Any(x => x.AllowVipBooks),
                AllowGroupChat = plans.Any(x => x.AllowGroupChat),

                MonthlyCoins = plans.Sum(x => x.MonthlyCoins),

                AllowPhysicalBooks = plans.Any(x => x.AllowPhysicalBooks),
                MaxPhysicalBooks = plans.Max(x => x.MaxPhysicalBooks),
                MaxBorrowDays = plans.Max(x => x.MaxBorrowDays),
                MaxReservations = plans.Max(x => x.MaxReservations)
            };
        }

        // =====================================================
        // HELPERS (NO CHANGE)
        // =====================================================

        public async Task<int> GetMaxFriends(string userId)
        {
            var plan = await GetActivePlan(userId);
            return plan?.MaxFriends ?? 10;
        }

        public async Task<bool> CanAddFriend(string userId)
        {
            var max = await GetMaxFriends(userId);

            var count =
                await _context.Friends
                .CountAsync(x =>
                    x.UserId1 == userId ||
                    x.UserId2 == userId);

            return count < max;
        }

        public async Task<int> GetMaxConcurrentReading(string userId)
        {
            var plan = await GetActivePlan(userId);
            return plan?.MaxConcurrentReading ?? 1;
        }

        public async Task<bool> CanReadMoreBooks(string userId)
        {
            var max = await GetMaxConcurrentReading(userId);

            var count =
                await _context.UserBookReads
                .CountAsync(x =>
                    x.UserId == userId &&
                    x.IsReading &&
                    x.EndedAt == null);

            return count < max;
        }

        public async Task<bool> CanReadVipBook(string userId)
        {
            var plan = await GetActivePlan(userId);
            return plan?.AllowVipBooks ?? false;
        }

        public async Task<int> GetMaxTopicsPerWeek(string userId)
        {
            var plan = await GetActivePlan(userId);
            return plan?.MaxTopicsPerWeek ?? 3;
        }

        public async Task<bool> CanCreateTopic(string userId)
        {
            var max = await GetMaxTopicsPerWeek(userId);

            var count =
                await _context.ForumTopics
                .CountAsync(x =>
                    x.UserId == userId &&
                    !x.IsDeleted &&
                    x.CreatedAt >
                    DateTime.UtcNow.AddDays(-7));

            return count < max;
        }

        public async Task<bool> CanUseGroupChat(string userId)
        {
            var plan = await GetActivePlan(userId);
            return plan?.AllowGroupChat ?? false;
        }

        public async Task<int> GetMonthlyCoinAmount(string userId)
        {
            var plan = await GetActivePlan(userId);
            return plan?.MonthlyCoins ?? 0;
        }

        public async Task<MembershipInfo> GetMembershipInfo(string userId)
        {
            var plan = await GetActivePlan(userId);

            if (plan == null)
                return MembershipInfo.Free();

            // 🔥 GỘP QUERY
            var stats = await _context.BookBorrows
                .Where(x => x.UserId == userId)
                .GroupBy(x => 1)
                .Select(g => new
                {
                    Reading = g.Count(x =>
                        x.Status == BorrowStatus.Borrowed &&
                        x.Format != BookFormat.Physical),

                    Physical = g.Count(x =>
                        x.Status == BorrowStatus.Borrowed &&
                        x.Format == BookFormat.Physical),

                    Reserved = g.Count(x =>
                        x.Status == BorrowStatus.Reserved)
                })
                .FirstOrDefaultAsync();

            var reading = stats?.Reading ?? 0;
            var physical = stats?.Physical ?? 0;
            var reserved = stats?.Reserved ?? 0;

            return new MembershipInfo
            {
                PlanName = plan.Name ?? "Miễn phí",
                PlanCode = plan.PlanCode ?? "free",
                BadgeColor = plan.BadgeColor ?? "gray",
                Icon = plan.Icon ?? "book",

                MaxConcurrentReading = plan.MaxConcurrentReading,
                MaxBooksPerMonth = plan.MaxBooksPerMonth,
                AllowVipBooks = plan.AllowVipBooks,

                AllowPhysicalBooks = plan.AllowPhysicalBooks,
                MaxPhysicalBooks = plan.MaxPhysicalBooks,
                MaxBorrowDays = plan.MaxBorrowDays,
                MaxReservations = plan.MaxReservations,

                MaxFriends = plan.MaxFriends,
                MaxTopicsPerWeek = plan.MaxTopicsPerWeek,
                AllowGroupChat = plan.AllowGroupChat,

                MonthlyCoins = plan.MonthlyCoins,

                RemainingReadingSlots =
                    Math.Max(0, plan.MaxConcurrentReading - reading),

                RemainingPhysicalSlots =
                    Math.Max(0, plan.MaxPhysicalBooks - physical),

                RemainingReservations =
                    Math.Max(0, plan.MaxReservations - reserved)
            };
        }
        // ================= BORROW =================

        public async Task<int> GetMaxBorrowDays(string userId)
        {
            var plan = await GetActivePlan(userId);
            return plan?.MaxBorrowDays ?? 7;
        }

        public async Task<int> GetMaxPhysicalBooks(string userId)
        {
            var plan = await GetActivePlan(userId);
            return plan?.MaxPhysicalBooks ?? 0;
        }

        public async Task<int> GetMaxReservations(string userId)
        {
            var plan = await GetActivePlan(userId);
            return plan?.MaxReservations ?? 0;
        }

        public async Task<bool> CanBorrowPhysicalBook(string userId)
        {
            await EnsureQuotaReset(userId);
            var plan = await GetActivePlan(userId);

            if (plan == null)
                return false;

            return plan.AllowPhysicalBooks;
        }

        public async Task<int> GetRemainingReadingSlots(string userId)
        {
            await EnsureQuotaReset(userId);
            var max =
                await GetMaxConcurrentReading(userId);

            var current =
                await _context.BookBorrows
                .CountAsync(x =>
                    x.UserId == userId &&
                    x.Status == BorrowStatus.Borrowed &&
                    x.Format != BookFormat.Physical);

            return Math.Max(0, max - current);
        }

        public async Task<int> GetRemainingPhysicalSlots(string userId)
        {
            await EnsureQuotaReset(userId);
            var max =
                await GetMaxPhysicalBooks(userId);

            var current =
                await _context.BookBorrows
                .CountAsync(x =>
                    x.UserId == userId &&
                    x.Status == BorrowStatus.Borrowed &&
                    x.Format == BookFormat.Physical);

            return Math.Max(0, max - current);
        }

        public async Task<int> GetRemainingReservations(string userId)
        {
            await EnsureQuotaReset(userId);
            var max =
                await GetMaxReservations(userId);

            var current =
                await _context.BookBorrows
                .CountAsync(x =>
                    x.UserId == userId &&
                    x.Status == BorrowStatus.Reserved);

            return Math.Max(0, max - current);
        }

        public void ClearMembershipCache(string userId)
        {
            var cacheKey = $"membership:{userId}";
            _cache.Remove(cacheKey);
        }

        // =====================================================
        // 🔥 QUOTA RESET
        // =====================================================
        private async Task EnsureQuotaReset(string userId)
        {
            var cacheKey = $"quota-check:{userId}";

            // 🔥 tránh spam query (10s)
            if (_cache.TryGetValue(cacheKey, out _))
                return;

            var membership = await _context.UserMemberships
                .Include(x => x.Plan)
                .FirstOrDefaultAsync(x =>
                    x.UserId == userId &&
                    x.IsActive &&
                    x.ExpireDate > DateTime.UtcNow);

            if (membership == null)
                return;

            var now = DateTime.UtcNow;

            // ======================
            // INIT DATA CŨ
            // ======================
            if (membership.LastQuotaResetAt == default)
            {
                membership.LastQuotaResetAt = membership.StartDate;
                membership.CurrentCycleStart = membership.StartDate;

                await _context.SaveChangesAsync();

                _cache.Set(cacheKey, true, TimeSpan.FromSeconds(10));
                return;
            }

            // ======================
            // 🔥 FIX: tránh DurationDays = 0
            // ======================
            var duration = Math.Max(1, membership.Plan.DurationDays);

            var cycleDays = duration >= 30
                ? 30
                : duration;

            var totalDays = (now - membership.LastQuotaResetAt).TotalDays;

            var cyclesPassed = Math.Floor(totalDays / cycleDays);

            if (cyclesPassed <= 0)
                return;

            // ======================
            // RESET ĐÚNG CHU KỲ
            // ======================
            membership.LastQuotaResetAt =
                membership.LastQuotaResetAt.AddDays(cyclesPassed * cycleDays);

            membership.CurrentCycleStart = membership.LastQuotaResetAt;

            await _context.SaveChangesAsync();

            // 🔥 clear cache
            _cache.Remove($"membership:{userId}");

            _cache.Set(cacheKey, true, TimeSpan.FromSeconds(10));
        }

    }
}