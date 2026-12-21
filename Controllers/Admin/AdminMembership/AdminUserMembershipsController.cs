using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Controllers.Admin.AdminMembership
{
    public class AdminUserMembershipsController : AdminBaseController
    {
        private readonly AppDbContext _context;

        public AdminUserMembershipsController(
            AppDbContext context)
        {
            _context = context;
        }

        /*
        =====================
        LIST
        =====================
        */
        public async Task<IActionResult> Index()
        {
            var now = DateTime.UtcNow;

            var list =
                await _context.UserMemberships
                .AsNoTracking()
                .Include(x => x.User)
                .Include(x => x.Plan)
                .Where(x =>
                    x.IsActive ||              // đang dùng
                    x.StartDate > now ||       // chờ kích hoạt
                    x.ExpireDate < now         // đã hết hạn
                )
                .OrderByDescending(x => x.IsActive) // active lên đầu
                .ThenBy(x => x.StartDate)
                .ThenByDescending(x => x.ExpireDate)
                .ToListAsync();

            return View(
                "~/Views/AdminUserMemberships/Index.cshtml",
                list);
        }

        /*
        =====================
        DETAIL
        =====================
        */
        public async Task<IActionResult> Detail(string id)
        {
            var membership =
                await _context.UserMemberships
                .AsNoTracking()
                .Include(x => x.User)
                .Include(x => x.Plan)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (membership == null)
                return NotFound();

            return View(
                "~/Views/AdminUserMemberships/Detail.cshtml",
                membership);
        }

        /*
        =====================
        FORCE EXPIRE
        =====================
        */
        [HttpPost]
        public async Task<IActionResult> Expire(string id)
        {
            var membership =
                await _context.UserMemberships
                .FirstOrDefaultAsync(x => x.Id == id);

            if (membership == null)
                return NotFound();

            var now = DateTime.UtcNow;

            membership.IsActive = false;
            membership.ExpireDate = now;

            /*
            =====================
            REMOVE SCHEDULED
            =====================
            */
            var scheduled =
                await _context.UserMemberships
                .Where(x =>
                    x.UserId == membership.UserId &&
                    !x.IsActive &&
                    x.StartDate > now)
                .ToListAsync();

            if (scheduled.Any())
            {
                _context.UserMemberships.RemoveRange(scheduled);
            }

            await _context.SaveChangesAsync();

            return Ok();
        }
    }
}