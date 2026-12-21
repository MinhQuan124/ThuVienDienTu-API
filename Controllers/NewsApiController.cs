
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using ThuVienDienTuApi.Models.DTOs.News;
using ThuVienDienTuApi.Services.News;

namespace ThuVienDienTuApi.Controllers
{
    /// <summary>
    /// API công khai phục vụ frontend Thư viện điện tử tỉnh Phú Thọ.
    /// Chỉ cung cấp tin tức được phép xuất bản.
    /// </summary>
    [ApiController]
    [Route("api/news")]
    [AllowAnonymous]
    [Produces("application/json")]
    public sealed class NewsApiController : ControllerBase
    {
        private const int DefaultPageSize = 12;
        private const int MaxPageSize = 100;
        private const int MaxKeywordLength = 200;
        private const int MaxSlugLength = 300;

        private readonly INewsService _newsService;
        private readonly ILogger<NewsApiController> _logger;
        private readonly IConfiguration _configuration;

        public NewsApiController(
            INewsService newsService,
            ILogger<NewsApiController> logger,
            IConfiguration configuration)
        {
            _newsService = newsService;
            _logger = logger;
            _configuration = configuration;
        }

        // =========================================================
        // GET: /api/news
        // Danh sách tin tức công khai
        // =========================================================

