using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Membership;

namespace ThuVienDienTuApi.Controllers.Admin.AdminMembership
{
    public class AdminMembershipPlansController : AdminBaseController
    {
        private readonly AppDbContext _context;
        private readonly ILogger<AdminMembershipPlansController> _logger;

        public AdminMembershipPlansController(
            AppDbContext context,
            ILogger<AdminMembershipPlansController> logger)
        {
            _context = context;
            _logger = logger;
        }

        /*
        =====================
        LIST
        =====================
        */
        public async Task<IActionResult> Index()
        {
            var plans = await _context.MembershipPlans
                .AsNoTracking()
                .OrderBy(x => x.SortOrder)
                .ToListAsync();

            return View(plans); // ✅ FIX
        }

        /*
        =====================
        CREATE
        =====================
        */
        public IActionResult Create()
        {
            return View(new MembershipPlan()); // ✅ FIX
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
     [Bind("Name,PlanCode,Type,Price,Description,BadgeColor,Icon,SortOrder," +
          "MaxBooksPerMonth,MaxConcurrentReading,AllowVipBooks," +
          "MaxFriends,MaxTopicsPerWeek,AllowGroupChat,MonthlyCoins," +
          "MaxPhysicalBooks,MaxBorrowDays,AllowPhysicalBooks,MaxReservations," +
          "DurationDays,IsActive")]
    MembershipPlan model)
        {
            if (!ModelState.IsValid)
                return View(model);

            // 🔥 tránh bug quên nhập
            if (model.DurationDays <= 0)
                model.DurationDays = 30;

            model.Id = Guid.NewGuid().ToString();
            model.CreatedAt = DateTime.UtcNow;

            _context.MembershipPlans.Add(model);
            await _context.SaveChangesAsync();

            _logger.LogInformation("Created membership plan {PlanId}", model.Id);

            return RedirectToAction(nameof(Index));
        }

        /*
        =====================
        EDIT (GET)
        =====================
        */
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id))
                return BadRequest();

            var plan = await _context.MembershipPlans
                .FirstOrDefaultAsync(x => x.Id == id);

            if (plan == null)
                return NotFound();

            return View(plan);
        }

        /*
        =====================
        EDIT (POST)
        =====================
        */
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, MembershipPlan model)
        {
            if (id != model.Id)
                return BadRequest();

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage);

                _logger.LogWarning("Model invalid: {Errors}", string.Join(", ", errors));

                return View(model);
            }

            var plan = await _context.MembershipPlans.FindAsync(id);
            if (plan == null)
                return NotFound();

            // update fields
            plan.Name = model.Name;
            plan.Price = model.Price;
            plan.Description = model.Description;
            plan.BadgeColor = model.BadgeColor;

            plan.MaxConcurrentReading = model.MaxConcurrentReading;
            plan.MaxBooksPerMonth = model.MaxBooksPerMonth;
            plan.AllowVipBooks = model.AllowVipBooks;

            plan.AllowPhysicalBooks = model.AllowPhysicalBooks;
            plan.MaxPhysicalBooks = model.MaxPhysicalBooks;
            plan.MaxBorrowDays = model.MaxBorrowDays;
            plan.MaxReservations = model.MaxReservations;

            plan.MaxFriends = model.MaxFriends;
            plan.MaxTopicsPerWeek = model.MaxTopicsPerWeek;
            plan.AllowGroupChat = model.AllowGroupChat;

            plan.MonthlyCoins = model.MonthlyCoins;

    
            plan.DurationDays = model.DurationDays > 0 ? model.DurationDays : 30;

            plan.IsActive = model.IsActive;

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        /*
        =====================
        DELETE (SOFT)
        =====================
        */
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            var plan = await _context.MembershipPlans
                .FirstOrDefaultAsync(x => x.Id == id);

            if (plan == null)
                return NotFound();

            plan.IsActive = false;

            await _context.SaveChangesAsync();

            _logger.LogWarning("Soft deleted membership plan {PlanId}", id);

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Detail(string id)
        {
            var plan = await _context.MembershipPlans
                .FirstOrDefaultAsync(x => x.Id == id);

            if (plan == null)
                return NotFound();

            return View(
                "~/Views/AdminMembershipPlans/Detail.cshtml",
                plan);
        }
    }
}