
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;

using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.UserSecurity;

namespace ThuVienDienTuApi.Services.Security
{
    public sealed class MfaRecoveryCodeService : IMfaRecoveryCodeService
    {
        private const int RecoveryCodeCount = 10;

        // 32 ký tự Base32, loại bỏ các ký tự dễ nhầm lẫn I, O, 0, 1.
        private const string Alphabet =
            "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

        private readonly AppDbContext _db;

        public MfaRecoveryCodeService(AppDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Tạo 10 mã khôi phục mới.
        /// Chỉ áp dụng cho tài khoản Admin/Staff đã bật MFA.
        /// Chỉ lưu SHA-256 hash trong database.
        /// Mã cũ bị vô hiệu hóa khi tạo bộ mã mới.
        /// </summary>
        public async Task<IReadOnlyList<string>> GenerateAsync(
            string userId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException(
                    "UserId không hợp lệ.",
                    nameof(userId));
            }

            // Serializable giúp hạn chế xung đột khi nhiều request
            // cùng tạo lại bộ mã khôi phục cho một tài khoản.
            await using var transaction =
                await _db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            var user = await _db.Users
                .AsNoTracking()
                .Where(x => x.Id == userId)
                .Select(x => new
                {
                    x.Id,
                    x.Role,
                    x.IsActive,
                    x.IsMfaEnabled,
                    x.Status
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (user == null)
            {
                throw new InvalidOperationException(
                    "Không tìm thấy tài khoản.");
            }

            if (!IsAdminOrStaff(user.Role))
            {
                throw new InvalidOperationException(
                    "Recovery Code chỉ áp dụng cho Admin/Staff.");
            }

            if (!IsAccountEligible(
                user.IsActive,
                user.Status))
            {
                throw new InvalidOperationException(
                    "Tài khoản hiện không đủ điều kiện tạo mã khôi phục.");
            }

            if (!user.IsMfaEnabled)
            {
                throw new InvalidOperationException(
                    "Tài khoản chưa kích hoạt MFA.");
            }

            var plainCodes = new List<string>(RecoveryCodeCount);

            var codeHashes = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            // Sinh đủ 10 mã ngẫu nhiên, không trùng nhau.
            while (plainCodes.Count < RecoveryCodeCount)
            {
                var code = GenerateRandomCode();
                var hash = HashCode(code);

                if (!codeHashes.Add(hash))
                {
                    continue;
                }

                plainCodes.Add(code);
            }

            var now = DateTime.UtcNow;

            // Xóa toàn bộ bộ mã cũ trong cùng transaction.
            await _db.UserMfaRecoveryCodes
                .Where(x => x.UserId == userId)
                .ExecuteDeleteAsync(cancellationToken);

            // Database chỉ lưu hash, tuyệt đối không lưu mã gốc.
            var entities = codeHashes.Select(hash =>
                new UserMfaRecoveryCode
                {
                    UserId = userId,
                    CodeHash = hash,
                    CreatedAt = now,
                    UsedAt = null
                }).ToList();

            await _db.UserMfaRecoveryCodes.AddRangeAsync(
                entities,
                cancellationToken);

            await _db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            // Chỉ trả mã gốc một lần để giao diện hiển thị cho người dùng.
            return plainCodes;
        }

        /// <summary>
        /// Kiểm tra và sử dụng một mã khôi phục.
        /// Mỗi mã chỉ được sử dụng một lần.
        /// </summary>
        public async Task<bool> TryUseCodeAsync(
            string userId,
            string code,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId) ||
                string.IsNullOrWhiteSpace(code))
            {
                return false;
            }

            // Kiểm tra điều kiện tài khoản trước khi chấp nhận mã.
            var user = await _db.Users
                .AsNoTracking()
                .Where(x => x.Id == userId)
                .Select(x => new
                {
                    x.Role,
                    x.IsActive,
                    x.IsMfaEnabled,
                    x.Status
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (user == null ||
                !IsAdminOrStaff(user.Role) ||
                !IsAccountEligible(user.IsActive, user.Status) ||
                !user.IsMfaEnabled)
            {
                return false;
            }

            var normalizedCode = NormalizeCode(code);

            // Mã hợp lệ phải có đúng 16 ký tự Base32.
            if (normalizedCode.Length != 16 ||
                normalizedCode.Any(c => !Alphabet.Contains(c)))
            {
                return false;
            }

            var inputHash = HashCode(normalizedCode);
            var inputHashBytes = Convert.FromHexString(inputHash);

            // Chỉ lấy các mã chưa được sử dụng của tài khoản.
            var candidates = await _db.UserMfaRecoveryCodes
                .AsNoTracking()
                .Where(x =>
                    x.UserId == userId &&
                    x.UsedAt == null)
                .Select(x => new
                {
                    x.Id,
                    x.CodeHash
                })
                .ToListAsync(cancellationToken);

            int? matchedId = null;

            // So sánh hash theo thời gian cố định.
            foreach (var candidate in candidates)
            {
                byte[] storedHashBytes;

                try
                {
                    storedHashBytes =
                        Convert.FromHexString(candidate.CodeHash);
                }
                catch (FormatException)
                {
                    // Bỏ qua bản ghi hash không hợp lệ.
                    continue;
                }

                if (storedHashBytes.Length != inputHashBytes.Length)
                {
                    continue;
                }

                if (CryptographicOperations.FixedTimeEquals(
                    inputHashBytes,
                    storedHashBytes))
                {
                    matchedId = candidate.Id;
                    break;
                }
            }

            if (!matchedId.HasValue)
            {
                return false;
            }

            var now = DateTime.UtcNow;

            // Cập nhật có điều kiện để chống sử dụng đồng thời.
            // Chỉ request đầu tiên cập nhật thành công mới được chấp nhận.
            var affectedRows = await _db.UserMfaRecoveryCodes
                .Where(x =>
                    x.Id == matchedId.Value &&
                    x.UserId == userId &&
                    x.UsedAt == null)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        x => x.UsedAt,
                        now),
                    cancellationToken);

            return affectedRows == 1;
        }

