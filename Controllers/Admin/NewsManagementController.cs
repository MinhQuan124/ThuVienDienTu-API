using System.IO;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Audit;
using ThuVienDienTuApi.Models.DTOs.News;
using ThuVienDienTuApi.Models.ViewModels.News;
using ThuVienDienTuApi.Services.Audit;
using ThuVienDienTuApi.Services.News;

namespace ThuVienDienTuApi.Controllers.Admin
{
    public class NewsManagementController : StaffBaseController
    {
        private const int DefaultPageSize = 20;
        private const int MinPageSize = 10;
        private const int MaxPageSize = 100;
        private const long MaxThumbnailBytes = 5L * 1024 * 1024;
        private const long MaxFormBytes = 6L * 1024 * 1024;
        private const long MaxContentImageBytes = 5L * 1024 * 1024;
        private const long MaxContentImageRequestBytes = 6L * 1024 * 1024;

        private const string ManagedThumbnailPrefix = "/uploads/news/";

        private readonly INewsService _newsService;
        private readonly AppDbContext _db;
        private readonly ILogger<NewsManagementController> _logger;
        private readonly IWebHostEnvironment _environment;
        private readonly IActivityLogService _activityLogService;

        public NewsManagementController(
            INewsService newsService,
            AppDbContext db,
            ILogger<NewsManagementController> logger,
            IWebHostEnvironment environment,
            IActivityLogService activityLogService)
        {
            _newsService = newsService;
            _db = db;
            _logger = logger;
            _environment = environment;
            _activityLogService = activityLogService;
        }

        // =========================================================
        // DANH SÁCH TIN TỨC
        // GET: /NewsManagement
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:News.View")]
        public async Task<IActionResult> Index(
            int page = 1,
            int pageSize = DefaultPageSize,
            string? keyword = null,
            string? categoryId = null,
            string? status = null,
            bool showDeleted = false)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, MinPageSize, MaxPageSize);
            keyword = NormalizeOptionalText(keyword);
            categoryId = NormalizeOptionalText(categoryId);
            status = NormalizeOptionalText(status);

