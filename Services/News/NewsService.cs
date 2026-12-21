
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Ganss.Xss;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.DTOs.News;
using ThuVienDienTuApi.Models.News;

namespace ThuVienDienTuApi.Services.News
{
    public sealed class NewsService : INewsService
    {
        private readonly AppDbContext _db;

        public NewsService(AppDbContext db)
        {
            _db = db;
        }

        // =========================================================
        // PUBLIC ARTICLES
        // =========================================================

        public async Task<NewsPagedResultDto<NewsArticleDto>>
            GetPublicArticlesAsync(
                int page,
                int pageSize,
                string? categorySlug = null,
                string? keyword = null,
                bool? featured = null)
        {
            (page, pageSize) = NormalizePaging(page, pageSize);

            var now = DateTime.UtcNow;

            var query = _db.NewsArticles
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    x.Status == NewsArticleStatus.Published &&
                    x.PublishedAt != null &&
                    x.PublishedAt <= now &&
                    x.Category != null &&
                    !x.Category.IsDeleted &&
                    x.Category.IsActive);

            if (!string.IsNullOrWhiteSpace(categorySlug))
            {
                var normalizedCategorySlug = categorySlug.Trim();

                query = query.Where(x =>
                    x.Category!.Slug == normalizedCategorySlug);
            }

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var term = keyword.Trim();

                query = query.Where(x =>
                    x.Title.Contains(term) ||
                    (x.Summary != null && x.Summary.Contains(term)));
            }

            if (featured.HasValue)
            {
                query = query.Where(x =>
                    x.IsFeatured == featured.Value);
            }

            var totalItems = await query.CountAsync();

            var items = await query
                .OrderByDescending(x => x.PublishedAt)
                .ThenByDescending(x => x.CreatedAt)
                .ThenBy(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new NewsArticleDto
                {
                    Id = x.Id,
                    Title = x.Title,
                    Slug = x.Slug,
                    Summary = x.Summary,

                    // Danh sách không cần trả toàn bộ nội dung.
                    Content = string.Empty,

                    ThumbnailUrl = x.ThumbnailUrl,
                    CategoryId = x.CategoryId,
                    CategoryName = x.Category!.Name,
                    CategorySlug = x.Category.Slug,
                    Status = x.Status,
                    IsFeatured = x.IsFeatured,

                    AuthorName = x.AuthorId == null
                        ? null
                        : _db.Users
                            .Where(u => u.Id == x.AuthorId)
                            .Select(u => u.FullName)
                            .FirstOrDefault(),

                    PublishedByName = x.PublishedBy == null
                        ? null
                        : _db.Users
                            .Where(u => u.Id == x.PublishedBy)
                            .Select(u => u.FullName)
                            .FirstOrDefault(),

                    PublishedAt = x.PublishedAt,
                    ViewCount = x.ViewCount,
                    MetaTitle = x.MetaTitle,
                    MetaDescription = x.MetaDescription,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync();

            return new NewsPagedResultDto<NewsArticleDto>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems
            };
        }

