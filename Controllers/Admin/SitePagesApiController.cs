
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Controllers
{
    /// <summary>
    /// API công khai cung cấp nội dung các trang website đã xuất bản.
    /// Chỉ trả về dữ liệu được phép công khai.
    /// Không cung cấp thao tác quản trị tại controller này.
    /// </summary>
    [ApiController]
    [Route("api/pages")]
    [AllowAnonymous]
    [Produces("application/json")]
    public sealed class SitePagesApiController : ControllerBase
    {
        private const int MaxSlugLength = 200;

        private readonly AppDbContext _db;
        private readonly ILogger<SitePagesApiController> _logger;

        public SitePagesApiController(
            AppDbContext db,
            ILogger<SitePagesApiController> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>
        /// Lấy danh sách các trang nội dung đã xuất bản.
        /// Phục vụ tạo sitemap và các chức năng SEO.
        /// GET /api/pages
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(List<SitePageSitemapDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<List<SitePageSitemapDto>>> GetPublishedPages(
            CancellationToken cancellationToken)
        {
            try
            {
                var pages = await _db.SitePages
                    .AsNoTracking()
                    .Where(p =>
                        p.IsPublished &&
                        p.Slug != null &&
                        p.Slug != "")
                    .OrderBy(p => p.Slug)
                    .Select(p => new SitePageSitemapDto
                    {
                        Title = p.Title,
                        Slug = p.Slug,
                        PublishedAt = p.PublishedAt,
                        UpdatedAt = p.UpdatedAt
                    })
                    .ToListAsync(cancellationToken);

                Response.Headers.CacheControl = "public,max-age=60";

                return Ok(pages);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể lấy danh sách trang nội dung đã xuất bản.");

                return Problem(
                    title: "Không thể tải danh sách trang nội dung.",
                    detail: "Đã xảy ra lỗi khi truy vấn dữ liệu.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }

        /// <summary>
        /// Lấy một trang nội dung đã xuất bản theo slug.
        /// GET /api/pages/{slug}
        /// </summary>
        [HttpGet("{slug}")]
        [ProducesResponseType(typeof(SitePagePublicDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<SitePagePublicDto>> GetBySlug(
            [FromRoute] string slug,
            CancellationToken cancellationToken)
        {
            slug = (slug ?? string.Empty).Trim().Trim('/');

            if (slug.Length == 0 ||
                slug.Length > MaxSlugLength ||
                slug.Any(c =>
                    !(char.IsAsciiLetterOrDigit(c) || c == '-')) ||
                slug.StartsWith('-') ||
                slug.EndsWith('-') ||
                slug.Contains("--", StringComparison.Ordinal))
            {
                return BadRequest(new
                {
                    message = "Slug không hợp lệ."
                });
            }

            try
            {
                var page = await _db.SitePages
                    .AsNoTracking()
                    .Where(p =>
                        p.IsPublished &&
                        p.Slug == slug)
                    .Select(p => new SitePagePublicDto
                    {
                        Title = p.Title,
                        Slug = p.Slug,
                        Summary = p.Summary,
                        Content = p.Content,
                        MetaTitle = p.MetaTitle,
                        MetaDescription = p.MetaDescription,
                        PublishedAt = p.PublishedAt,
                        UpdatedAt = p.UpdatedAt
                    })
                    .SingleOrDefaultAsync(cancellationToken);

                if (page is null)
                {
                    return NotFound(new
                    {
                        message = "Không tìm thấy trang hoặc trang chưa được xuất bản."
                    });
                }

                Response.Headers.CacheControl = "public,max-age=60";

                return Ok(page);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi khi lấy trang công khai theo slug {Slug}.",
                    slug);

                return Problem(
                    title: "Không thể tải nội dung trang.",
                    detail: "Đã xảy ra lỗi khi truy vấn dữ liệu.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }
    }

    /// <summary>
    /// DTO danh sách trang công khai phục vụ sitemap.
    /// Không trả về nội dung HTML hoặc thông tin quản trị.
    /// </summary>
    public sealed class SitePageSitemapDto
    {
        public string Title { get; init; } = string.Empty;

        public string Slug { get; init; } = string.Empty;

        public DateTime? PublishedAt { get; init; }

        public DateTime UpdatedAt { get; init; }
    }

    /// <summary>
    /// DTO chi tiết trang công khai.
    /// Không để lộ các trường nội bộ như CreatedBy/UpdatedBy.
    /// </summary>
    public sealed class SitePagePublicDto
    {
        public string Title { get; init; } = string.Empty;

        public string Slug { get; init; } = string.Empty;

        public string? Summary { get; init; }

        public string Content { get; init; } = string.Empty;

        public string? MetaTitle { get; init; }

        public string? MetaDescription { get; init; }

        public DateTime? PublishedAt { get; init; }

        public DateTime UpdatedAt { get; init; }
    }
}
