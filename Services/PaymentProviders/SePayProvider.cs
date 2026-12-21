using System.Net.Http.Headers;
using System.Text.Json;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Payments;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Services.PaymentProviders;

public class SePayProvider : ISePayProvider
{
    private const string AllowedApiHost = "my.sepay.vn";
    private const string AllowedApiScheme = "https";
    private const string DefaultApiBaseUrl = "https://my.sepay.vn";

    private readonly HttpClient _httpClient;
    private readonly AppDbContext _context;

    public SePayProvider(
        HttpClient httpClient,
        AppDbContext context)
    {
        _httpClient = httpClient;
        _context = context;
    }

    /*
    =====================================
    TEST CONNECTION
    =====================================
    */

    public async Task<bool> TestConnectionAsync(
        PaymentSettings settings,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var transactions =
                await GetTransactionsAsync(
                    settings,
                    cancellationToken);

            return transactions.Count >= 0;
        }
        catch
        {
            return false;
        }
    }

    /*
    =====================================
    GET TRANSACTIONS
    =====================================
    */

    public async Task<List<SePayTransaction>>
        GetTransactionsAsync(
            PaymentSettings settings,
            CancellationToken cancellationToken = default)
    {
        /*
        =====================================
        PAYMENT CHƯA ĐƯỢC BẬT
        KHÔNG THỰC HIỆN REQUEST RA NGOÀI
        =====================================
        */

        if (!settings.IsEnabled)
        {
            return new List<SePayTransaction>();
        }

        /*
        =====================================
        API KEY
        =====================================
        */

        if (string.IsNullOrWhiteSpace(
            settings.ApiKey))
        {
            return new List<SePayTransaction>();
        }

        /*
        =====================================
        XÁC ĐỊNH API URL
        =====================================

        Không tin tưởng trực tiếp ApiBaseUrl
        từ database.

        Chỉ cho phép:
        https://my.sepay.vn
        =====================================
        */

        var apiUrl =
            ValidateAndGetApiBaseUrl(
                settings.ApiBaseUrl);

        if (apiUrl == null)
        {
            return new List<SePayTransaction>();
        }

        /*
        =====================================
        HEADERS
        =====================================
        */

        _httpClient.BaseAddress =
            new Uri(apiUrl);

        _httpClient.Timeout =
            TimeSpan.FromSeconds(
                settings.ApiTimeoutSeconds <= 0
                    ? 10
                    : settings.ApiTimeoutSeconds);

        _httpClient.DefaultRequestHeaders.Clear();

        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                settings.ApiKey);

        /*
        =====================================
        API CALL
        =====================================
        */

        var response =
            await _httpClient.GetAsync(
                "/userapi/transactions/list?limit=100",
                cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return new List<SePayTransaction>();
        }

        /*
        =====================================
        JSON
        =====================================
        */

        var json =
            await response.Content
                .ReadAsStringAsync(
                    cancellationToken);

        var result =
            JsonSerializer.Deserialize
            <
                SePayTransactionListResponse
            >(
                json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

        return result?.Transactions
            ?? new List<SePayTransaction>();
    }

    /*
    =====================================
    FIND PAYMENT
    =====================================
    */

    public async Task<string?>
        FindBankTransactionIdByOrderCodeAsync(
            PaymentSettings settings,
            string orderCode,
            CancellationToken cancellationToken = default)
    {
        var transactions =
            await GetTransactionsAsync(
                settings,
                cancellationToken);

        var transaction =
            transactions.FirstOrDefault(x =>
                !string.IsNullOrWhiteSpace(
                    x.TransactionContent)
                &&
                x.TransactionContent.Contains(
                    orderCode,
                    StringComparison.OrdinalIgnoreCase));

        return transaction?.Id;
    }

    /*
    =====================================
    VALIDATE API BASE URL
    =====================================

    Chỉ cho phép SePay chính thức.

    Không cho phép:
    - localhost
    - 127.0.0.1
    - private IP
    - metadata IP
    - domain nội bộ
    - HTTP
    - domain tùy ý

    =====================================
    */

    private static string? ValidateAndGetApiBaseUrl(
        string? configuredUrl)
    {
        /*
        =====================================
        KHÔNG CÓ CẤU HÌNH
        =====================================
        */

        if (string.IsNullOrWhiteSpace(
            configuredUrl))
        {
            return DefaultApiBaseUrl;
        }

        /*
        =====================================
        PARSE URI
        =====================================
        */

        if (!Uri.TryCreate(
                configuredUrl.Trim(),
                UriKind.Absolute,
                out var uri))
        {
            return null;
        }

        /*
        =====================================
        CHỈ CHO PHÉP HTTPS
        =====================================
        */

        if (!string.Equals(
                uri.Scheme,
                AllowedApiScheme,
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        /*
        =====================================
        CHỈ CHO PHÉP HOST SEPAY
        =====================================
        */

        if (!string.Equals(
                uri.Host,
                AllowedApiHost,
                StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        /*
        =====================================
        KHÔNG CHO USERINFO
        Ví dụ:
        https://user:password@my.sepay.vn
        =====================================
        */

        if (!string.IsNullOrEmpty(
                uri.UserInfo))
        {
            return null;
        }

        /*
        =====================================
        KHÔNG CHO FRAGMENT
        =====================================
        */

        if (!string.IsNullOrEmpty(
                uri.Fragment))
        {
            return null;
        }

        /*
        =====================================
        KHÔNG CHO PORT TÙY Ý
        HTTPS mặc định = 443
        =====================================
        */

        if (uri.Port != 443)
        {
            return null;
        }

        /*
        =====================================
        TRẢ VỀ URL CHUẨN HÓA
        =====================================
        */

        return $"{AllowedApiScheme}://{AllowedApiHost}";
    }
}