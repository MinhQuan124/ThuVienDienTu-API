
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace ThuVienDienTuApi.Services.Security
{
    /// <summary>
    /// Xử lý TOTP theo chuẩn RFC 6238.
    /// Tương thích Google Authenticator và Microsoft Authenticator.
    /// Không cần kết nối Internet.
    /// </summary>
    public sealed class TotpService
    {
        private const int SecretLength = 20;
        private const int CodeDigits = 6;
        private const int TimeStepSeconds = 30;

        private const string Issuer = "ThuVienDienTuPhuTho";

        private readonly IDataProtector _protector;

        public TotpService(IDataProtectionProvider provider)
        {
            _protector = provider.CreateProtector(
                "ThuVienDienTuApi.MFA.TOTP.Secret.v1");
        }

        /// <summary>
        /// Sinh Secret ngẫu nhiên 160 bit, mã hóa Base32.
        /// </summary>
        public string GenerateSecret()
        {
            var bytes = RandomNumberGenerator.GetBytes(SecretLength);

            return Base32Encode(bytes);
        }

        /// <summary>
        /// Mã hóa Secret trước khi lưu database.
        /// </summary>
        public string ProtectSecret(string secret)
        {
            if (string.IsNullOrWhiteSpace(secret))
                throw new ArgumentException("Secret không hợp lệ.");

            return _protector.Protect(secret);
        }

        /// <summary>
        /// Giải mã Secret khi cần xác thực OTP.
        /// </summary>
        public string UnprotectSecret(string protectedSecret)
        {
            if (string.IsNullOrWhiteSpace(protectedSecret))
                throw new ArgumentException("Secret không hợp lệ.");

            return _protector.Unprotect(protectedSecret);
        }

        /// <summary>
        /// Tạo URI otpauth để sử dụng với ứng dụng Authenticator.
        /// </summary>
        public string GenerateOtpAuthUri(
            string accountName,
            string secret)
        {
            if (string.IsNullOrWhiteSpace(accountName))
                throw new ArgumentException("Tài khoản không hợp lệ.");

            if (string.IsNullOrWhiteSpace(secret))
                throw new ArgumentException("Secret không hợp lệ.");

            var label = Uri.EscapeDataString(
                $"{Issuer}:{accountName}");

            var encodedSecret = Uri.EscapeDataString(secret);

            return
                $"otpauth://totp/{label}" +
                $"?secret={encodedSecret}" +
                $"&issuer={Uri.EscapeDataString(Issuer)}" +
                $"&algorithm=SHA1" +
                $"&digits={CodeDigits}" +
                $"&period={TimeStepSeconds}";
        }

        /// <summary>
        /// Xác thực OTP.
        /// Cho phép sai lệch thời gian trước/sau 1 chu kỳ 30 giây.
        ///
        /// Trả về Unix time step khớp nếu OTP hợp lệ.
        /// Trả về false nếu OTP không hợp lệ.
        /// </summary>
        public bool TryVerifyCode(
            string secret,
            string code,
            out long matchedTimeStep)
        {
            matchedTimeStep = -1;

            if (string.IsNullOrWhiteSpace(secret) ||
                string.IsNullOrWhiteSpace(code))
            {
                return false;
            }

            code = code.Trim();

            if (code.Length != CodeDigits ||
                code.Any(c => c < '0' || c > '9'))
            {
                return false;
            }

            byte[] secretBytes;

            try
            {
                secretBytes = Base32Decode(secret);
            }
            catch (FormatException)
            {
                return false;
            }

            if (secretBytes.Length == 0)
                return false;

            var currentTimeStep =
                DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                / TimeStepSeconds;

            // Cho phép lệch tối đa 30 giây mỗi phía.
            for (long offset = -1; offset <= 1; offset++)
            {
                var candidateStep = currentTimeStep + offset;

                if (candidateStep < 0)
                    continue;

                var expectedCode =
                    GenerateCode(secretBytes, candidateStep);

                if (CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(expectedCode),
                    Encoding.ASCII.GetBytes(code)))
                {
                    matchedTimeStep = candidateStep;
                    return true;
                }
            }

            return false;
        }

        private static string GenerateCode(
            byte[] secret,
            long timeStep)
        {
            var counter = BitConverter.GetBytes(timeStep);

            if (BitConverter.IsLittleEndian)
                Array.Reverse(counter);

            using var hmac = new HMACSHA1(secret);

            var hash = hmac.ComputeHash(counter);

            var offset = hash[hash.Length - 1] & 0x0F;

            var binaryCode =
                ((hash[offset] & 0x7F) << 24) |
                ((hash[offset + 1] & 0xFF) << 16) |
                ((hash[offset + 2] & 0xFF) << 8) |
                (hash[offset + 3] & 0xFF);

            var otp = binaryCode % 1_000_000;

            return otp.ToString(
                "D6",
                CultureInfo.InvariantCulture);
        }

        private static string Base32Encode(byte[] data)
        {
            const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

            var result = new StringBuilder();

            int buffer = 0;
            int bitsLeft = 0;

            foreach (byte value in data)
            {
                buffer = (buffer << 8) | value;
                bitsLeft += 8;

                while (bitsLeft >= 5)
                {
                    result.Append(
                        alphabet[(buffer >> (bitsLeft - 5)) & 31]);

                    bitsLeft -= 5;
                }
            }

            if (bitsLeft > 0)
            {
                result.Append(
                    alphabet[(buffer << (5 - bitsLeft)) & 31]);
            }

            return result.ToString();
        }

        private static byte[] Base32Decode(string input)
        {
            const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

            input = input.Trim()
                .TrimEnd('=')
                .Replace(" ", "")
                .ToUpperInvariant();

            var result = new List<byte>();

            int buffer = 0;
            int bitsLeft = 0;

            foreach (char character in input)
            {
                int value = alphabet.IndexOf(character);

                if (value < 0)
                    throw new FormatException("Base32 không hợp lệ.");

                buffer = (buffer << 5) | value;
                bitsLeft += 5;

                if (bitsLeft >= 8)
                {
                    result.Add(
                        (byte)((buffer >> (bitsLeft - 8)) & 0xFF));

                    bitsLeft -= 8;
                }
            }

            return result.ToArray();
        }
    }
}