            try
            {
                var deletedCount = await _db.NewsArticles
                    .AsNoTracking()
                    .CountAsync(x => x.IsDeleted, HttpContext.RequestAborted);
                ViewBag.ShowDeleted = showDeleted;
                ViewBag.DeletedCount = deletedCount;

                NewsManagementViewModel model;

                if (!showDeleted)
                {
                    var result = await _newsService.GetAdminArticlesAsync(
                        page, pageSize, keyword, categoryId, status);

                    model = new NewsManagementViewModel
                    {
                        Articles = result.Items.ToList(),
                        Categories = await _newsService.GetAdminCategoriesAsync(),
                        Keyword = keyword,
                        CategoryId = categoryId,
                        Status = status,
                        Page = result.Page,
                        PageSize = result.PageSize,
                        TotalItems = result.TotalItems,
                        TotalPages = result.TotalPages
                    };
                }
                else
                {
                    var query = _db.NewsArticles
                        .AsNoTracking()
                        .Where(x => x.IsDeleted);

                    if (!string.IsNullOrWhiteSpace(keyword))
                    {
                        var term = keyword.Trim();
                        query = query.Where(x => x.Title.Contains(term) ||
                            (x.Summary != null && x.Summary.Contains(term)) ||
                            x.Slug.Contains(term));
                    }

                    if (!string.IsNullOrWhiteSpace(categoryId))
                        query = query.Where(x => x.CategoryId == categoryId);

                    if (!string.IsNullOrWhiteSpace(status))
                    {
                        if (!Enum.TryParse<ThuVienDienTuApi.Models.News.NewsArticleStatus>(status, true, out var parsedStatus) ||
                            !Enum.IsDefined(typeof(ThuVienDienTuApi.Models.News.NewsArticleStatus), parsedStatus))
                            throw new ArgumentException("Trạng thái tin tức không hợp lệ.", nameof(status));
                        query = query.Where(x => x.Status == parsedStatus);
                    }

                    var total = await query.CountAsync(HttpContext.RequestAborted);
                    var items = await query
                        .OrderByDescending(x => x.DeletedAt ?? x.UpdatedAt ?? x.CreatedAt)
                        .ThenBy(x => x.Id)
                        .Skip((page - 1) * pageSize)
                        .Take(pageSize)
                        .Select(x => new NewsArticleDto
                        {
                            Id = x.Id,
                            Title = x.Title,
                            Slug = x.Slug,
                            Summary = x.Summary,
                            Content = string.Empty,
                            ThumbnailUrl = x.ThumbnailUrl,
                            CategoryId = x.CategoryId,
                            CategoryName = x.Category != null ? x.Category.Name : null,
                            CategorySlug = x.Category != null ? x.Category.Slug : null,
                            Status = x.Status,
                            IsFeatured = x.IsFeatured,
                            AuthorName = x.AuthorId == null ? null : _db.Users
                                .Where(u => u.Id == x.AuthorId).Select(u => u.FullName).FirstOrDefault(),
                            PublishedByName = x.PublishedBy == null ? null : _db.Users
                                .Where(u => u.Id == x.PublishedBy).Select(u => u.FullName).FirstOrDefault(),
                            PublishedAt = x.PublishedAt,
                            ViewCount = x.ViewCount,
                            MetaTitle = x.MetaTitle,
                            MetaDescription = x.MetaDescription,
                            CreatedAt = x.CreatedAt,
                            UpdatedAt = x.UpdatedAt
                        })
                        .ToListAsync(HttpContext.RequestAborted);

                    var totalPages = (int)Math.Ceiling(total / (double)pageSize);
                    model = new NewsManagementViewModel
                    {
                        Articles = items,
                        Categories = await _newsService.GetAdminCategoriesAsync(),
                        Keyword = keyword,
                        CategoryId = categoryId,
                        Status = status,
                        Page = page,
                        PageSize = pageSize,
                        TotalItems = total,
                        TotalPages = totalPages
                    };
                }

                return View(model);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Bộ lọc danh sách tin tức không hợp lệ.");
                TempData["Error"] = "Bộ lọc tin tức không hợp lệ.";
                return RedirectToAction(nameof(Index), new { showDeleted });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Không thể tải danh sách tin tức.");
                TempData["Error"] = "Không thể tải danh sách tin tức. Vui lòng thử lại.";
                return View("~/Views/Shared/Error.cshtml");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:News.Restore")]
        public async Task<IActionResult> Restore(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["Error"] = "ID bài viết không hợp lệ.";
                return RedirectToAction(nameof(Index), new { showDeleted = true });
            }

            try
            {
                var actorUserId = await GetActorUserIdAsync();
                if (actorUserId == null)
                {
                    TempData["Error"] = "Phiên đăng nhập không hợp lệ hoặc bạn không có quyền khôi phục tin tức.";
                    return RedirectToAction(nameof(Index), new { showDeleted = true });
                }

                var article = await _db.NewsArticles.FirstOrDefaultAsync(
                    x => x.Id == id.Trim() && x.IsDeleted,
                    HttpContext.RequestAborted);

                if (article == null)
                {
                    TempData["Error"] = "Không tìm thấy bài viết đã xóa.";
                    return RedirectToAction(nameof(Index), new { showDeleted = true });
                }

                var oldValues = new
                {
                    article.IsDeleted,
                    article.DeletedAt
                };

                article.IsDeleted = false;
                article.DeletedAt = null;
                article.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(HttpContext.RequestAborted);

                await LogActivitySafelyAsync(
                    action: "Restore",
                    entityType: "NewsArticle",
                    entityId: article.Id,
                    entityName: article.Title,
                    oldValues: oldValues,
                    newValues: new { article.IsDeleted, article.DeletedAt, article.UpdatedAt },
                    actorUserId: actorUserId);

                TempData["Success"] = "Đã khôi phục bài viết thành công.";
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Không thể khôi phục tin tức. ArticleId: {ArticleId}", id);
                TempData["Error"] = "Không thể khôi phục bài viết. Vui lòng kiểm tra dữ liệu và thử lại.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khôi phục tin tức. ArticleId: {ArticleId}", id);
                TempData["Error"] = "Không thể khôi phục bài viết. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Index), new { showDeleted = true });
        }

        // =========================================================
        // TẠO TIN TỨC
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:News.Create")]
        public async Task<IActionResult> Create()
        {
            await LoadCategoriesAsync();
            return View(new NewsArticleFormViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxFormBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxFormBytes)]
        [Authorize(Policy = "Permission:News.Create")]
        public async Task<IActionResult> Create(
            NewsArticleFormViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await LoadCategoriesAsync();
                return View(model);
            }

            var actorUserId = await GetActorUserIdAsync();

