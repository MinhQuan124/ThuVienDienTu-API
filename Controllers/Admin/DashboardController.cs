
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Services.Statistics;

namespace ThuVienDienTuApi.Controllers.Admin
{
    /// <summary>
    /// Dashboard tổng quan dành cho Admin và Staff.
    /// Chỉ đọc dữ liệu, không thay đổi trạng thái nghiệp vụ.
    /// Thời gian lưu trong database được xử lý theo UTC,
    /// thời gian hiển thị và thống kê ngày/tháng theo UTC+7.
    /// </summary>
    public class DashboardController : StaffBaseController
    {
        private readonly AppDbContext _context;
        private readonly VisitorTrackingService _visitorTracking;

        private const int VietnamUtcOffsetHours = 7;

        public DashboardController(
            AppDbContext context,
            VisitorTrackingService visitorTracking)
        {
            _context = context;
            _visitorTracking = visitorTracking;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            CancellationToken cancellationToken = default)
        {
            var nowUtc = DateTime.UtcNow;
            var nowVietnam = nowUtc.AddHours(VietnamUtcOffsetHours);

            // =====================================================
            // MỐC THỜI GIAN VIỆT NAM -> UTC
            // =====================================================

            var todayStartUtc = ToUtcFromVietnam(nowVietnam.Date);

            var tomorrowStartUtc = ToUtcFromVietnam(
                nowVietnam.Date.AddDays(1));

            var monthStartUtc = ToUtcFromVietnam(
                new DateTime(
                    nowVietnam.Year,
                    nowVietnam.Month,
                    1));

            var monthStartVietnam = new DateTime(
                nowVietnam.Year,
                nowVietnam.Month,
                1);

            var sevenDaysStartVietnam = nowVietnam.Date.AddDays(-6);
            var sevenDaysStartUtc = ToUtcFromVietnam(
                sevenDaysStartVietnam);

            // =====================================================
            // 1. TÀI NGUYÊN THƯ VIỆN
            // =====================================================

            var activeBooksQuery = _context.Books
                .AsNoTracking()
                .Where(x => !x.IsDeleted);

            var totalBooks = await activeBooksQuery
                .CountAsync(cancellationToken);

            var totalEbooks = await activeBooksQuery
                .CountAsync(
                    x => x.Type == "ebook",
                    cancellationToken);

            var totalViews = await activeBooksQuery
                .SumAsync(
                    x => (long)x.Views,
                    cancellationToken);

            var totalFavorites = await activeBooksQuery
                .SumAsync(
                    x => (long)x.FavoriteCount,
                    cancellationToken);

            var booksWithDigitalContent = await activeBooksQuery
                .CountAsync(
                    x => x.Pages.Any()
                         || !string.IsNullOrWhiteSpace(x.SourceFilePath),
                    cancellationToken);

            var booksWithoutDigitalContent = Math.Max(
                0,
                totalBooks - booksWithDigitalContent);

            // =====================================================
            // 2. BẠN ĐỌC
            // Không tính tài khoản đã xóa mềm.
            // =====================================================

            var readersQuery = _context.Users
                .AsNoTracking()
                .Where(x =>
                    x.Role == "User" &&
                    x.Status != "Deleted");

            var readerStatistics = await readersQuery
                .GroupBy(x => 1)
                .Select(g => new
                {
                    TotalUsers = g.Count(),

                    // Không còn quy trình duyệt tài khoản.
                    // Chỉ loại tài khoản đã xóa mềm.
                    ActiveUsers = g.Count(x =>
                        x.IsActive &&
                        x.Status != "Deleted"),

                    NewUsersToday = g.Count(x =>
                        x.CreatedAt >= todayStartUtc &&
                        x.CreatedAt < tomorrowStartUtc),

                    NewUsersThisMonth = g.Count(x =>
                        x.CreatedAt >= monthStartUtc)
                })
                .FirstOrDefaultAsync(cancellationToken);

            var totalUsers = readerStatistics?.TotalUsers ?? 0;
            var activeUsers = readerStatistics?.ActiveUsers ?? 0;
            var newUsersToday = readerStatistics?.NewUsersToday ?? 0;
            var newUsersThisMonth = readerStatistics?.NewUsersThisMonth ?? 0;

            // =====================================================
            // 2A. THỐNG KÊ TRUY CẬP WEBSITE
            // Tái sử dụng đúng bộ đếm Footer hiện tại.
            // TotalPageViews đang được Footer dùng làm số phiên mới,
            // không diễn giải thành số lần xem từng trang.
            // =====================================================

            var totalVisits = await _context.Statistics
                .AsNoTracking()
                .SumAsync(
                    x => (long?)x.TotalPageViews,
                    cancellationToken) ?? 0L;

            var visitsToday = await _context.Statistics
                .AsNoTracking()
                .Where(x => x.StatDate == nowVietnam.Date)
                .SumAsync(
                    x => (long?)x.TotalPageViews,
                    cancellationToken) ?? 0L;

            var visitsThisMonth = await _context.Statistics
                .AsNoTracking()
                .Where(x =>
                    x.StatDate >= monthStartVietnam &&
                    x.StatDate < monthStartVietnam.AddMonths(1))
                .SumAsync(
                    x => (long?)x.TotalPageViews,
                    cancellationToken) ?? 0L;

            // Snapshot online được lấy từ cùng Singleton với Footer.
            var visitorSnapshot = _visitorTracking.GetSnapshot();


            // =====================================================
            // 3. HOẠT ĐỘNG ĐỌC SÁCH
            // Đây là số phiên đọc đang mở, không phải số người
            // đang trực tuyến tại thời điểm hiện tại.
            // =====================================================

            var readingQuery = _context.UserBookReads
                .AsNoTracking();

            var activeReaders = await readingQuery
                .CountAsync(
                    x => x.IsReading,
                    cancellationToken);

            var activeTextReaders = await readingQuery
                .CountAsync(
                    x => x.IsReading &&
                         x.ReadingFormat == "text",
                    cancellationToken);

            var activePdfReaders = await readingQuery
                .CountAsync(
                    x => x.IsReading &&
                         x.ReadingFormat == "pdf",
                    cancellationToken);

            // Lượt đọc được tính theo phiên bắt đầu trong ngày/tháng,
            // không dùng IsReading vì IsReading chỉ là phiên đang mở.
            var documentReadsToday = await readingQuery
                .CountAsync(
                    x => x.StartedAt >= todayStartUtc &&
                         x.StartedAt < tomorrowStartUtc,
                    cancellationToken);

            var documentReadsThisMonth = await readingQuery
                .CountAsync(
                    x => x.StartedAt >= monthStartUtc,
                    cancellationToken);

            // =====================================================
            // 4. TIN TỨC
            // =====================================================

            var newsQuery = _context.NewsArticles
                .AsNoTracking();

            var totalNews = await newsQuery
                .CountAsync(
                    x => !x.IsDeleted,
                    cancellationToken);

            var deletedNews = await newsQuery
                .CountAsync(
                    x => x.IsDeleted,
                    cancellationToken);

            var featuredNews = await newsQuery
                .CountAsync(
                    x => !x.IsDeleted && x.IsFeatured,
                    cancellationToken);

            var newsViews = await newsQuery
                .Where(x => !x.IsDeleted)
                .SumAsync(
                    x => (long)x.ViewCount,
                    cancellationToken);

            // =====================================================
            // 5. DIỄN ĐÀN
            // =====================================================

            var topicsQuery = _context.ForumTopics
                .AsNoTracking();

            var totalForumTopics = await topicsQuery
                .CountAsync(cancellationToken);

            var activeForumTopics = await topicsQuery
                .CountAsync(
                    x => !x.IsDeleted,
                    cancellationToken);

            var lockedForumTopics = await topicsQuery
                .CountAsync(
                    x => !x.IsDeleted && x.IsLocked,
                    cancellationToken);

            var pinnedForumTopics = await topicsQuery
                .CountAsync(
                    x => !x.IsDeleted && x.IsPinned,
                    cancellationToken);

            var deletedForumTopics = await topicsQuery
                .CountAsync(
                    x => x.IsDeleted,
                    cancellationToken);

            var activeForumPosts = await _context.ForumPosts
                .AsNoTracking()
                .CountAsync(
                    x => !x.IsDeleted,
                    cancellationToken);

            // =====================================================
            // 6. TỪ NGỮ KIỂM DUYỆT
            // =====================================================

            var bannedWordsQuery = _context.BannedWords
                .AsNoTracking();

            var totalBannedWords = await bannedWordsQuery
                .CountAsync(cancellationToken);

            var activeBannedWords = await bannedWordsQuery
                .CountAsync(
                    x => x.IsActive,
                    cancellationToken);

            var inactiveBannedWords = Math.Max(
                0,
                totalBannedWords - activeBannedWords);

            // =====================================================
            // 7. NHẬT KÝ HOẠT ĐỘNG HỆ THỐNG
            // ActivityLogs chỉ dùng để thống kê hoạt động thực tế
            // đã được ghi nhận.
            // =====================================================

            var activityQuery = _context.ActivityLogs
                .AsNoTracking();

            // Hoạt động hôm nay
            var activityTodayQuery = activityQuery
                .Where(x =>
                    x.CreatedAt >= todayStartUtc &&
                    x.CreatedAt < tomorrowStartUtc);

            var activityToday = await activityTodayQuery
                .CountAsync(cancellationToken);

            var activitySuccessToday = await activityTodayQuery
                .CountAsync(
                    x => x.IsSuccess,
                    cancellationToken);

            var activityFailedToday = await activityTodayQuery
                .CountAsync(
                    x => !x.IsSuccess,
                    cancellationToken);

            // Hoạt động trong tháng
            var activityThisMonth = await activityQuery
                .CountAsync(
                    x => x.CreatedAt >= monthStartUtc,
                    cancellationToken);

            // Hoạt động thành công/thất bại trong tháng
            var activitySuccessThisMonth = await activityQuery
                .CountAsync(
                    x => x.CreatedAt >= monthStartUtc &&
                         x.IsSuccess,
                    cancellationToken);

            var activityFailedThisMonth = await activityQuery
                .CountAsync(
                    x => x.CreatedAt >= monthStartUtc &&
                         !x.IsSuccess,
                    cancellationToken);

            // Hoạt động của nhân viên và quản trị viên.
            // Dùng danh sách giá trị UserType thực tế đã lưu.
            var activityUserTypes = await activityQuery
                .Where(x => x.CreatedAt >= monthStartUtc)
                .GroupBy(x => x.UserType ?? "Không xác định")
                .Select(g => new
                {
                    UserType = g.Key,
                    Count = g.Count()
                })
                .ToListAsync(cancellationToken);

            var staffActivityThisMonth = activityUserTypes
                .Where(x =>
                    string.Equals(
                        x.UserType,
                        "Staff",
                        StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(
                        x.UserType,
                        "Admin",
                        StringComparison.OrdinalIgnoreCase))
                .Sum(x => x.Count);

            var readerActivityThisMonth = activityUserTypes
                .Where(x =>
                    string.Equals(
                        x.UserType,
                        "Reader",
                        StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(
                        x.UserType,
                        "User",
                        StringComparison.OrdinalIgnoreCase))
                .Sum(x => x.Count);

            // =====================================================
            // 8. BIỂU ĐỒ HOẠT ĐỘNG 7 NGÀY
            // Chuyển CreatedAt từ UTC sang giờ Việt Nam trước khi
            // nhóm theo ngày.
            // =====================================================

            var activityTrendRaw = await activityQuery
                .Where(x => x.CreatedAt >= sevenDaysStartUtc)
                .GroupBy(x => x.CreatedAt
                    .AddHours(VietnamUtcOffsetHours)
                    .Date)
                .Select(g => new
                {
                    Date = g.Key,
                    Count = g.Count(),
                    SuccessCount = g.Count(x => x.IsSuccess),
                    FailedCount = g.Count(x => !x.IsSuccess)
                })
                .ToListAsync(cancellationToken);

            var activityTrend = Enumerable
                .Range(0, 7)
                .Select(i =>
                {
                    var date = sevenDaysStartVietnam.AddDays(i);

                    var item = activityTrendRaw.FirstOrDefault(
                        x => x.Date == date);

                    return new
                    {
                        Date = date.ToString("dd/MM"),
                        Total = item?.Count ?? 0,
                        Success = item?.SuccessCount ?? 0,
                        Failed = item?.FailedCount ?? 0
                    };
                })
                .ToList();

            // =====================================================
            // 9. THỐNG KÊ THEO PHÂN HỆ
            // =====================================================

            var activityByModule = await activityQuery
                .Where(x => x.CreatedAt >= monthStartUtc)
                .GroupBy(x => x.Module)
                .Select(g => new
                {
                    Module = g.Key,
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Module)
                .Take(10)
                .ToListAsync(cancellationToken);

            var activityByAction = await activityQuery
                .Where(x => x.CreatedAt >= monthStartUtc)
                .GroupBy(x => x.Action)
                .Select(g => new
                {
                    Action = g.Key,
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Action)
                .Take(10)
                .ToListAsync(cancellationToken);

            // =====================================================
            // 10. HOẠT ĐỘNG GẦN ĐÂY
            // =====================================================

            var recentActivities = await activityQuery
                .OrderByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.Id)
                .Take(12)
                .Select(x => new
                {
                    x.Id,
                    x.UserId,
                    x.UserName,
                    x.FullName,
                    x.UserRole,
                    x.UserType,
                    x.Action,
                    x.Module,
                    x.Description,
                    x.EntityType,
                    x.EntityId,
                    x.EntityName,
                    x.IpAddress,
                    x.IsSuccess,
                    x.ErrorMessage,

                    // Thời gian đã chuyển sang giờ Việt Nam
                    CreatedAt = x.CreatedAt.AddHours(
                        VietnamUtcOffsetHours)
                })
                .ToListAsync(cancellationToken);

            // =====================================================
            // 11. TOP TÀI LIỆU ĐƯỢC XEM NHIỀU
            // =====================================================

            var topViewedBooks = await activeBooksQuery
                .Where(x => x.Views > 0)
                .OrderByDescending(x => x.Views)
                .ThenBy(x => x.Title)
                .Take(8)
                .Select(x => new
                {
                    x.Id,
                    x.Title,
                    x.Views,
                    x.FavoriteCount,
                    x.Type
                })
                .ToListAsync(cancellationToken);

            // =====================================================
            // 12. TÀI LIỆU MỚI CẬP NHẬT
            // =====================================================

            var latestBooks = await activeBooksQuery
                .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
                .ThenBy(x => x.Title)
                .Take(8)
                .Select(x => new
                {
                    x.Id,
                    x.Title,
                    x.Type,
                    x.UpdatedAt,
                    x.CreatedAt,
                    x.Views
                })
                .ToListAsync(cancellationToken);

            // =====================================================
            // 13. THỐNG KÊ THỂ LOẠI
            // Bao gồm cả sách chưa phân loại.
            // =====================================================

            var booksByCategory = await activeBooksQuery
                .GroupBy(x =>
                    x.Category != null
                        ? x.Category.Name
                        : "Chưa phân loại")
                .Select(g => new
                {
                    CategoryName = g.Key,
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.CategoryName)
                .Take(7)
                .ToListAsync(cancellationToken);

            // =====================================================
            // 14. THỐNG KÊ LOẠI TÀI LIỆU
            // =====================================================

            var bookTypes = await activeBooksQuery
                .GroupBy(x => x.Type)
                .Select(g => new
                {
                    Type = g.Key,
                    Count = g.Count()
                })
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Type)
                .ToListAsync(cancellationToken);

            // =====================================================
            // 15. GÁN VIEWBAG CŨ
            // Giữ nguyên để tương thích Dashboard.cshtml hiện tại.
            // =====================================================

            ViewBag.TotalBooks = totalBooks;
            ViewBag.TotalEbooks = totalEbooks;
            ViewBag.TotalViews = totalViews;
            ViewBag.TotalFavorites = totalFavorites;

            ViewBag.BooksWithDigitalContent = booksWithDigitalContent;
            ViewBag.BooksWithoutDigitalContent = booksWithoutDigitalContent;

            ViewBag.TotalUsers = totalUsers;
            ViewBag.ActiveUsers = activeUsers;

            // Không còn PendingUsers vì đã bỏ duyệt tài khoản bạn đọc.

            ViewBag.TotalVisits = totalVisits;
            ViewBag.VisitsToday = visitsToday;
            ViewBag.VisitsThisMonth = visitsThisMonth;
            ViewBag.OnlineVisitors = visitorSnapshot.OnlineVisitors;
            ViewBag.ActiveMembers = visitorSnapshot.ActiveMembers;

            ViewBag.DocumentReadsToday = documentReadsToday;
            ViewBag.DocumentReadsThisMonth = documentReadsThisMonth;
            ViewBag.NewUsersToday = newUsersToday;
            ViewBag.NewUsersThisMonth = newUsersThisMonth;

            ViewBag.ActiveReaders = activeReaders;
            ViewBag.ActiveTextReaders = activeTextReaders;
            ViewBag.ActivePdfReaders = activePdfReaders;

            ViewBag.TotalNews = totalNews;
            ViewBag.DeletedNews = deletedNews;
            ViewBag.FeaturedNews = featuredNews;
            ViewBag.NewsViews = newsViews;

            ViewBag.TotalForumTopics = totalForumTopics;
            ViewBag.ActiveForumTopics = activeForumTopics;
            ViewBag.LockedForumTopics = lockedForumTopics;
            ViewBag.PinnedForumTopics = pinnedForumTopics;
            ViewBag.DeletedForumTopics = deletedForumTopics;
            ViewBag.ActiveForumPosts = activeForumPosts;

            ViewBag.TotalBannedWords = totalBannedWords;
            ViewBag.ActiveBannedWords = activeBannedWords;
            ViewBag.InactiveBannedWords = inactiveBannedWords;

            ViewBag.TopViewedBooks = topViewedBooks;
            ViewBag.LatestBooks = latestBooks;
            ViewBag.BooksByCategory = booksByCategory;
            ViewBag.BookTypes = bookTypes;

            // =====================================================
            // 16. VIEWBAG MỚI - HOẠT ĐỘNG HỆ THỐNG
            // =====================================================

            ViewBag.ActivityToday = activityToday;
            ViewBag.ActivitySuccessToday = activitySuccessToday;
            ViewBag.ActivityFailedToday = activityFailedToday;

            ViewBag.ActivityThisMonth = activityThisMonth;
            ViewBag.ActivitySuccessThisMonth = activitySuccessThisMonth;
            ViewBag.ActivityFailedThisMonth = activityFailedThisMonth;

            ViewBag.StaffActivityThisMonth = staffActivityThisMonth;
            ViewBag.ReaderActivityThisMonth = readerActivityThisMonth;

            ViewBag.ActivityTrend = activityTrend;
            ViewBag.ActivityByModule = activityByModule;
            ViewBag.ActivityByAction = activityByAction;
            ViewBag.ActivityByUserType = activityUserTypes;
            ViewBag.RecentActivities = recentActivities;

            ViewBag.LastUpdatedAt = nowVietnam;

            return View();
        }

        /// <summary>
        /// Chuyển thời gian Việt Nam (UTC+7) thành UTC.
        /// Không phụ thuộc múi giờ cấu hình trên máy chủ Windows.
        /// </summary>
        private static DateTime ToUtcFromVietnam(DateTime vietnamTime)
        {
            var utc = vietnamTime.AddHours(-VietnamUtcOffsetHours);

            return DateTime.SpecifyKind(
                utc,
                DateTimeKind.Utc);
        }
    }
}
