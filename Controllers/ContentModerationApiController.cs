
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Controllers
{
    /// <summary>
    /// API kiểm tra nội dung có chứa từ ngữ không phù hợp hay không.
    /// Dùng chung cho bình luận, báo cáo, diễn đàn và các chức năng nhập nội dung.
    /// </summary>
    [ApiController]
    [AllowAnonymous]
    [Route("api/content-moderation")]
    [Produces("application/json")]
    public class ContentModerationApiController : ControllerBase
    {
        private readonly IContentModerationService _contentModerationService;
        private readonly ILogger<ContentModerationApiController> _logger;

        public ContentModerationApiController(
            IContentModerationService contentModerationService,
            ILogger<ContentModerationApiController> logger)
        {
            _contentModerationService =
                contentModerationService
                ?? throw new ArgumentNullException(
                    nameof(contentModerationService));

            _logger = logger
                ?? throw new ArgumentNullException(nameof(logger));
        }

        /// <summary>
        /// Kiểm tra nội dung có chứa từ ngữ bị cấm hay không.
        /// </summary>
        /// <remarks>
        /// Endpoint này chỉ kiểm tra nội dung, không lưu dữ liệu.
        /// API lưu bình luận/báo cáo vẫn phải kiểm tra lại ở BE.
        /// </remarks>
        [HttpPost("check")]
        [ProducesResponseType(
            typeof(ContentModerationCheckResponse),
            StatusCodes.Status200OK)]
        [ProducesResponseType(
            typeof(ValidationProblemDetails),
            StatusCodes.Status400BadRequest)]
        [ProducesResponseType(
            typeof(ProblemDetails),
            StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ContentModerationCheckResponse>>
            CheckContent(
                [FromBody] ContentModerationCheckRequest request,
                CancellationToken cancellationToken)
        {
            var content = request.Content.Trim();

            // Nội dung rỗng không có từ ngữ để kiểm duyệt.
            // Việc bắt buộc nhập nội dung được xử lý ở API nghiệp vụ.
            if (string.IsNullOrWhiteSpace(content))
            {
                return Ok(new ContentModerationCheckResponse
                {
                    IsValid = true,
                    Message = null
                });
            }

            try
            {
                var containsInappropriateWords =
                    await _contentModerationService
                        .ContainsInappropriateWordsAsync(
                            content,
                            cancellationToken);

                if (containsInappropriateWords)
                {
                    return Ok(new ContentModerationCheckResponse
                    {
                        IsValid = false,
                        Message =
                            "Nội dung có từ ngữ không phù hợp. " +
                            "Vui lòng chỉnh sửa lại."
                    });
                }

                return Ok(new ContentModerationCheckResponse
                {
                    IsValid = true,
                    Message = null
                });
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                // Giữ nguyên hành vi hủy request của ASP.NET Core.
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "An error occurred while checking content moderation.");

                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể kiểm tra nội dung",
                    detail:
                        "Đã xảy ra lỗi khi kiểm tra nội dung. " +
                        "Vui lòng thử lại sau.");
            }
        }
    }

    /// <summary>
    /// Dữ liệu đầu vào của API kiểm duyệt.
    /// </summary>
    public class ContentModerationCheckRequest
    {
        [Required(ErrorMessage = "Vui lòng nhập nội dung cần kiểm tra.")]
        [StringLength(
            5000,
            MinimumLength = 1,
            ErrorMessage = "Nội dung kiểm tra không được vượt quá 5000 ký tự.")]
        public string Content { get; set; } = string.Empty;
    }

    /// <summary>
    /// Kết quả kiểm tra nội dung.
    /// </summary>
    public class ContentModerationCheckResponse
    {
        public bool IsValid { get; set; }

        public string? Message { get; set; }
    }
}
