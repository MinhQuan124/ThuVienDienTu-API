using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Forum;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class ForumStatisticsAdminController : StaffBaseController
    {
        private readonly AppDbContext _context;

        public ForumStatisticsAdminController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        [Authorize(Policy = "Permission:Forum.Statistics.View")]
        public async Task<IActionResult> Index(
            CancellationToken cancellationToken = default)
        {
            // =========================================================
            // THỜI GIAN
            // =========================================================

            var today = DateTime.UtcNow.Date;
            var tomorrow = today.AddDays(1);

            // 7 ngày gần nhất: hôm nay + 6 ngày trước
            var sevenDaysAgo = today.AddDays(-6);

            // =========================================================
            // KPI TỔNG QUAN
            // =========================================================

            var totalCategories = await _context.ForumCategories
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .CountAsync(cancellationToken);

            var totalTopics = await _context.ForumTopics
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .CountAsync(cancellationToken);

            var totalPosts = await _context.ForumPosts
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    !x.IsTopicStarter)
                .CountAsync(cancellationToken);

            var totalViews = await _context.ForumTopics
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .SumAsync(
                    x => (int?)x.Views,
                    cancellationToken)
                ?? 0;

            // =========================================================
            // THỐNG KÊ BÁO CÁO VI PHẠM
            // =========================================================

            var totalReports = await _context.ForumReports
                .AsNoTracking()
                .CountAsync(cancellationToken);

            var pendingReports = await _context.ForumReports
                .AsNoTracking()
                .Where(x => x.Status == ForumReportStatus.Pending)
                .CountAsync(cancellationToken);

            var resolvedReports = await _context.ForumReports
                .AsNoTracking()
                .Where(x => x.Status == ForumReportStatus.Resolved)
                .CountAsync(cancellationToken);

            // =========================================================
            // KPI HÔM NAY
            // =========================================================

            var topicsToday = await _context.ForumTopics
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    x.CreatedAt >= today &&
                    x.CreatedAt < tomorrow)
                .CountAsync(cancellationToken);

            var postsToday = await _context.ForumPosts
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    !x.IsTopicStarter &&
                    x.CreatedAt >= today &&
                    x.CreatedAt < tomorrow)
                .CountAsync(cancellationToken);

            // Bạn đọc đăng ký mới hôm nay
            var usersToday = await _context.Users
                .AsNoTracking()
                .Where(x =>
                    x.Role == "User" &&
                    x.CreatedAt >= today &&
                    x.CreatedAt < tomorrow)
                .CountAsync(cancellationToken);

            // Bạn đọc thực sự tham gia diễn đàn hôm nay
            // = có ít nhất 1 bài phản hồi trong ngày
            var activeUsersToday = await _context.ForumPosts
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    !x.IsTopicStarter &&
                    x.CreatedAt >= today &&
                    x.CreatedAt < tomorrow &&
                    x.User != null &&
                    x.User.Role == "User")
                .Select(x => x.UserId)
                .Distinct()
                .CountAsync(cancellationToken);

            // Báo cáo phát sinh hôm nay
            var reportsToday = await _context.ForumReports
                .AsNoTracking()
                .Where(x =>
                    x.CreatedAt >= today &&
                    x.CreatedAt < tomorrow)
                .CountAsync(cancellationToken);

            // =========================================================
            // TOP CHỦ ĐỀ - NHIỀU LƯỢT XEM NHẤT
            // =========================================================

            ViewBag.TopTopics = await _context.ForumTopics
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .OrderByDescending(x => x.Views)
                .ThenByDescending(x => x.CreatedAt)
                .Take(5)
                .Select(x => new
                {
                    x.Title,
                    x.Views
                })
                .ToListAsync(cancellationToken);

            // =========================================================
            // CHỦ ĐỀ - NHIỀU PHẢN HỒI NHẤT
            // =========================================================

            ViewBag.MostReplied = await _context.ForumTopics
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .OrderByDescending(x => x.ReplyCount)
                .ThenByDescending(x => x.LastActivityAt)
                .Take(5)
                .Select(x => new
                {
                    x.Title,
                    x.ReplyCount
                })
                .ToListAsync(cancellationToken);

            // =========================================================
            // BẠN ĐỌC CÓ NHIỀU BÀI VIẾT NHẤT
            //
            // Chỉ tính User, không tính Admin / Staff.
            // Chỉ tính bài phản hồi, không tính bài mở đầu chủ đề.
            // =========================================================

            ViewBag.TopUsers = await _context.ForumPosts
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    !x.IsTopicStarter &&
                    x.User != null &&
                    x.User.Role == "User")
                .GroupBy(x => new
                {
                    x.UserId,
                    FullName = x.User!.FullName
                })
                .Select(g => new
                {
                    FullName = g.Key.FullName,
                    PostCount = g.Count()
                })
                .OrderByDescending(x => x.PostCount)
                .ThenBy(x => x.FullName)
                .Take(5)
                .ToListAsync(cancellationToken);

            // =========================================================
            // CHUYÊN MỤC CÓ NHIỀU CHỦ ĐỀ NHẤT
            // =========================================================

            ViewBag.TopCategories = await _context.ForumTopics
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    x.Category != null)
                .GroupBy(x => new
                {
                    CategoryId = x.CategoryId,
                    CategoryName = x.Category!.Name
                })
                .Select(g => new
                {
                    Category = g.Key.CategoryName,
                    Topics = g.Count()
                })
                .OrderByDescending(x => x.Topics)
                .ThenBy(x => x.Category)
                .Take(5)
                .ToListAsync(cancellationToken);

            // =========================================================
            // BIỂU ĐỒ:
            // CHỦ ĐỀ / BÌNH LUẬN TRONG 7 NGÀY
            // =========================================================

            var topicChartData = await _context.ForumTopics
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    x.CreatedAt >= sevenDaysAgo &&
                    x.CreatedAt < tomorrow)
                .GroupBy(x => x.CreatedAt.Date)
                .Select(g => new
                {
                    date = g.Key,
                    count = g.Count()
                })
                .ToListAsync(cancellationToken);

            var postChartData = await _context.ForumPosts
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    !x.IsTopicStarter &&
                    x.CreatedAt >= sevenDaysAgo &&
                    x.CreatedAt < tomorrow)
                .GroupBy(x => x.CreatedAt.Date)
                .Select(g => new
                {
                    date = g.Key,
                    count = g.Count()
                })
                .ToListAsync(cancellationToken);

            // =========================================================
            // BIỂU ĐỒ:
            // BẠN ĐỌC HOẠT ĐỘNG TRONG 7 NGÀY
            //
            // Một bạn đọc được tính 1 lần / ngày,
            // dù có đăng nhiều bài trong ngày.
            // =========================================================

            var activeUsersData = await _context.ForumPosts
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    !x.IsTopicStarter &&
                    x.CreatedAt >= sevenDaysAgo &&
                    x.CreatedAt < tomorrow &&
                    x.User != null &&
                    x.User.Role == "User")
                .GroupBy(x => x.CreatedAt.Date)
                .Select(g => new
                {
                    date = g.Key,
                    users = g
                        .Select(x => x.UserId)
                        .Distinct()
                        .Count()
                })
                .ToListAsync(cancellationToken);

            // =========================================================
            // CHUẨN HÓA DỮ LIỆU 7 NGÀY
            //
            // Ngày không có dữ liệu vẫn trả về 0.
            // =========================================================

            var topicChartLookup = topicChartData
                .ToDictionary(
                    x => x.date,
                    x => x.count);

            var postChartLookup = postChartData
                .ToDictionary(
                    x => x.date,
                    x => x.count);

            var activeUsersLookup = activeUsersData
                .ToDictionary(
                    x => x.date,
                    x => x.users);

            var topicChart = Enumerable.Range(0, 7)
                .Select(i =>
                {
                    var date = sevenDaysAgo.AddDays(i);

                    return new
                    {
                        date,
                        count = topicChartLookup.TryGetValue(
                            date,
                            out var count)
                            ? count
                            : 0
                    };
                })
                .ToList();

            var postChart = Enumerable.Range(0, 7)
                .Select(i =>
                {
                    var date = sevenDaysAgo.AddDays(i);

                    return new
                    {
                        date,
                        count = postChartLookup.TryGetValue(
                            date,
                            out var count)
                            ? count
                            : 0
                    };
                })
                .ToList();

            var activeUsers = Enumerable.Range(0, 7)
                .Select(i =>
                {
                    var date = sevenDaysAgo.AddDays(i);

                    return new
                    {
                        date,
                        users = activeUsersLookup.TryGetValue(
                            date,
                            out var users)
                            ? users
                            : 0
                    };
                })
                .ToList();

            ViewBag.TopicChart = topicChart;
            ViewBag.PostChart = postChart;
            ViewBag.ActiveUsersChart = activeUsers;

            // =========================================================
            // THỐNG KÊ BÁO CÁO CHI TIẾT
            // =========================================================

            ViewBag.ReportStatistics = new
            {
                Total = totalReports,
                Pending = pendingReports,
                Resolved = resolvedReports,
                Today = reportsToday
            };

            // =========================================================
            // MODEL
            // =========================================================

            var stats = new
            {
                totalCategories,
                totalTopics,
                totalPosts,
                totalViews,

                // Hôm nay
                topicsToday,
                postsToday,
                usersToday,
                activeUsersToday,
                reportsToday,

                // Báo cáo
                totalReports,
                pendingReports,
                resolvedReports
            };

            return View(stats);
        }
    }
}