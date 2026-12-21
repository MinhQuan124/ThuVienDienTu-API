
using System;
using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models
{
    /// <summary>
    /// Thông tin kho lưu trữ tài liệu.
    /// Mỗi kho có cấu hình ký hiệu và bộ đếm số đăng ký cá biệt riêng.
    /// </summary>
    public class Warehouse
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required(ErrorMessage = "Vui lòng nhập mã kho.")]
        [StringLength(50, ErrorMessage = "Mã kho không được vượt quá 50 ký tự.")]
        public string Code { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên kho.")]
        [StringLength(200, ErrorMessage = "Tên kho không được vượt quá 200 ký tự.")]
        public string Name { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Description { get; set; }

        [StringLength(500)]
        public string? Location { get; set; }

        [StringLength(200)]
        public string? ManagerName { get; set; }

        // =====================================================
        // CẤU HÌNH SỐ ĐĂNG KÝ CÁ BIỆT (ĐKCB)
        // =====================================================

        /// <summary>
        /// Ký hiệu riêng của kho.
        /// Ví dụ: CA, CB, KHO01.
        /// Chỉ sử dụng chữ cái A-Z và chữ số 0-9.
        /// </summary>
        [Required(ErrorMessage = "Vui lòng nhập ký hiệu ĐKCB.")]
        [StringLength(12, ErrorMessage = "Ký hiệu ĐKCB tối đa 12 ký tự.")]
        [RegularExpression(
            @"^[A-Z0-9]{1,12}$",
            ErrorMessage = "Ký hiệu ĐKCB chỉ gồm chữ cái A-Z và chữ số 0-9.")]
        public string AccessionPrefix { get; set; } = string.Empty;

        /// <summary>
        /// Số thứ tự tiếp theo được cấp trong kho.
        /// Ví dụ: 1, 2, 3...
        /// </summary>
        [Range(1, long.MaxValue, ErrorMessage = "Số tiếp theo phải lớn hơn 0.")]
        public long NextAccessionNumber { get; set; } = 1;

        /// <summary>
        /// Độ dài phần số của mã ĐKCB.
        /// Ví dụ: 6 sẽ tạo CA000001.
        /// </summary>
        [Range(4, 12, ErrorMessage = "Độ dài phần số phải từ 4 đến 12.")]
        public int AccessionNumberLength { get; set; } = 6;

        // =====================================================
        // TRẠNG THÁI VÀ THỜI GIAN
        // =====================================================

        /// <summary>
        /// Kho đang được phép sử dụng hay không.
        /// Không xóa kho đã có tài liệu, chỉ chuyển sang ngừng hoạt động.
        /// </summary>
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? UpdatedAt { get; set; }
    }
}