        public async Task<NewsArticleDto?> GetPublicArticleBySlugAsync(
            string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return null;

            var now = DateTime.UtcNow;
            var normalizedSlug = slug.Trim();

            return await _db.NewsArticles
                .AsNoTracking()
                .Where(x =>
                    x.Slug == normalizedSlug &&
                    !x.IsDeleted &&
                    x.Status == NewsArticleStatus.Published &&
                    x.PublishedAt != null &&
                    x.PublishedAt <= now &&
                    x.Category != null &&
                    !x.Category.IsDeleted &&
                    x.Category.IsActive)
                .Select(x => new NewsArticleDto
                {
                    Id = x.Id,
                    Title = x.Title,
                    Slug = x.Slug,
                    Summary = x.Summary,

                    // Trang chi tiết được phép nhận nội dung đầy đủ.
                    Content = x.Content,

                    ThumbnailUrl = x.ThumbnailUrl,
                    CategoryId = x.CategoryId,
                    CategoryName = x.Category!.Name,
                    CategorySlug = x.Category.Slug,
                    Status = x.Status,
                    IsFeatured = x.IsFeatured,

                    AuthorName = x.AuthorId == null
                        ? null
                        : _db.Users
                            .Where(u => u.Id == x.AuthorId)
                            .Select(u => u.FullName)
                            .FirstOrDefault(),

                    PublishedByName = x.PublishedBy == null
                        ? null
                        : _db.Users
                            .Where(u => u.Id == x.PublishedBy)
                            .Select(u => u.FullName)
                            .FirstOrDefault(),

                    PublishedAt = x.PublishedAt,
                    ViewCount = x.ViewCount,
                    MetaTitle = x.MetaTitle,
                    MetaDescription = x.MetaDescription,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync();
        }

        // =========================================================
        // ADMIN ARTICLES
        // =========================================================

        public async Task<NewsPagedResultDto<NewsArticleDto>>
            GetAdminArticlesAsync(
                int page,
                int pageSize,
                string? keyword = null,
                string? categoryId = null,
                string? status = null)
        {
            (page, pageSize) = NormalizePaging(page, pageSize);

            var query = _db.NewsArticles
                .AsNoTracking()
                .Where(x => !x.IsDeleted);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var term = keyword.Trim();

                query = query.Where(x =>
                    x.Title.Contains(term) ||
                    (x.Summary != null && x.Summary.Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(categoryId))
            {
                var normalizedCategoryId = categoryId.Trim();

                query = query.Where(x =>
                    x.CategoryId == normalizedCategoryId);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<NewsArticleStatus>(
                        status.Trim(),
                        true,
                        out var parsedStatus) ||
                    !Enum.IsDefined(
                        typeof(NewsArticleStatus),
                        parsedStatus))
                {
                    throw new ArgumentException(
                        "Trạng thái tin tức không hợp lệ.",
                        nameof(status));
                }

                query = query.Where(x =>
                    x.Status == parsedStatus);
            }

            var totalItems = await query.CountAsync();

            var items = await query
                .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt)
                .ThenBy(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new NewsArticleDto
                {
                    Id = x.Id,
                    Title = x.Title,
                    Slug = x.Slug,
                    Summary = x.Summary,

                    // Danh sách quản trị cũng không cần tải nội dung.
                    Content = string.Empty,

                    ThumbnailUrl = x.ThumbnailUrl,
                    CategoryId = x.CategoryId,

                    CategoryName = x.Category != null
                        ? x.Category.Name
                        : string.Empty,

                    CategorySlug = x.Category != null
                        ? x.Category.Slug
                        : string.Empty,

                    Status = x.Status,
                    IsFeatured = x.IsFeatured,

                    AuthorName = x.AuthorId == null
                        ? null
                        : _db.Users
                            .Where(u => u.Id == x.AuthorId)
                            .Select(u => u.FullName)
                            .FirstOrDefault(),

                    PublishedByName = x.PublishedBy == null
                        ? null
                        : _db.Users
                            .Where(u => u.Id == x.PublishedBy)
                            .Select(u => u.FullName)
                            .FirstOrDefault(),

                    PublishedAt = x.PublishedAt,
                    ViewCount = x.ViewCount,
                    MetaTitle = x.MetaTitle,
                    MetaDescription = x.MetaDescription,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync();

            return new NewsPagedResultDto<NewsArticleDto>
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                TotalItems = totalItems
            };
        }

        public async Task<NewsArticleDto?> GetAdminArticleByIdAsync(
            string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            var normalizedId = id.Trim();

            return await _db.NewsArticles
                .AsNoTracking()
                .Where(x =>
                    x.Id == normalizedId &&
                    !x.IsDeleted)
                .Select(x => new NewsArticleDto
                {
                    Id = x.Id,
                    Title = x.Title,
                    Slug = x.Slug,
                    Summary = x.Summary,

                    // Màn hình biên tập cần nội dung đầy đủ.
                    Content = x.Content,

                    ThumbnailUrl = x.ThumbnailUrl,
                    CategoryId = x.CategoryId,

                    CategoryName = x.Category != null
                        ? x.Category.Name
                        : string.Empty,

                    CategorySlug = x.Category != null
                        ? x.Category.Slug
                        : string.Empty,

                    Status = x.Status,
                    IsFeatured = x.IsFeatured,

                    AuthorName = x.AuthorId == null
                        ? null
                        : _db.Users
                            .Where(u => u.Id == x.AuthorId)
                            .Select(u => u.FullName)
                            .FirstOrDefault(),

                    PublishedByName = x.PublishedBy == null
                        ? null
                        : _db.Users
                            .Where(u => u.Id == x.PublishedBy)
                            .Select(u => u.FullName)
                            .FirstOrDefault(),

                    PublishedAt = x.PublishedAt,
                    ViewCount = x.ViewCount,
                    MetaTitle = x.MetaTitle,
                    MetaDescription = x.MetaDescription,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .FirstOrDefaultAsync();
        }

        // =========================================================
        // CREATE
        // =========================================================

        public async Task<NewsArticleDto> CreateAsync(
            NewsArticleCreateDto dto,
            string actorUserId)
        {
            ArgumentNullException.ThrowIfNull(dto);

            ValidateStatus(dto.Status);
            await ValidateActorAsync(actorUserId);

            var title = dto.Title?.Trim();

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new ArgumentException(
                    "Vui lòng nhập tiêu đề tin.");
            }

            if (title.Length > 300)
            {
                throw new ArgumentException(
                    "Tiêu đề không được vượt quá 300 ký tự.");
            }

            if (string.IsNullOrWhiteSpace(dto.Content))
            {
                throw new ArgumentException(
                    "Vui lòng nhập nội dung tin.");
            }

            if (dto.Content.Length > 1_000_000)
            {
                throw new ArgumentException(
                    "Nội dung tin không được vượt quá 1.000.000 ký tự.");
            }

            var category = await GetValidCategoryAsync(
                dto.CategoryId,
                requireActive: true);

            var now = DateTime.UtcNow;

            var slug = await CreateUniqueSlugAsync(
                string.IsNullOrWhiteSpace(dto.Slug)
                    ? title
                    : dto.Slug,
                excludeArticleId: null);

            var article = new NewsArticle
            {
                Id = Guid.NewGuid().ToString(),
                Title = title,
                Slug = slug,
                Summary = NormalizeOptionalText(dto.Summary),
                Content = SanitizeContent(dto.Content),
                ThumbnailUrl = NormalizeOptionalText(dto.ThumbnailUrl),
                CategoryId = category.Id,
                Status = dto.Status,
                IsFeatured = dto.IsFeatured,
                AuthorId = actorUserId,
                MetaTitle = NormalizeOptionalText(dto.MetaTitle),
                MetaDescription = NormalizeOptionalText(dto.MetaDescription),
                CreatedAt = now
            };

            if (article.Status == NewsArticleStatus.Published)
            {
                article.PublishedAt = now;
                article.PublishedBy = actorUserId;
            }

            _db.NewsArticles.Add(article);

            await _db.SaveChangesAsync();

            return await GetAdminArticleByIdAsync(article.Id)
                ?? throw new InvalidOperationException(
                    "Không thể đọc lại tin tức vừa tạo.");
        }

        // =========================================================
        // UPDATE
        // =========================================================

        public async Task<NewsArticleDto?> UpdateAsync(
            string id,
            NewsArticleUpdateDto dto,
            string actorUserId)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;

            ArgumentNullException.ThrowIfNull(dto);

            ValidateStatus(dto.Status);
            await ValidateActorAsync(actorUserId);

            var normalizedId = id.Trim();

            var article = await _db.NewsArticles
                .FirstOrDefaultAsync(x =>
                    x.Id == normalizedId &&
                    !x.IsDeleted);

            if (article == null)
                return null;

            var title = dto.Title?.Trim();

            if (string.IsNullOrWhiteSpace(title))
            {
                throw new ArgumentException(
                    "Vui lòng nhập tiêu đề tin.");
            }

            if (title.Length > 300)
            {
                throw new ArgumentException(
                    "Tiêu đề không được vượt quá 300 ký tự.");
            }

            if (string.IsNullOrWhiteSpace(dto.Content))
            {
                throw new ArgumentException(
                    "Vui lòng nhập nội dung tin.");
            }

            if (dto.Content.Length > 1_000_000)
            {
                throw new ArgumentException(
                    "Nội dung tin không được vượt quá 1.000.000 ký tự.");
            }

            var category = await GetValidCategoryAsync(
                dto.CategoryId,
                requireActive: true);

            var previousStatus = article.Status;
            var now = DateTime.UtcNow;

            var newSlug = await CreateUniqueSlugAsync(
                string.IsNullOrWhiteSpace(dto.Slug)
                    ? title
                    : dto.Slug,
                excludeArticleId: article.Id);

            article.Title = title;
            article.Slug = newSlug;
            article.Summary = NormalizeOptionalText(dto.Summary);
            article.Content = SanitizeContent(dto.Content);
            article.ThumbnailUrl =
                NormalizeOptionalText(dto.ThumbnailUrl);
            article.CategoryId = category.Id;
            article.IsFeatured = dto.IsFeatured;
            article.MetaTitle = NormalizeOptionalText(dto.MetaTitle);
            article.MetaDescription =
                NormalizeOptionalText(dto.MetaDescription);
            article.Status = dto.Status;
            article.UpdatedAt = now;

            if (article.Status == NewsArticleStatus.Published)
            {
                // Chỉ thiết lập lại thời điểm xuất bản khi chuyển
                // từ trạng thái khác sang Published.
                if (previousStatus != NewsArticleStatus.Published ||
                    article.PublishedAt == null)
                {
                    article.PublishedAt = now;
                }

                article.PublishedBy = actorUserId;
            }

            await _db.SaveChangesAsync();

            return await GetAdminArticleByIdAsync(article.Id);
        }

        // =========================================================
        // SOFT DELETE
        // =========================================================

        public async Task<bool> SoftDeleteAsync(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return false;
            }

            var normalizedId = id.Trim();

            var article = await _db.NewsArticles
                .FirstOrDefaultAsync(x =>
                    x.Id == normalizedId &&
                    !x.IsDeleted);

            if (article == null)
            {
                return false;
            }

            var now = DateTime.UtcNow;

            article.IsDeleted = true;
            article.DeletedAt = now;
            article.UpdatedAt = now;

            await _db.SaveChangesAsync();

            return true;
        }

        // =========================================================
        // VIEWS
        // =========================================================

        public async Task<bool> IncrementViewCountAsync(string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
                return false;

            var now = DateTime.UtcNow;
            var normalizedSlug = slug.Trim();

            var affected = await _db.NewsArticles
                .Where(x =>
                    x.Slug == normalizedSlug &&
                    !x.IsDeleted &&
                    x.Status == NewsArticleStatus.Published &&
                    x.PublishedAt != null &&
                    x.PublishedAt <= now &&
                    x.Category != null &&
                    !x.Category.IsDeleted &&
                    x.Category.IsActive)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        x => x.ViewCount,
                        x => x.ViewCount + 1));