        /// <summary>
        /// Đếm số mã khôi phục còn sử dụng được.
        /// </summary>
        public Task<int> GetRemainingCountAsync(
            string userId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Task.FromResult(0);
            }

            return _db.UserMfaRecoveryCodes
                .AsNoTracking()
                .CountAsync(
                    x => x.UserId == userId && x.UsedAt == null,
                    cancellationToken);
        }

        /// <summary>
        /// Vô hiệu hóa toàn bộ mã khôi phục của tài khoản.
        /// Dùng khi reset MFA hoặc trong quy trình quản trị được phép.
        /// </summary>
        public Task<int> InvalidateAllAsync(
            string userId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Task.FromResult(0);
            }

            return _db.UserMfaRecoveryCodes
                .Where(x => x.UserId == userId)
                .ExecuteDeleteAsync(cancellationToken);
        }

        private static bool IsAdminOrStaff(string? role)
        {
            return string.Equals(
                       role,
                       "Admin",
                       StringComparison.OrdinalIgnoreCase)
                   ||
                   string.Equals(
                       role,
                       "Staff",
                       StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsAccountEligible(
            bool isActive,
            string? status)
        {
            if (!isActive)
            {
                return false;
            }

            return !string.Equals(
                       status,
                       "Locked",
                       StringComparison.OrdinalIgnoreCase)
                   &&
                   !string.Equals(
                       status,
                       "Deleted",
                       StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Sinh mã ngẫu nhiên 80 bit, gồm 16 ký tự Base32.
        /// Định dạng XXXX-XXXX-XXXX-XXXX.
        /// </summary>
        private static string GenerateRandomCode()
        {
            var bytes = RandomNumberGenerator.GetBytes(10);

            var rawCode = EncodeBase32(bytes);

            return string.Join(
                "-",
                Enumerable.Range(0, 4)
                    .Select(i => rawCode.Substring(i * 4, 4)));
        }

        private static string EncodeBase32(byte[] data)
        {
            var result = new StringBuilder();

            var buffer = 0;
            var bitsLeft = 0;

            foreach (var value in data)
            {
                buffer = (buffer << 8) | value;
                bitsLeft += 8;

                while (bitsLeft >= 5)
                {
                    bitsLeft -= 5;

                    var index = (buffer >> bitsLeft) & 31;

                    result.Append(Alphabet[index]);
                }
            }

            if (bitsLeft > 0)
            {
                var index = (buffer << (5 - bitsLeft)) & 31;
                result.Append(Alphabet[index]);
            }

            return result.ToString();
        }

        private static string NormalizeCode(string code)
        {
            return new string(
                code.Trim()
                    .Where(c =>
                        c != '-' &&
                        !char.IsWhiteSpace(c))
                    .Select(char.ToUpperInvariant)
                    .ToArray());
        }

        private static string HashCode(string code)
        {
            var normalizedCode = NormalizeCode(code);

            var bytes = Encoding.UTF8.GetBytes(normalizedCode);

            var hash = SHA256.HashData(bytes);

            return Convert.ToHexString(hash);
        }
    }
}
