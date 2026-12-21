using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace ThuVienDienTuApi.Controllers.Admin
{
    /// <summary>
    /// Trang tổng quan quản lý giao diện website.
    /// Các action được bảo vệ bởi AdminBaseController:
    /// chỉ tài khoản Admin đã xác thực bằng cookie mới được truy cập.
    /// </summary>
    public sealed class SiteAppearanceController : AdminBaseController
    {
        private readonly ILogger<SiteAppearanceController> _logger;

        public SiteAppearanceController(
            ILogger<SiteAppearanceController> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Hiển thị trang tổng quan quản lý giao diện.
        /// GET: /SiteAppearance
        /// </summary>
        [HttpGet]
        public IActionResult Index()
        {
            try
            {
                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể mở trang tổng quan quản lý giao diện.");

                return View("~/Views/Shared/Error.cshtml");
            }
        }
    }
}