            return affected > 0;
        }

        // =========================================================
        // CATEGORIES
        // =========================================================

        public async Task<IReadOnlyList<NewsCategoryDto>>
            GetPublicCategoriesAsync()
        {
            var now = DateTime.UtcNow;

            return await _db.NewsCategories
                .AsNoTracking()
                .Where(x =>
                    !x.IsDeleted &&
                    x.IsActive &&
                    x.Articles.Any(a =>
                        !a.IsDeleted &&
                        a.Status == NewsArticleStatus.Published &&
                        a.PublishedAt != null &&
                        a.PublishedAt <= now &&
                        a.Category.IsActive &&
                        !a.Category.IsDeleted))
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => new NewsCategoryDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Slug = x.Slug,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,

                    ArticleCount = x.Articles.Count(a =>
                        !a.IsDeleted &&
                        a.Status == NewsArticleStatus.Published &&
                        a.PublishedAt != null &&
                        a.PublishedAt <= now),

                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync();
        }

        public async Task<IReadOnlyList<NewsCategoryDto>>
            GetAdminCategoriesAsync()
        {
            return await _db.NewsCategories
                .AsNoTracking()
                .Where(x => !x.IsDeleted)
                .OrderBy(x => x.SortOrder)
                .ThenBy(x => x.Name)
                .Select(x => new NewsCategoryDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Slug = x.Slug,
                    Description = x.Description,
                    SortOrder = x.SortOrder,
                    IsActive = x.IsActive,
                    ArticleCount = x.Articles.Count(a => !a.IsDeleted),
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync();
        }

        // =========================================================
        // HELPERS
        // =========================================================

        private static (int Page, int PageSize) NormalizePaging(
            int page,
            int pageSize)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);

            return (page, pageSize);
        }

        private static void ValidateStatus(NewsArticleStatus status)
        {
            if (!Enum.IsDefined(typeof(NewsArticleStatus), status))
            {
                throw new ArgumentException(
                    "Trạng thái tin tức không hợp lệ.",
                    nameof(status));
            }
        }

        private static void EnsureActor(string actorUserId)
        {
            if (string.IsNullOrWhiteSpace(actorUserId))
            {
                throw new ArgumentException(
                    "Không xác định được tài khoản thực hiện thao tác.",
                    nameof(actorUserId));
            }
        }

        private async Task ValidateActorAsync(string actorUserId)
        {
            EnsureActor(actorUserId);

            var isValidActor = await _db.Users
                .AsNoTracking()
                .AnyAsync(u =>
                    u.Id == actorUserId &&
                    u.IsActive &&
                    (u.Role == "Admin" || u.Role == "Staff"));

            if (!isValidActor)
            {
                throw new ArgumentException(
                    "Tài khoản thực hiện thao tác không hợp lệ " +
                    "hoặc không có quyền quản lý tin tức.");
            }
        }

        private async Task<NewsCategory> GetValidCategoryAsync(
            string categoryId,
            bool requireActive)
        {
            if (string.IsNullOrWhiteSpace(categoryId))
            {
                throw new ArgumentException(
                    "Vui lòng chọn danh mục tin.");
            }

            var normalizedId = categoryId.Trim();

            var category = await _db.NewsCategories
                .FirstOrDefaultAsync(x =>
                    x.Id == normalizedId &&
                    !x.IsDeleted &&
                    (!requireActive || x.IsActive));

            if (category == null)
            {
                throw new ArgumentException(
                    "Danh mục không tồn tại, đã bị xóa " +
                    "hoặc đang ngừng hoạt động.");
            }

            return category;
        }

        private async Task<string> CreateUniqueSlugAsync(
            string? input,
            string? excludeArticleId)
        {
            var baseSlug = Slugify(input);

            if (string.IsNullOrWhiteSpace(baseSlug))
                baseSlug = "tin-tuc";

            const int maxLength = 350;

            if (baseSlug.Length > maxLength)
            {
                baseSlug = baseSlug[..maxLength].Trim('-');
            }

            var candidate = baseSlug;
            var suffix = 2;

            while (await _db.NewsArticles.AnyAsync(x =>
                x.Slug == candidate &&
                x.Id != excludeArticleId))
            {
                var suffixText = "-" + suffix.ToString(
                    CultureInfo.InvariantCulture);

                var allowedBaseLength =
                    maxLength - suffixText.Length;

                var shortenedBase =
                    baseSlug.Length > allowedBaseLength
                        ? baseSlug[..allowedBaseLength].TrimEnd('-')
                        : baseSlug;

                candidate = shortenedBase + suffixText;
                suffix++;
            }

            return candidate;
        }

        private static string Slugify(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            var normalized = value.Trim()
                .ToLowerInvariant()
                .Replace('đ', 'd');

            var decomposed =
                normalized.Normalize(NormalizationForm.FormD);

            var builder = new StringBuilder(decomposed.Length);
            var previousWasDash = false;

            foreach (var c in decomposed)
            {
                var category =
                    CharUnicodeInfo.GetUnicodeCategory(c);

                if (category == UnicodeCategory.NonSpacingMark ||
                    category == UnicodeCategory.SpacingCombiningMark ||
                    category == UnicodeCategory.EnclosingMark)
                {
                    continue;
                }

                if (char.IsLetterOrDigit(c))
                {
                    builder.Append(c);
                    previousWasDash = false;
                }
                else if (!previousWasDash && builder.Length > 0)
                {
                    builder.Append('-');
                    previousWasDash = true;
                }
            }

            return builder.ToString().Trim('-');
        }


        /// <summary>
        /// Làm sạch HTML do Quill tạo ra trước khi lưu vào cơ sở dữ liệu.
        /// Giữ lại định dạng căn lề và kích thước ảnh cần thiết,
        /// đồng thời không cho phép script, iframe hoặc CSS tùy ý.
        /// </summary>
        private static string SanitizeContent(string? content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return string.Empty;

            var sanitizer = new HtmlSanitizer();

            // Chỉ cho phép các thẻ phục vụ nội dung bài viết.
            sanitizer.AllowedTags.Clear();
            sanitizer.AllowedTags.UnionWith(new[]
            {
                "p", "br", "hr", "h1", "h2", "h3", "h4", "h5", "h6",
                "strong", "b", "em", "i", "u", "s", "blockquote",
                "ul", "ol", "li", "a", "img", "figure", "figcaption",
                "table", "thead", "tbody", "tr", "th", "td",
                "pre", "code", "sub", "sup", "span", "div"
            });

            sanitizer.AllowedAttributes.Clear();
            sanitizer.AllowedAttributes.UnionWith(new[]
            {
                "href", "src", "alt", "title", "class", "style", "target",
                "rel", "width", "height", "colspan", "rowspan"
            });

            // HtmlSanitizer cần cho phép rõ ràng các class Quill sử dụng.
            // Nếu chỉ cho phép thuộc tính "class", một số cấu hình vẫn loại
            // bỏ giá trị class khi sanitize, làm mất căn lề sau khi lưu.
            sanitizer.AllowedClasses.Clear();
            sanitizer.AllowedClasses.UnionWith(new[]
            {
                "ql-align-center",
                "ql-align-right",
                "ql-align-justify",
                "ql-direction-rtl",
                "ql-indent-1",
                "ql-indent-2",
                "ql-indent-3",
                "ql-indent-4",
                "ql-indent-5",
                "ql-indent-6",
                "ql-indent-7",
                "ql-indent-8",
                "ql-indent-9"
            });

            // Quill dùng class ql-align-center/right/justify để căn lề.
            // Cho phép các thuộc tính CSS định dạng nội dung thường dùng.
            sanitizer.AllowedCssProperties.Clear();
            sanitizer.AllowedCssProperties.UnionWith(new[]
            {
                "text-align",
                "width",
                "height",
                "max-width",
                "margin",
                "margin-left",
                "margin-right",
                "display",
                "float"
            });

            sanitizer.AllowedSchemes.Clear();
            sanitizer.AllowedSchemes.UnionWith(new[]
            {
                "http", "https", "mailto"
            });

            return sanitizer.Sanitize(content).Trim();
        }

        private static string? NormalizeOptionalText(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            return value.Trim();
        }
    }
}