        /// <summary>
        /// Lấy danh sách tin đã xuất bản.
        /// Hỗ trợ phân trang, tìm kiếm, lọc danh mục và tin nổi bật.
        /// ThumbnailUrl được chuẩn hóa thành URL tuyệt đối.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(
            typeof(NewsPagedResultDto<NewsArticleDto>),
            StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<NewsPagedResultDto<NewsArticleDto>>>
            GetNews(
                [FromQuery] int page = 1,
                [FromQuery] int pageSize = DefaultPageSize,
                [FromQuery] string? categorySlug = null,
                [FromQuery] string? keyword = null,
                [FromQuery] bool? featured = null)
        {
            if (page < 1)
            {
                return BadRequest(new
                {
                    message = "Số trang phải lớn hơn hoặc bằng 1."
                });
            }

            if (pageSize < 1 || pageSize > MaxPageSize)
            {
                return BadRequest(new
                {
                    message = $"Kích thước trang phải từ 1 đến {MaxPageSize}."
                });
            }

            keyword = NormalizeOptionalText(keyword);
            categorySlug = NormalizeOptionalText(categorySlug);

            if (keyword?.Length > MaxKeywordLength)
            {
                return BadRequest(new
                {
                    message = $"Từ khóa không được vượt quá {MaxKeywordLength} ký tự."
                });
            }

            if (categorySlug?.Length > MaxSlugLength)
            {
                return BadRequest(new
                {
                    message = "Slug danh mục không hợp lệ."
                });
            }

            try
            {
                var result = await _newsService.GetPublicArticlesAsync(
                    page,
                    pageSize,
                    categorySlug,
                    keyword,
                    featured);

                if (result.Items != null)
                {
                    foreach (var article in result.Items)
                    {
                        article.ThumbnailUrl =
                            BuildAbsoluteUrl(article.ThumbnailUrl);
                    }
                }

                return Ok(result);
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
                    "Lỗi lấy danh sách tin tức. Page={Page}, PageSize={PageSize}",
                    page,
                    pageSize);

                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể tải danh sách tin tức.",
                    detail: "Đã xảy ra lỗi khi xử lý yêu cầu. Vui lòng thử lại sau.");
            }
        }

        // =========================================================
        // GET: /api/news/categories
        // Danh mục tin tức công khai
        // =========================================================

        [HttpGet("categories")]
        [ProducesResponseType(
            typeof(IReadOnlyList<NewsCategoryDto>),
            StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<IReadOnlyList<NewsCategoryDto>>>
            GetCategories()
        {
            try
            {
                var categories =
                    await _newsService.GetPublicCategoriesAsync();

                return Ok(categories);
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
                    "Lỗi lấy danh mục tin tức công khai.");

                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể tải danh mục tin tức.",
                    detail: "Đã xảy ra lỗi khi xử lý yêu cầu. Vui lòng thử lại sau.");
            }
        }

        // =========================================================
        // GET: /api/news/{slug}
        // Chi tiết tin tức
        // =========================================================

        [HttpGet("{slug}")]
        [ProducesResponseType(
            typeof(NewsArticleDto),
            StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<NewsArticleDto>>
            GetNewsBySlug([FromRoute] string slug)
        {
            slug = slug?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(slug) ||
                slug.Length > MaxSlugLength)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy tin tức."
                });
            }

            try
            {
                var article =
                    await _newsService.GetPublicArticleBySlugAsync(slug);

                if (article == null)
                {
                    return NotFound(new
                    {
                        message = "Tin tức không tồn tại hoặc chưa được xuất bản."
                    });
                }

                article.ThumbnailUrl =
                    BuildAbsoluteUrl(article.ThumbnailUrl);

                // Chuẩn hóa URL ảnh trong HTML nội dung bài viết.
                // Ví dụ: /uploads/news/image.jpg -> https://localhost:7095/uploads/news/image.jpg
                article.Content =
                    NormalizeContentImageUrls(article.Content);

                return Ok(article);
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
                    "Lỗi lấy chi tiết tin tức theo slug {Slug}.",
                    slug);

                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể tải chi tiết tin tức.",
                    detail: "Đã xảy ra lỗi khi xử lý yêu cầu. Vui lòng thử lại sau.");
            }
        }

        // =========================================================
        // POST: /api/news/{slug}/view
        // Ghi nhận lượt xem
        // =========================================================

        [HttpPost("{slug}/view")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> RecordView(
            [FromRoute] string slug)
        {
            slug = slug?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(slug) ||
                slug.Length > MaxSlugLength)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy tin tức."
                });
            }

            try
            {
                var recorded =
                    await _newsService.IncrementViewCountAsync(slug);

                if (!recorded)
                {
                    return NotFound(new
                    {
                        message = "Tin tức không tồn tại hoặc chưa được xuất bản."
                    });
                }

                return NoContent();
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
                    "Lỗi ghi nhận lượt xem tin tức {Slug}.",
                    slug);

                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể ghi nhận lượt xem.",
                    detail: "Đã xảy ra lỗi khi xử lý yêu cầu. Vui lòng thử lại sau.");
            }
        }

        // =========================================================
        // HELPERS
        // =========================================================

        /// <summary>
        /// Chuẩn hóa các thuộc tính src của ảnh trong HTML nội dung bài viết.
        /// Các URL tương đối được chuyển thành URL tuyệt đối của backend.
        /// URL HTTP/HTTPS, data URI, blob URI và URL protocol-relative được giữ nguyên.
        /// </summary>
        private string? NormalizeContentImageUrls(string? html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return html;
            }

            return Regex.Replace(
                html,
                @"(?<prefix>\bsrc\s*=\s*)(?<quote>[""'])(?<url>.*?)\k<quote>",
                match =>
                {
                    var rawUrl = WebUtility
                        .HtmlDecode(match.Groups["url"].Value)
                        .Trim();

                    if (string.IsNullOrWhiteSpace(rawUrl))
                    {
                        return match.Value;
                    }

                    // Giữ nguyên URL/data URI đặc biệt.
                    if (
                        rawUrl.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ||
                        rawUrl.StartsWith("blob:", StringComparison.OrdinalIgnoreCase) ||
                        rawUrl.StartsWith("#", StringComparison.Ordinal) ||
                        rawUrl.StartsWith("//", StringComparison.Ordinal)
                    )
                    {
                        return match.Value;
                    }

                    // Giữ nguyên URL tuyệt đối HTTP/HTTPS.
                    if (Uri.TryCreate(rawUrl, UriKind.Absolute, out var absoluteUri))
                    {
                        if (
                            absoluteUri.Scheme == Uri.UriSchemeHttp ||
                            absoluteUri.Scheme == Uri.UriSchemeHttps
                        )
                        {
                            return match.Value;
                        }

                        // Không tự sửa các scheme không phải HTTP/HTTPS.
                        return match.Value;
                    }

                    var absoluteUrl = BuildAbsoluteUrl(rawUrl);

                    if (string.IsNullOrWhiteSpace(absoluteUrl))
                    {
                        return match.Value;
                    }

                    var quote = match.Groups["quote"].Value;
                    var encodedUrl = WebUtility.HtmlEncode(absoluteUrl);

                    return
                        $"{match.Groups["prefix"].Value}" +
                        $"{quote}{encodedUrl}{quote}";
                },
                RegexOptions.IgnoreCase | RegexOptions.Singleline
            );
        }

        /// <summary>
        /// Chuyển đường dẫn ảnh tương đối thành URL tuyệt đối.
        /// Ưu tiên cấu hình News:PublicBaseUrl để ổn định khi triển khai
        /// sau reverse proxy; nếu chưa cấu hình thì dùng request hiện tại.
        /// </summary>
        private string? BuildAbsoluteUrl(string? imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
            {
                return null;
            }

            imagePath = imagePath.Trim();

            // Không viết lại URL HTTP/HTTPS đã đầy đủ.
            if (Uri.TryCreate(
                    imagePath,
                    UriKind.Absolute,
                    out var absoluteUri))
            {
                if (absoluteUri.Scheme == Uri.UriSchemeHttp ||
                    absoluteUri.Scheme == Uri.UriSchemeHttps)
                {
                    return absoluteUri.AbsoluteUri;
                }

                // Không trả về các scheme không phù hợp cho ảnh.
                return null;
            }

            // Chuẩn hóa dấu gạch chéo đầu đường dẫn.
            var normalizedPath = imagePath
                .Replace('\\', '/')
                .TrimStart('/');

            if (string.IsNullOrWhiteSpace(normalizedPath))
            {
                return null;
            }

            // Base URL phải là domain public của backend API.
            var configuredBaseUrl =
                _configuration["News:PublicBaseUrl"]?.Trim();

            string baseUrl;

            if (!string.IsNullOrWhiteSpace(configuredBaseUrl) &&
                Uri.TryCreate(
                    configuredBaseUrl,
                    UriKind.Absolute,
                    out var configuredUri) &&
                (configuredUri.Scheme == Uri.UriSchemeHttp ||
                 configuredUri.Scheme == Uri.UriSchemeHttps))
            {
                baseUrl = configuredUri.GetLeftPart(UriPartial.Authority);
            }
            else
            {
                baseUrl = $"{Request.Scheme}://{Request.Host}";
            }

            return $"{baseUrl}/{normalizedPath}";
        }

        private static string? NormalizeOptionalText(string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? null
                : value.Trim();
        }
    }
}
