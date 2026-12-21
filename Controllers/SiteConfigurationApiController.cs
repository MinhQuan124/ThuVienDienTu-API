using System.Data.Common;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;

namespace ThuVienDienTuApi.Controllers
{
    /// <summary>Read-only API for the website's explicitly public configuration groups.</summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/site-configuration")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public sealed class SiteConfigurationApiController : ControllerBase
    {
        private static readonly IReadOnlyDictionary<string, string> AllowedKeys =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Homepage"] = "Homepage",
                ["Footer"] = "Footer",
                ["Theme"] = "Theme"
            };

        private static readonly JsonDocumentOptions JsonOptions = new()
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = 32
        };

        private readonly AppDbContext _db;
        private readonly ILogger<SiteConfigurationApiController> _logger;

        public SiteConfigurationApiController(
            AppDbContext db,
            ILogger<SiteConfigurationApiController> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>GET /api/site-configuration/Homepage</summary>
        [HttpGet("{key}")]
        [Produces("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> Get(
            [FromRoute] string? key,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "Thiếu nhóm cấu hình.",
                    Detail = "Vui lòng cung cấp tên nhóm cấu hình hợp lệ.",
                    Status = StatusCodes.Status400BadRequest
                });
            }

            if (!AllowedKeys.TryGetValue(key.Trim(), out var normalizedKey))
            {
                return NotFound(new { message = "Không tìm thấy nhóm cấu hình." });
            }

            string? json;
            try
            {
                json = await _db.SiteConfigurations
                    .AsNoTracking()
                    .Where(x => x.Key == normalizedKey)
                    .Select(x => x.ValueJson)
                    .SingleOrDefaultAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (
                ex is DbException ||
                ex is InvalidOperationException ||
                ex is TimeoutException)
            {
                _logger.LogError(ex,
                    "Không thể truy vấn cấu hình website {ConfigurationKey}.", normalizedKey);

                return Problem(
                    title: "Không thể tải cấu hình website.",
                    detail: "Đã xảy ra lỗi khi truy vấn dữ liệu cấu hình.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            if (string.IsNullOrWhiteSpace(json))
            {
                return NotFound(new { message = "Chưa có cấu hình cho nhóm này." });
            }

            try
            {
                using var document = JsonDocument.Parse(json, JsonOptions);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    _logger.LogError(
                        "Cấu hình website {ConfigurationKey} không phải JSON object.", normalizedKey);
                    return Problem(
                        title: "Dữ liệu cấu hình website không hợp lệ.",
                        detail: "Cấu hình phải là một đối tượng JSON.",
                        statusCode: StatusCodes.Status500InternalServerError);
                }

                // Return the validated JSON unchanged to preserve its original JSON types.
                return Content(json, "application/json; charset=utf-8");
            }
            catch (JsonException ex)
            {
                _logger.LogError(ex,
                    "JSON cấu hình website {ConfigurationKey} không hợp lệ.", normalizedKey);
                return Problem(
                    title: "Không thể đọc cấu hình website.",
                    detail: "Dữ liệu cấu hình lưu trong hệ thống không phải JSON hợp lệ.",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        }
    }
}
