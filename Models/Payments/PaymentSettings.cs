using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.Payments;

public class PaymentSettings
{
    public Guid Id { get; set; }

    /*
    =====================================
    THÔNG TIN NGÂN HÀNG
    =====================================
    */

    [Required(ErrorMessage = "Vui lòng nhập tên ngân hàng")]
    [StringLength(100)]
    public string BankName { get; set; }
        = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập mã ngân hàng")]
    [StringLength(20)]
    public string BankCode { get; set; }
        = string.Empty;

    /*
    VietQR BIN

    Ví dụ:
    VCB     = 970436
    MB      = 970422
    BIDV    = 970418
    */

    [Required(ErrorMessage = "Vui lòng nhập BIN ngân hàng")]
    [RegularExpression(
        @"^\d{6}$",
        ErrorMessage = "BIN ngân hàng phải gồm đúng 6 chữ số")]
    public string BankBin { get; set; }
        = string.Empty;

    /*
    =====================================
    TÀI KHOẢN NHẬN TIỀN
    =====================================
    */

    [Required(ErrorMessage = "Vui lòng nhập số tài khoản")]
    [RegularExpression(
        @"^\d{6,20}$",
        ErrorMessage = "Số tài khoản không hợp lệ")]
    public string AccountNumber { get; set; }
        = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên chủ tài khoản")]
    [StringLength(
        200,
        ErrorMessage = "Tên chủ tài khoản tối đa 200 ký tự")]
    public string AccountName { get; set; }
        = string.Empty;

    /*
    =====================================
    QR THANH TOÁN
    =====================================
    */

    public string? QrTemplate { get; set; }

    /*
    =====================================
    ĐỐI TÁC THANH TOÁN
    =====================================
    */

    [Required]
    [StringLength(50)]
    public string ProviderName { get; set; }
        = "SePay";

    /*
    API đối tác
    Ví dụ:
    https://api.sepay.vn
    */

    [Url(ErrorMessage = "Địa chỉ API không hợp lệ")]
    [StringLength(500)]
    public string? ApiBaseUrl { get; set; }

    /*
    API KEY
    */

    [StringLength(500)]
    public string? ApiKey { get; set; }

    /*
    Timeout gọi API
    */

    [Range(
        5,
        120,
        ErrorMessage =
            "Thời gian chờ API phải từ 5 đến 120 giây")]
    public int ApiTimeoutSeconds { get; set; }
        = 30;

    /*
    Chu kỳ kiểm tra giao dịch
    */

    [Range(
        5,
        300,
        ErrorMessage =
            "Chu kỳ kiểm tra phải từ 5 đến 300 giây")]
    public int PollingIntervalSeconds { get; set; }
        = 10;

    /*
    =====================================
    CẤU HÌNH THANH TOÁN
    =====================================
    */

    public bool IsEnabled { get; set; }
        = true;

    public bool EnableAutoCredit { get; set; }
        = true;

    public bool EnableBackgroundChecking { get; set; }
        = true;

    /*
    Nếu có nhiều tài khoản ngân hàng
    thì số nhỏ hơn sẽ ưu tiên hơn
    */

    [Range(
        1,
        999,
        ErrorMessage =
            "Độ ưu tiên phải từ 1 đến 999")]
    public int Priority { get; set; }
        = 1;

    /*
    =====================================
    HIỂN THỊ
    =====================================
    */

    [StringLength(1000)]
    public string? TransferNote { get; set; }

    /*
    =====================================
    AUDIT
    =====================================
    */

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; }
        = DateTime.UtcNow;

    /*
    =====================================
    XÓA MỀM
    =====================================
    */

    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }
}