            if (actorUserId == null)
            {
                _logger.LogWarning(
                    "Không xác định được tài khoản tạo tin tức. User: {User}",
                    User.Identity?.Name);

                TempData["Error"] =
                    "Không xác định được tài khoản thao tác. Vui lòng đăng nhập lại.";

                await LoadCategoriesAsync();
                return View(model);
            }

            string? uploadedThumbnailUrl = null;

            try
            {
                uploadedThumbnailUrl = await SaveThumbnailAsync(
                    model.ThumbnailFile,
                    HttpContext.RequestAborted);

                var dto = new NewsArticleCreateDto
                {
                    Title = model.Title.Trim(),
                    Slug = NormalizeOptionalText(model.Slug) ?? string.Empty,
                    Summary = NormalizeOptionalText(model.Summary),
                    Content = model.Content,
                    ThumbnailUrl = uploadedThumbnailUrl,
                    CategoryId = model.CategoryId.Trim(),
                    IsFeatured = model.IsFeatured,
                    Status = model.Status,
                    MetaTitle = NormalizeOptionalText(model.MetaTitle),
                    MetaDescription = NormalizeOptionalText(model.MetaDescription)
                };

                await _newsService.CreateAsync(dto, actorUserId);

                await LogActivitySafelyAsync(
                    action: "Create",
                    entityType: "NewsArticle",
                    entityId: null,
                    entityName: dto.Title,
                    oldValues: null,
                    newValues: new
                    {
                        dto.Title,
                        dto.Slug,
                        dto.CategoryId,
                        dto.IsFeatured,
                        dto.Status,
                        dto.ThumbnailUrl,
                        dto.MetaTitle,
                        dto.MetaDescription
                    },
                    actorUserId: actorUserId);

                TempData["Success"] = "Đã tạo bài viết thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidDataException ex)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                _logger.LogWarning(
                    ex,
                    "Ảnh đại diện không hợp lệ khi tạo tin tức.");

