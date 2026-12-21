
using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Services.Statistics;

namespace ThuVienDienTuApi.Controllers
{
    [ApiController]
    [Route("api/statistics/footer")]
    [AllowAnonymous]
    [Produces("application/json")]
    public sealed class FooterStatisticsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly VisitorTrackingService _visitorTracking;

        public FooterStatisticsController(
            AppDbContext context,
            VisitorTrackingService visitorTracking)
        {
            _context = context;
            _visitorTracking = visitorTracking;
        }

        /// <summary>
        /// Ghi nhận hoạt động truy cập website.
        /// </summary>
        [HttpPost("heartbeat")]
        public async Task<IActionResult> Heartbeat(
            [FromBody] FooterHeartbeatRequest request,
            CancellationToken cancellationToken)
        {
            if (request == null ||
                !Guid.TryParse(request.VisitorId, out var visitorGuid))
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Mã khách truy cập không hợp lệ."
                });
            }

            var visitorId = visitorGuid.ToString("N");

            // Nhận diện tài khoản qua JWT nếu có.
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                User.FindFirstValue("sub");

            if (User.Identity?.IsAuthenticated != true)
            {
                userId = null;
            }

            await _visitorTracking.TouchAsync(
                visitorId,
                userId,
                async () =>
                {
                    await IncrementDailyVisitAsync(
                        cancellationToken);
                });

            return await GetFooterStatisticsResult(
                cancellationToken);
        }

        /// <summary>
        /// Lấy thống kê hiển thị trên Footer.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Get(
            CancellationToken cancellationToken)
        {
            return await GetFooterStatisticsResult(
                cancellationToken);
        }

        private async Task<IActionResult>
            GetFooterStatisticsResult(
                CancellationToken cancellationToken)
        {
            // Đọc tổng lượt truy cập lịch sử.
            // Ép kiểu long để tránh giới hạn tổng kiểu int.
            var totalVisits =
                await _context.Statistics
                    .AsNoTracking()
                    .SumAsync(
                        x => (long?)x.TotalPageViews,
                        cancellationToken)
                ?? 0L;

            var online = _visitorTracking.GetSnapshot();

            return Ok(new
            {
                success = true,
                totalVisits,
                onlineVisitors = online.OnlineVisitors,
                activeMembers = online.ActiveMembers
            });
        }

        /// <summary>
        /// Chỉ tăng TotalPageViews.
        /// Không ghi đè các chỉ tiêu thống kê khác.
        /// </summary>
        private async Task IncrementDailyVisitAsync(
            CancellationToken cancellationToken)
        {
            // Ngày thống kê theo múi giờ Việt Nam UTC+7.
            var today = DateTime.UtcNow.AddHours(7).Date;

            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var statistic = await _context.Statistics
                .FirstOrDefaultAsync(
                    x => x.StatDate == today,
                    cancellationToken);

            if (statistic == null)
            {
                statistic = new Statistic
                {
                    StatDate = today,
                    TotalPageViews = 1
                };

                _context.Statistics.Add(statistic);
            }
            else
            {
                statistic.TotalPageViews++;
            }

            await _context.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
    }

    public sealed class FooterHeartbeatRequest
    {
        public string VisitorId { get; set; } = string.Empty;
    }
}
