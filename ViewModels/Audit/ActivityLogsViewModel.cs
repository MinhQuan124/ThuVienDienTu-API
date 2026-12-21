
using ThuVienDienTuApi.Models.Audit;

namespace ThuVienDienTuApi.ViewModels.Audit
{
    /// <summary>
    /// Điều kiện tìm kiếm và lọc nhật ký hoạt động.
    /// </summary>
    public class ActivityLogFilterViewModel
    {
        /// <summary>
        /// Tìm kiếm theo email, họ tên, mô tả hoặc đối tượng.
        /// </summary>
        public string? Keyword { get; set; }

        /// <summary>
        /// Loại người dùng: Admin, Staff, Reader, Anonymous.
        /// </summary>
        public string? UserType { get; set; }

        /// <summary>
        /// Vai trò người dùng: Admin, Staff...
        /// </summary>
        public string? UserRole { get; set; }

        /// <summary>
        /// Module nghiệp vụ.
        /// </summary>
        public string? Module { get; set; }

        /// <summary>
        /// Hành động được thực hiện.
        /// </summary>
        public string? Action { get; set; }

        /// <summary>
        /// Trạng thái thực hiện: true thành công, false thất bại.
        /// </summary>
        public bool? IsSuccess { get; set; }

        /// <summary>
        /// Ngày bắt đầu lọc (UTC).
        /// </summary>
        public DateTime? FromDate { get; set; }

        /// <summary>
        /// Ngày kết thúc lọc (UTC).
        /// </summary>
        public DateTime? ToDate { get; set; }

        /// <summary>
        /// Trang hiện tại.
        /// </summary>
        public int Page { get; set; } = 1;

        /// <summary>
        /// Số bản ghi mỗi trang.
        /// </summary>
        public int PageSize { get; set; } = 20;
    }

    /// <summary>
    /// Dữ liệu phục vụ trang danh sách nhật ký hoạt động.
    /// </summary>
    public class ActivityLogsIndexViewModel
    {
        /// <summary>
        /// Điều kiện tìm kiếm hiện tại.
        /// </summary>
        public ActivityLogFilterViewModel Filter { get; set; } = new();

        /// <summary>
        /// Danh sách nhật ký của trang hiện tại.
        /// </summary>
        public List<ActivityLog> Items { get; set; } = new();

        /// <summary>
        /// Danh sách module có thể lựa chọn.
        /// </summary>
        public List<string> ModuleOptions { get; set; } = new();

        /// <summary>
        /// Danh sách hành động có thể lựa chọn.
        /// </summary>
        public List<string> ActionOptions { get; set; } = new();

        /// <summary>
        /// Trang hiện tại.
        /// </summary>
        public int CurrentPage { get; set; }

        /// <summary>
        /// Số bản ghi mỗi trang.
        /// </summary>
        public int PageSize { get; set; }

        /// <summary>
        /// Tổng số bản ghi sau khi áp dụng bộ lọc.
        /// </summary>
        public int TotalRecords { get; set; }

        /// <summary>
        /// Tổng số trang.
        /// </summary>
        public int TotalPages { get; set; }

        /// <summary>
        /// Có trang trước hay không.
        /// </summary>
        public bool HasPreviousPage => CurrentPage > 1;

        /// <summary>
        /// Có trang tiếp theo hay không.
        /// </summary>
        public bool HasNextPage => CurrentPage < TotalPages;
    }
}
