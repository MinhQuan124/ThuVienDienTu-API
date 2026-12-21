using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.DTOs;
using ThuVienDienTuApi.Models.Membership;

namespace ThuVienDienTuApi.Controllers.Admin
{
    [Authorize]
    [Route("api/admin/membership")]
    [ApiController]
    public class AdminMembershipApiController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AdminMembershipApiController(AppDbContext context)
        {
            _context = context;
        }

        // =============================
        // GET: api/admin/membership
        // Xem danh sách gói
        // =============================
        [HttpGet]
        [Authorize(Policy = "Permission:Membership.View")]
        public async Task<IActionResult> GetAll(
            CancellationToken cancellationToken)
        {
            var plans = await _context.MembershipPlans
                .AsNoTracking()
                .OrderBy(x => x.SortOrder)
                .ToListAsync(cancellationToken);

            return Ok(plans);
        }

        // =============================
        // POST: api/admin/membership
        // Tạo gói
        // =============================
        [HttpPost]
        [Authorize(Policy = "Permission:Membership.Create")]
        public async Task<IActionResult> Create(
            [FromBody] MembershipPlan plan,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            if (plan == null)
                return BadRequest(new
                {
                    message = "Dữ liệu gói thành viên không hợp lệ."
                });

            // Không cho client tự thiết lập khóa hoặc các trường
            // hệ thống ngoài phạm vi dữ liệu được phép.
            // Nếu MembershipPlan có các trường bắt buộc khác,
            // hãy bổ sung DTO tạo gói tương ứng.

            if (string.IsNullOrWhiteSpace(plan.Name))
            {
                return BadRequest(new
                {
                    message = "Tên gói thành viên không được để trống."
                });
            }

            if (plan.Price < 0)
            {
                return BadRequest(new
                {
                    message = "Giá gói thành viên không được âm."
                });
            }

            plan.Name = plan.Name.Trim();

            _context.MembershipPlans.Add(plan);

            await _context.SaveChangesAsync(cancellationToken);

            return CreatedAtAction(
                nameof(GetAll),
                new { id = plan.Id },
                plan);
        }

        // =============================
        // PUT: api/admin/membership/{id}
        // Cập nhật gói
        // =============================
        [HttpPut("{id}")]
        [Authorize(Policy = "Permission:Membership.Edit")]
        public async Task<IActionResult> Update(
            string id,
            [FromBody] UpdateMembershipPlanDto dto,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            var plan = await _context.MembershipPlans
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (plan == null)
                return NotFound();

            if (string.IsNullOrWhiteSpace(dto.Name))
            {
                return BadRequest(new
                {
                    message = "Tên gói thành viên không được để trống."
                });
            }

            if (dto.Price < 0)
            {
                return BadRequest(new
                {
                    message = "Giá gói thành viên không được âm."
                });
            }

            plan.Name = dto.Name.Trim();
            plan.Price = dto.Price;
            plan.Description = dto.Description;
            plan.MaxBooksPerMonth = dto.MaxBooksPerMonth;
            plan.MaxConcurrentReading = dto.MaxConcurrentReading;
            plan.MaxFriends = dto.MaxFriends;
            plan.MaxTopicsPerWeek = dto.MaxTopicsPerWeek;
            plan.AllowVipBooks = dto.AllowVipBooks;
            plan.MonthlyCoins = dto.MonthlyCoins;
            plan.BadgeColor = dto.BadgeColor;
            plan.Icon = dto.Icon;
            plan.IsActive = dto.IsActive;
            plan.SortOrder = dto.SortOrder;

            await _context.SaveChangesAsync(cancellationToken);

            return Ok(plan);
        }

        // =============================
        // DELETE: api/admin/membership/{id}
        // Ngừng kích hoạt gói
        // =============================
        [HttpDelete("{id}")]
        [Authorize(Policy = "Permission:Membership.Delete")]
        public async Task<IActionResult> Delete(
            string id,
            CancellationToken cancellationToken)
        {
            var plan = await _context.MembershipPlans
                .FirstOrDefaultAsync(
                    x => x.Id == id,
                    cancellationToken);

            if (plan == null)
                return NotFound();

            if (!plan.IsActive)
            {
                return Ok(new
                {
                    message = "Gói thành viên đã ngừng kích hoạt."
                });
            }

            // Giữ dữ liệu, chỉ ngừng kích hoạt.
            plan.IsActive = false;

            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                message = "Đã ngừng kích hoạt gói thành viên."
            });
        }
    }
}