                ModelState.AddModelError(
                    nameof(model.ThumbnailFile),
                    ex.Message);
            }
            catch (ArgumentException ex)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                _logger.LogWarning(
                    ex,
                    "Dữ liệu tạo tin tức không hợp lệ.");

                ModelState.AddModelError(string.Empty, ex.Message);
            }
            catch (DbUpdateException ex)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                _logger.LogError(
                    ex,
                    "Lỗi cơ sở dữ liệu khi tạo tin tức.");

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lưu bài viết. Có thể dữ liệu đã bị thay đổi hoặc bị trùng. Vui lòng kiểm tra và thử lại.");
            }
            catch (OperationCanceledException)
                when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                throw;
            }
            catch (Exception ex)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                _logger.LogError(
                    ex,
                    "Lỗi không xác định khi tạo tin tức.");

                ModelState.AddModelError(
                    string.Empty,
                    "Đã xảy ra lỗi khi tạo bài viết. Vui lòng thử lại.");
            }

            await LoadCategoriesAsync();
            return View(model);
        }

        // =========================================================
        // CHỈNH SỬA TIN TỨC
        // =========================================================

        [HttpGet]
        [Authorize(Policy = "Permission:News.Edit")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest();

            try
            {
                var article =
                    await _newsService.GetAdminArticleByIdAsync(id);

                if (article == null)
                    return NotFound();

                var model = new NewsArticleFormViewModel
                {
                    Id = article.Id,
                    Title = article.Title,
                    Slug = article.Slug,
                    Summary = article.Summary,
                    Content = article.Content,
                    ThumbnailUrl = article.ThumbnailUrl,
                    CategoryId = article.CategoryId,
                    IsFeatured = article.IsFeatured,
                    Status = article.Status,
                    MetaTitle = article.MetaTitle,
                    MetaDescription = article.MetaDescription
                };

                await LoadCategoriesAsync();
                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể tải bài viết để chỉnh sửa. ArticleId: {ArticleId}",
                    id);

                TempData["Error"] =
                    "Không thể tải bài viết. Vui lòng thử lại.";

                return RedirectToAction(nameof(Index));
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxFormBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxFormBytes)]
        [Authorize(Policy = "Permission:News.Edit")]
        public async Task<IActionResult> Edit(
            string id,
            NewsArticleFormViewModel model)
        {
            if (string.IsNullOrWhiteSpace(id))
                return BadRequest();

            if (!string.Equals(id, model.Id, StringComparison.Ordinal))
                return BadRequest();

            if (!ModelState.IsValid)
            {
                await LoadCategoriesAsync();
                return View(model);
            }

            var actorUserId = await GetActorUserIdAsync();

            if (actorUserId == null)
            {
                _logger.LogWarning(
                    "Không xác định được tài khoản sửa tin tức. ArticleId: {ArticleId}",
                    id);

                TempData["Error"] =
                    "Không xác định được tài khoản thao tác. Vui lòng đăng nhập lại.";

                await LoadCategoriesAsync();
                return View(model);
            }

            string? uploadedThumbnailUrl = null;
            string? oldThumbnailUrl = null;

            try
            {
                var existingArticle =
                    await _newsService.GetAdminArticleByIdAsync(id);

                if (existingArticle == null)
                    return NotFound();

                oldThumbnailUrl = existingArticle.ThumbnailUrl;
                var oldValues = new
                {
                    existingArticle.Title,
                    existingArticle.Slug,
                    existingArticle.Summary,
                    existingArticle.CategoryId,
                    existingArticle.IsFeatured,
                    existingArticle.Status,
                    existingArticle.ThumbnailUrl,
                    existingArticle.MetaTitle,
                    existingArticle.MetaDescription
                };

                uploadedThumbnailUrl = await SaveThumbnailAsync(
                    model.ThumbnailFile,
                    HttpContext.RequestAborted);

                var dto = new NewsArticleUpdateDto
                {
                    Title = model.Title.Trim(),
                    Slug = NormalizeOptionalText(model.Slug) ?? string.Empty,
                    Summary = NormalizeOptionalText(model.Summary),
                    Content = model.Content,

                    // Chỉ sử dụng URL do server lấy từ DB hoặc vừa tạo.
                    // Không tin ThumbnailUrl do trình duyệt gửi lên.
                    ThumbnailUrl = uploadedThumbnailUrl ?? oldThumbnailUrl,

                    CategoryId = model.CategoryId.Trim(),
                    IsFeatured = model.IsFeatured,
                    Status = model.Status,
                    MetaTitle = NormalizeOptionalText(model.MetaTitle),
                    MetaDescription = NormalizeOptionalText(model.MetaDescription)
                };

                var updated = await _newsService.UpdateAsync(
                    id,
                    dto,
                    actorUserId);

                if (updated == null)
                {
                    await TryDeleteManagedThumbnailIfUnreferencedAsync(
                        uploadedThumbnailUrl);

                    return NotFound();
                }

                await LogActivitySafelyAsync(
                    action: "Update",
                    entityType: "NewsArticle",
                    entityId: id,
                    entityName: dto.Title,
                    oldValues: oldValues,
                    newValues: new
                    {
                        dto.Title,
                        dto.Slug,
                        dto.Summary,
                        dto.CategoryId,
                        dto.IsFeatured,
                        dto.Status,
                        dto.ThumbnailUrl,
                        dto.MetaTitle,
                        dto.MetaDescription
                    },
                    actorUserId: actorUserId);

                // Chỉ dọn ảnh cũ sau khi service cập nhật thành công.
                // Helper sẽ kiểm tra DB trước khi xóa tệp vật lý.
                if (!string.IsNullOrWhiteSpace(uploadedThumbnailUrl) &&
                    !string.Equals(
                        oldThumbnailUrl,
                        uploadedThumbnailUrl,
                        StringComparison.OrdinalIgnoreCase))
                {
                    await TryDeleteManagedThumbnailIfUnreferencedAsync(
                        oldThumbnailUrl);
                }

                TempData["Success"] = "Đã cập nhật bài viết thành công.";
                return RedirectToAction(nameof(Index));
            }
            catch (InvalidDataException ex)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                _logger.LogWarning(
                    ex,
                    "Ảnh đại diện không hợp lệ khi sửa tin tức. ArticleId: {ArticleId}",
                    id);

                ModelState.AddModelError(
                    nameof(model.ThumbnailFile),
                    ex.Message);
            }
            catch (ArgumentException ex)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                _logger.LogWarning(
                    ex,
                    "Dữ liệu cập nhật tin tức không hợp lệ. ArticleId: {ArticleId}",
                    id);

                ModelState.AddModelError(string.Empty, ex.Message);
            }
            catch (DbUpdateException ex)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                _logger.LogError(
                    ex,
                    "Lỗi cơ sở dữ liệu khi cập nhật tin tức. ArticleId: {ArticleId}",
                    id);

                ModelState.AddModelError(
                    string.Empty,
                    "Không thể lưu thay đổi. Có thể dữ liệu đã bị thay đổi hoặc bị trùng. Vui lòng kiểm tra và thử lại.");
            }
            catch (OperationCanceledException)
                when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                throw;
            }
            catch (Exception ex)
            {
                await TryDeleteManagedThumbnailIfUnreferencedAsync(
                    uploadedThumbnailUrl);

                _logger.LogError(
                    ex,
                    "Lỗi không xác định khi cập nhật tin tức. ArticleId: {ArticleId}",
                    id);

                ModelState.AddModelError(
                    string.Empty,
                    "Đã xảy ra lỗi khi cập nhật bài viết. Vui lòng thử lại.");
            }

            await LoadCategoriesAsync();
            return View(model);
        }

        // =========================================================
        // XÓA MỀM TIN TỨC
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Policy = "Permission:News.Delete")]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                TempData["Error"] = "ID bài viết không hợp lệ.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                // Xác minh lại tài khoản từ claims và cơ sở dữ liệu.
                // Không chỉ dựa vào thông tin role có trong cookie/token.
                var actorUserId = await GetActorUserIdAsync();

                if (actorUserId == null)
                {
                    _logger.LogWarning(
                        "Từ chối xóa tin do không xác định được tài khoản Admin/Staff. ArticleId: {ArticleId}",
                        id);

                    TempData["Error"] =
                        "Phiên đăng nhập không hợp lệ hoặc bạn không có quyền xóa tin tức.";

                    return RedirectToAction(nameof(Index));
                }

                // Lấy thông tin cũ để ghi nhật ký; không thay đổi logic xóa của service.
                object? articleBeforeDelete = null;
                string? articleTitleBeforeDelete = null;
                string? articleIdBeforeDelete = null;

                try
                {
                    var articleSnapshot = await _db.NewsArticles
                        .AsNoTracking()
                        .Where(x => x.Id == id.Trim() && !x.IsDeleted)
                        .Select(x => new
                        {
                            x.Id,
                            x.Title,
                            x.Slug,
                            x.CategoryId,
                            x.Status,
                            x.IsFeatured,
                            x.ThumbnailUrl
                        })
                        .FirstOrDefaultAsync(HttpContext.RequestAborted);

                    articleBeforeDelete = articleSnapshot;
                    articleTitleBeforeDelete = articleSnapshot?.Title;
                    articleIdBeforeDelete = articleSnapshot?.Id;
                }
                catch (Exception logSnapshotException)
                {
                    // Không để việc lấy dữ liệu phục vụ audit cản trở thao tác xóa.
                    _logger.LogWarning(
                        logSnapshotException,
                        "Không thể lấy thông tin cũ để ghi ActivityLog khi xóa tin. ArticleId: {ArticleId}",
                        id);
                }

                // Giữ chữ ký tương thích với INewsService hiện tại.
                var deleted = await _newsService.SoftDeleteAsync(id.Trim());

                if (deleted)
                {
                    await LogActivitySafelyAsync(
                        action: "Delete",
                        entityType: "NewsArticle",
                        entityId: articleIdBeforeDelete ?? id.Trim(),
                        entityName: articleTitleBeforeDelete,
                        oldValues: articleBeforeDelete,
                        newValues: new { IsDeleted = true },
                        actorUserId: actorUserId);

                    TempData["Success"] =
                        "Đã chuyển bài viết vào trạng thái xóa mềm.";
                }
                else
                {
                    TempData["Error"] =
                        "Không tìm thấy bài viết hoặc bài viết đã bị xóa.";
                }
            }
            catch (OperationCanceledException)
                when (HttpContext.RequestAborted.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi xóa mềm tin tức. ArticleId: {ArticleId}",
                    id);

                TempData["Error"] =
                    "Không thể xóa bài viết. Vui lòng thử lại.";
            }

            return RedirectToAction(nameof(Index));
        }

        // =========================================================
        // UPLOAD ẢNH ĐẠI DIỆN
        // =========================================================

        /// <summary>
        /// Lưu ảnh vào wwwroot/uploads/news với tên ngẫu nhiên.
        /// Kiểm tra kích thước và chữ ký tệp.
        /// Đây là kiểm tra ban đầu, không thay thế giải mã ảnh thực sự.
        /// </summary>
        private async Task<string?> SaveThumbnailAsync(
            IFormFile? file,
            CancellationToken cancellationToken)
        {
            if (file == null)
                return null;

            if (file.Length <= 0)
                throw new InvalidDataException("Tệp ảnh không có dữ liệu.");

            if (file.Length > MaxThumbnailBytes)
            {
                throw new InvalidDataException(
                    "Ảnh đại diện không được vượt quá 5 MB.");
            }

            byte[] header = new byte[12];
            string extension;

            await using (var input = file.OpenReadStream())
            {
                int totalRead = 0;

                while (totalRead < header.Length)
                {
                    int read = await input.ReadAsync(
                        header.AsMemory(
                            totalRead,
                            header.Length - totalRead),
                        cancellationToken);

                    if (read == 0)
                        break;

                    totalRead += read;
                }

                bool isJpeg =
                    totalRead >= 3 &&
                    header[0] == 0xFF &&
                    header[1] == 0xD8 &&
                    header[2] == 0xFF;

                bool isPng =
                    totalRead >= 8 &&
                    header[0] == 0x89 &&
                    header[1] == 0x50 &&
                    header[2] == 0x4E &&
                    header[3] == 0x47 &&
                    header[4] == 0x0D &&
                    header[5] == 0x0A &&
                    header[6] == 0x1A &&
                    header[7] == 0x0A;

                bool isWebp =
                    totalRead >= 12 &&
                    header[0] == (byte)'R' &&
                    header[1] == (byte)'I' &&
                    header[2] == (byte)'F' &&
                    header[3] == (byte)'F' &&
                    header[8] == (byte)'W' &&
                    header[9] == (byte)'E' &&
                    header[10] == (byte)'B' &&
                    header[11] == (byte)'P';

                if (isJpeg)
                    extension = ".jpg";
                else if (isPng)
                    extension = ".png";
                else if (isWebp)
                    extension = ".webp";
                else
                {
                    throw new InvalidDataException(
                        "Tệp tải lên không phải ảnh JPEG, PNG hoặc WebP hợp lệ.");
                }
            }

            string webRoot = GetWebRootPath();
            string uploadDirectory = Path.Combine(
                webRoot,
                "uploads",
                "news");

            Directory.CreateDirectory(uploadDirectory);

            string fileName = $"{Guid.NewGuid():N}{extension}";
            string fullPath = Path.Combine(uploadDirectory, fileName);

            try
            {
                await using var source = file.OpenReadStream();

                await using var destination = new FileStream(
                    fullPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    options: FileOptions.Asynchronous);

                await source.CopyToAsync(
                    destination,
                    cancellationToken);

                await destination.FlushAsync(cancellationToken);
            }
            catch
            {
                TryDeletePhysicalFile(fullPath);
                throw;
            }

            return $"{ManagedThumbnailPrefix}{fileName}";
        }


        // =========================================================
        // UPLOAD ẢNH TRONG NỘI DUNG CKEDITOR
        // POST: /NewsManagement/UploadContentImage
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxContentImageRequestBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxContentImageRequestBytes)]
        [Authorize(Policy = "Permission:News.ContentImage.Upload")]
        public async Task<IActionResult> UploadContentImage(
            IFormFile? upload,
            CancellationToken cancellationToken)
        {
            if (upload == null || upload.Length <= 0)
            {
                return BadRequest(new
                {
                    error = new { message = "Vui lòng chọn ảnh cần tải lên." }
                });
            }

            const long maxBytes = MaxContentImageBytes;

            if (upload.Length > maxBytes)
            {
                return BadRequest(new
                {
                    error = new { message = "Ảnh không được vượt quá 5 MB." }
                });
            }

            var actorUserId = await GetActorUserIdAsync();

            if (actorUserId == null)
            {
                return Unauthorized(new
                {
                    error = new { message = "Phiên đăng nhập không hợp lệ." }
                });
            }

            string? savedFilePath = null;

            try
            {
                byte[] header = new byte[12];
                string extension;

                await using (var stream = upload.OpenReadStream())
                {
                    int totalRead = 0;

                    while (totalRead < header.Length)
                    {
                        int read = await stream.ReadAsync(
                            header.AsMemory(totalRead, header.Length - totalRead),
                            cancellationToken);

                        if (read == 0)
                            break;

                        totalRead += read;
                    }

                    bool isJpeg =
                        totalRead >= 3 &&
                        header[0] == 0xFF &&
                        header[1] == 0xD8 &&
                        header[2] == 0xFF;

                    bool isPng =
                        totalRead >= 8 &&
                        header[0] == 0x89 &&
                        header[1] == 0x50 &&
                        header[2] == 0x4E &&
                        header[3] == 0x47 &&
                        header[4] == 0x0D &&
                        header[5] == 0x0A &&
                        header[6] == 0x1A &&
                        header[7] == 0x0A;

                    bool isWebp =
                        totalRead >= 12 &&
                        header[0] == (byte)'R' &&
                        header[1] == (byte)'I' &&
                        header[2] == (byte)'F' &&
                        header[3] == (byte)'F' &&
                        header[8] == (byte)'W' &&
                        header[9] == (byte)'E' &&
                        header[10] == (byte)'B' &&
                        header[11] == (byte)'P';

                    if (isJpeg)
                        extension = ".jpg";
                    else if (isPng)
                        extension = ".png";
                    else if (isWebp)
                        extension = ".webp";
                    else
                    {
                        return BadRequest(new
                        {
                            error = new
                            {
                                message = "Chỉ chấp nhận ảnh JPEG, PNG hoặc WebP."
                            }
                        });
                    }
                }

                string uploadDirectory = Path.Combine(
                    GetWebRootPath(),
                    "uploads",
                    "news",
                    "content");

                Directory.CreateDirectory(uploadDirectory);

                string fileName = $"{Guid.NewGuid():N}{extension}";
                savedFilePath = Path.Combine(uploadDirectory, fileName);

                await using (var source = upload.OpenReadStream())
                await using (var destination = new FileStream(
                    savedFilePath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    options: FileOptions.Asynchronous))
                {
                    await source.CopyToAsync(destination, cancellationToken);
                }

                string imageUrl = Url.Content(
                    $"~/uploads/news/content/{fileName}")!;

                await LogActivitySafelyAsync(
                    action: "UploadContentImage",
                    entityType: "NewsContentImage",
                    entityId: fileName,
                    entityName: fileName,
                    oldValues: null,
                    newValues: new
                    {
                        Url = imageUrl,
                        SizeBytes = upload.Length,
                        Extension = extension
                    },
                    actorUserId: actorUserId);

                // Quill upload adapter đọc trường "url" trong phản hồi JSON.
                return Ok(new
                {
                    url = imageUrl
                });
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                if (savedFilePath != null)
                    TryDeletePhysicalFile(savedFilePath);

                throw;
            }
            catch (Exception ex)
            {
                if (savedFilePath != null)
                    TryDeletePhysicalFile(savedFilePath);

                _logger.LogError(ex, "Không thể upload ảnh trong nội dung bài viết.");

                return StatusCode(500, new
                {
                    error = new
                    {
                        message = "Không thể tải ảnh lên. Vui lòng thử lại."
                    }
                });
            }
        }



        // =========================================================
        // DỌN ẢNH AN TOÀN
        // =========================================================

        /// <summary>
        /// Chỉ xóa ảnh do module tin tức quản lý.
        /// Trước khi xóa, kiểm tra xem còn bản ghi nào tham chiếu hay không.
        /// Nếu truy vấn DB thất bại thì giữ lại tệp.
        /// </summary>
        private async Task TryDeleteManagedThumbnailIfUnreferencedAsync(
            string? thumbnailUrl)
        {
            if (!TryGetManagedThumbnailPath(
                thumbnailUrl,
                out string fullPath))
            {
                return;
            }

            try
            {
                bool isReferenced = await _db.NewsArticles
                    .AsNoTracking()
                    .AnyAsync(
                        article => article.ThumbnailUrl == thumbnailUrl,
                        CancellationToken.None);

                if (isReferenced)
                {
                    _logger.LogInformation(
                        "Giữ ảnh vì vẫn có bài viết tham chiếu. ThumbnailUrl: {ThumbnailUrl}",
                        thumbnailUrl);

                    return;
                }

                TryDeletePhysicalFile(fullPath);
            }
            catch (Exception ex)
            {
                // Fail-safe: không xóa nếu không xác minh được trạng thái DB.
                _logger.LogWarning(
                    ex,
                    "Không thể xác minh ảnh còn được sử dụng hay không. Giữ lại tệp. ThumbnailUrl: {ThumbnailUrl}",
                    thumbnailUrl);
            }
        }

        private bool TryGetManagedThumbnailPath(
            string? thumbnailUrl,
            out string fullPath)
        {
            fullPath = string.Empty;

            if (string.IsNullOrWhiteSpace(thumbnailUrl))
                return false;

            if (!thumbnailUrl.StartsWith(
                ManagedThumbnailPrefix,
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string fileName =
                thumbnailUrl[ManagedThumbnailPrefix.Length..];

            if (string.IsNullOrWhiteSpace(fileName) ||
                !string.Equals(
                    fileName,
                    Path.GetFileName(fileName),
                    StringComparison.Ordinal) ||
                fileName.Contains('/') ||
                fileName.Contains('\\') ||
                fileName.Contains(':'))
            {
                return false;
            }

            string extension = Path.GetExtension(fileName);

            if (!string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".webp", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string uploadDirectory = Path.GetFullPath(
                Path.Combine(
                    GetWebRootPath(),
                    "uploads",
                    "news"));

            string candidatePath = Path.GetFullPath(
                Path.Combine(uploadDirectory, fileName));

            string directoryPrefix =
                uploadDirectory.TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            if (!candidatePath.StartsWith(
                directoryPrefix,
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            fullPath = candidatePath;
            return true;
        }

        private string GetWebRootPath()
        {
            return string.IsNullOrWhiteSpace(_environment.WebRootPath)
                ? Path.Combine(_environment.ContentRootPath, "wwwroot")
                : _environment.WebRootPath;
        }

        private void TryDeletePhysicalFile(string fullPath)
        {
            try
            {
                if (System.IO.File.Exists(fullPath))
                    System.IO.File.Delete(fullPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Không thể dọn tệp ảnh tin tức: {FilePath}",
                    fullPath);
            }
        }

        // =========================================================
        // HÀM HỖ TRỢ
        // =========================================================

        /// <summary>
        /// Ghi nhật ký thao tác quản trị. Lỗi ActivityLogs không được làm
        /// ảnh hưởng đến nghiệp vụ chính; không dùng RequestAborted cho bước ghi log.
        /// </summary>
        private async Task LogActivitySafelyAsync(
            string action,
            string entityType,
            string? entityId,
            string? entityName,
            object? oldValues,
            object? newValues,
            string? actorUserId = null)
        {
            try
            {
                var resolvedUserId = actorUserId
                    ?? User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub")
                    ?? User.FindFirstValue("userId")
                    ?? User.FindFirstValue("UserId");

                await _activityLogService.LogAsync(new ActivityLogRequest
                {
                    UserId = resolvedUserId,
                    UserName = User.Identity?.Name,
                    FullName = User.FindFirstValue("FullName"),
                    UserRole = User.FindFirstValue(ClaimTypes.Role),
                    Action = action,
                    Module = "NewsManagement",
                    Description = $"{action} {entityType}: {entityName ?? entityId ?? "N/A"}",
                    EntityType = entityType,
                    EntityId = entityId,
                    EntityName = entityName,
                    OldValues = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
                    NewValues = newValues == null ? null : JsonSerializer.Serialize(newValues),
                    IsSuccess = true
                }, CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể ghi ActivityLog cho NewsManagement. Action: {Action}, EntityId: {EntityId}",
                    action,
                    entityId);
            }
        }

        private async Task LoadCategoriesAsync()
        {
            ViewBag.Categories =
                await _newsService.GetAdminCategoriesAsync();
        }

        private static string? NormalizeOptionalText(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? null
                : value.Trim();
        }

        /// <summary>
        /// Xác định tài khoản từ claims, sau đó kiểm tra lại trạng thái
        /// và vai trò trong cơ sở dữ liệu.
        /// </summary>
        private async Task<string?> GetActorUserIdAsync()
        {
            var candidateId =
                User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub")
                ?? User.FindFirstValue("userId")
                ?? User.FindFirstValue("UserId");

            if (!string.IsNullOrWhiteSpace(candidateId))
            {
                var userId = await _db.Users
                    .AsNoTracking()
                    .Where(u =>
                        u.Id == candidateId &&
                        u.IsActive &&
                        (u.Role == "Admin" || u.Role == "Staff"))
                    .Select(u => u.Id)
                    .FirstOrDefaultAsync(HttpContext.RequestAborted);

                if (userId != null)
                    return userId;
            }

            var email =
                User.FindFirstValue(ClaimTypes.Email)
                ?? User.FindFirstValue("email");

            if (string.IsNullOrWhiteSpace(email))
                return null;

            return await _db.Users
                .AsNoTracking()
                .Where(u =>
                    u.Email == email &&
                    u.IsActive &&
                    (u.Role == "Admin" || u.Role == "Staff"))
                .Select(u => u.Id)
                .FirstOrDefaultAsync(HttpContext.RequestAborted);
        }
    }
}