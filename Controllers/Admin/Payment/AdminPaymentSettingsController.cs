using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Payments;

namespace ThuVienDienTuApi.Controllers.Admin.Payment;

[Authorize(Roles = "Admin")]
public class AdminPaymentSettingsController
    : AdminBaseController
{
    private const string AllowedApiHost = "my.sepay.vn";
    private const string AllowedApiScheme = "https";

    private readonly AppDbContext _context;

    public AdminPaymentSettingsController(
        AppDbContext context)
    {
        _context = context;
    }

    /*
    =====================================
    CẤU HÌNH THANH TOÁN
    =====================================
    */

    public async Task<IActionResult> Index()
    {
        var settings =
            await _context.PaymentSettings
                .FirstOrDefaultAsync();

        /*
        =====================================
        TẠO CẤU HÌNH MẶC ĐỊNH
        =====================================
        */

        if (settings == null)
        {
            settings =
                new PaymentSettings
                {
                    /*
                    ============================
                    NGÂN HÀNG
                    ============================
                    */

                    BankName = string.Empty,

                    BankCode = string.Empty,

                    BankBin = string.Empty,

                    AccountName = string.Empty,

                    AccountNumber = string.Empty,

                    /*
                    ============================
                    CHUYỂN KHOẢN
                    ============================
                    */

                    TransferNote =
                        "NAPXU {ORDER_CODE}",

                    /*
                    ============================
                    ĐỐI TÁC THANH TOÁN
                    ============================
                    */

                    ProviderName =
                        "SePay",

                    ApiBaseUrl =
                        "https://my.sepay.vn",

                    ApiKey =
                        string.Empty,

                    PollingIntervalSeconds = 10,

                    ApiTimeoutSeconds = 30,

                    /*
                    ============================
                    HỆ THỐNG
                    ============================
                    */

                    EnableAutoCredit = false,

                    EnableBackgroundChecking = false,

                    // Payment hiện đang tạm tắt
                    IsEnabled = false,

                    Priority = 1,

                    CreatedAt = DateTime.UtcNow,

                    UpdatedAt = DateTime.UtcNow
                };

            _context.PaymentSettings.Add(settings);

            await _context.SaveChangesAsync();
        }

        return View(settings);
    }

    /*
    =====================================
    CẬP NHẬT CẤU HÌNH
    =====================================
    */

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(
        PaymentSettings model)
    {
        /*
        =====================================
        MODEL VALIDATION
        =====================================
        */

        if (!ModelState.IsValid)
        {
            TempData["Error"] =
                "Dữ liệu không hợp lệ";

            return View(
                "Index",
                model);
        }

        /*
        =====================================
        LOAD SETTINGS
        =====================================
        */

        var settings =
            await _context.PaymentSettings
                .FirstOrDefaultAsync();

        if (settings == null)
        {
            TempData["Error"] =
                "Không tìm thấy cấu hình thanh toán";

            return RedirectToAction(
                nameof(Index));
        }

        /*
        =====================================
        BUSINESS VALIDATION
        =====================================
        */

        if (string.IsNullOrWhiteSpace(model.BankName))
        {
            ModelState.AddModelError(
                nameof(model.BankName),
                "Vui lòng nhập tên ngân hàng");
        }

        if (string.IsNullOrWhiteSpace(model.BankCode))
        {
            ModelState.AddModelError(
                nameof(model.BankCode),
                "Vui lòng nhập mã ngân hàng");
        }

        if (string.IsNullOrWhiteSpace(model.BankBin))
        {
            ModelState.AddModelError(
                nameof(model.BankBin),
                "Vui lòng nhập mã BIN");
        }

        if (string.IsNullOrWhiteSpace(model.AccountNumber))
        {
            ModelState.AddModelError(
                nameof(model.AccountNumber),
                "Vui lòng nhập số tài khoản");
        }

        if (string.IsNullOrWhiteSpace(model.AccountName))
        {
            ModelState.AddModelError(
                nameof(model.AccountName),
                "Vui lòng nhập tên chủ tài khoản");
        }

        if (model.PollingIntervalSeconds < 10)
        {
            ModelState.AddModelError(
                nameof(model.PollingIntervalSeconds),
                "Chu kỳ kiểm tra tối thiểu là 10 giây");
        }

        if (model.ApiTimeoutSeconds < 5)
        {
            ModelState.AddModelError(
                nameof(model.ApiTimeoutSeconds),
                "Timeout tối thiểu là 5 giây");
        }

        /*
        =====================================
        KIỂM TRA API URL
        CHỐNG SSRF
        =====================================
        */

        if (!string.IsNullOrWhiteSpace(model.ApiBaseUrl))
        {
            if (!Uri.TryCreate(
                    model.ApiBaseUrl.Trim(),
                    UriKind.Absolute,
                    out var apiUri))
            {
                ModelState.AddModelError(
                    nameof(model.ApiBaseUrl),
                    "API URL không hợp lệ");
            }
            else if (
                !string.Equals(
                    apiUri.Scheme,
                    AllowedApiScheme,
                    StringComparison.OrdinalIgnoreCase)
                ||
                !string.Equals(
                    apiUri.Host,
                    AllowedApiHost,
                    StringComparison.OrdinalIgnoreCase)
                ||
                !string.IsNullOrEmpty(apiUri.UserInfo)
                ||
                !string.IsNullOrEmpty(apiUri.Fragment))
            {
                ModelState.AddModelError(
                    nameof(model.ApiBaseUrl),
                    $"API URL chỉ được phép sử dụng https://{AllowedApiHost}");
            }
        }

        /*
        =====================================
        KHI BẬT PAYMENT
        BẮT BUỘC PHẢI CÓ CẤU HÌNH PROVIDER
        =====================================
        */

        if (model.IsEnabled)
        {
            if (string.IsNullOrWhiteSpace(model.ProviderName))
            {
                ModelState.AddModelError(
                    nameof(model.ProviderName),
                    "Vui lòng nhập tên đối tác thanh toán");
            }

            if (string.IsNullOrWhiteSpace(model.ApiBaseUrl))
            {
                ModelState.AddModelError(
                    nameof(model.ApiBaseUrl),
                    "Vui lòng nhập API URL");
            }

            /*
            =====================================
            API KEY
            Nếu đang có key cũ
            và admin không nhập lại
            thì vẫn cho phép
            =====================================
            */

            if (
                string.IsNullOrWhiteSpace(settings.ApiKey)
                &&
                string.IsNullOrWhiteSpace(model.ApiKey))
            {
                ModelState.AddModelError(
                    nameof(model.ApiKey),
                    "Vui lòng nhập API Key");
            }
        }

        /*
        =====================================
        PAYMENT ĐANG TẮT
        KHÔNG CHO AUTO CREDIT / BACKGROUND
        CHẠY KHI PAYMENT KHÔNG ĐƯỢC BẬT
        =====================================
        */

        if (!model.IsEnabled)
        {
            model.EnableAutoCredit = false;
            model.EnableBackgroundChecking = false;
        }

        /*
        =====================================
        VALIDATION FINAL
        =====================================
        */

        if (!ModelState.IsValid)
        {
            TempData["Error"] =
                "Vui lòng kiểm tra lại thông tin";

            return View(
                "Index",
                model);
        }

        /*
        =====================================
        UPDATE SETTINGS
        =====================================
        */

        settings.BankName =
            model.BankName.Trim();

        settings.BankCode =
            model.BankCode.Trim();

        settings.BankBin =
            model.BankBin.Trim();

        settings.AccountNumber =
            model.AccountNumber.Trim();

        settings.AccountName =
            model.AccountName.Trim();

        settings.TransferNote =
            model.TransferNote?.Trim()
            ?? "NAPXU {ORDER_CODE}";

        settings.ProviderName =
            model.ProviderName?.Trim();

        /*
        =====================================
        API BASE URL
        =====================================
        */

        settings.ApiBaseUrl =
            string.IsNullOrWhiteSpace(model.ApiBaseUrl)
                ? "https://my.sepay.vn"
                : model.ApiBaseUrl.Trim();

        /*
        =====================================
        KHÔNG GHI ĐÈ API KEY
        =====================================
        */

        if (!string.IsNullOrWhiteSpace(model.ApiKey))
        {
            settings.ApiKey =
                model.ApiKey.Trim();
        }

        settings.PollingIntervalSeconds =
            model.PollingIntervalSeconds;

        settings.ApiTimeoutSeconds =
            model.ApiTimeoutSeconds;

        settings.EnableAutoCredit =
            model.IsEnabled &&
            model.EnableAutoCredit;

        settings.EnableBackgroundChecking =
            model.IsEnabled &&
            model.EnableBackgroundChecking;

        /*
        =====================================
        PAYMENT
        =====================================
        */

        settings.IsEnabled =
            model.IsEnabled;

        settings.Priority =
            model.Priority;

        settings.UpdatedAt =
            DateTime.UtcNow;

        /*
        =====================================
        SAVE
        =====================================
        */

        await _context.SaveChangesAsync();

        TempData["Success"] =
            "Đã cập nhật cấu hình thanh toán";

        return RedirectToAction(
            nameof(Index));
    }
}