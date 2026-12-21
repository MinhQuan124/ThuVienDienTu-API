
    using System.Security.Cryptography;
    using System.Text;
    using Microsoft.Extensions.Caching.Memory;

    namespace ThuVienDienTuApi.Services.Security;

    public sealed class LoginAttemptService : ILoginAttemptService, IDisposable
    {
        private const int MaxFailedAttempts = 5;
        private const int MaxCacheEntries = 10_000;
        private const int LockStripeCount = 256;

        private static readonly TimeSpan LockoutDuration =
            TimeSpan.FromMinutes(15);

        private static readonly TimeSpan CacheLifetime =
            TimeSpan.FromHours(1);

        // Cache riêng để có thể giới hạn dung lượng mà không ảnh hưởng
        // đến IMemoryCache được các service khác sử dụng.
        private readonly MemoryCache _cache;

        // Các khóa đồng bộ được tạo cố định, không tăng vô hạn theo số request.
        private readonly object[] _locks;

        private bool _disposed;

        public LoginAttemptService()
        {
            _cache = new MemoryCache(new MemoryCacheOptions
            {
                SizeLimit = MaxCacheEntries,
                CompactionPercentage = 0.20
            });

            _locks = Enumerable.Range(0, LockStripeCount)
                .Select(_ => new object())
                .ToArray();
        }

        private sealed class LoginAttemptState
        {
            public int FailedCount { get; set; }

            public DateTime? LockoutEndUtc { get; set; }
        }

        // =========================================================
        // CHUẨN HÓA KHÓA VÀ KHÔNG LƯU EMAIL/IP THÔ TRONG CACHE
        // =========================================================

        private static string CreateCacheKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                throw new ArgumentException(
                    "Login attempt key không hợp lệ.",
                    nameof(key));

            var bytes = Encoding.UTF8.GetBytes(key.Trim());
            var hash = SHA256.HashData(bytes);

            return Convert.ToHexString(hash);
        }

        private object GetLock(string cacheKey)
        {
            var index = (int)(
                Convert.ToUInt32(cacheKey.Substring(0, 8), 16)
                % LockStripeCount);

            return _locks[index];
        }

        private void EnsureNotDisposed()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
        }

        // =========================================================
        // CACHE OPTIONS
        // =========================================================

        private static MemoryCacheEntryOptions CreateCacheOptions()
        {
            return new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = CacheLifetime,
                Size = 1
            };
        }

        // =========================================================
        // KIỂM TRA KHÓA
        // =========================================================

        public bool IsLocked(string key)
        {
            EnsureNotDisposed();

            var cacheKey = CreateCacheKey(key);

            lock (GetLock(cacheKey))
            {
                if (!_cache.TryGetValue(
                        cacheKey,
                        out LoginAttemptState? state) ||
                    state == null)
                {
                    return false;
                }

                if (!state.LockoutEndUtc.HasValue)
                    return false;

                var now = DateTime.UtcNow;

                if (state.LockoutEndUtc.Value <= now)
                {
                    _cache.Remove(cacheKey);
                    return false;
                }

                return true;
            }
        }

        // =========================================================
        // GHI NHẬN LẦN THẤT BẠI
        // =========================================================

        public int RegisterFailedAttempt(string key)
        {
            EnsureNotDisposed();

            var cacheKey = CreateCacheKey(key);

            lock (GetLock(cacheKey))
            {
                var now = DateTime.UtcNow;

                if (!_cache.TryGetValue(
                        cacheKey,
                        out LoginAttemptState? state) ||
                    state == null)
                {
                    state = new LoginAttemptState();
                }

                // Nếu vẫn đang khóa, không tăng số lần và không kéo dài khóa.
                if (state.LockoutEndUtc.HasValue &&
                    state.LockoutEndUtc.Value > now)
                {
                    return state.FailedCount;
                }

                // Hết thời gian khóa: bắt đầu chu kỳ mới.
                if (state.LockoutEndUtc.HasValue &&
                    state.LockoutEndUtc.Value <= now)
                {
                    state = new LoginAttemptState();
                }

                state.FailedCount++;

                if (state.FailedCount >= MaxFailedAttempts)
                {
                    state.LockoutEndUtc = now.Add(LockoutDuration);
                }

                _cache.Set(
                    cacheKey,
                    state,
                    CreateCacheOptions());

                return state.FailedCount;
            }
        }

        // =========================================================
        // RESET KHI ĐĂNG NHẬP THÀNH CÔNG
        // =========================================================

        public void Reset(string key)
        {
            EnsureNotDisposed();

            var cacheKey = CreateCacheKey(key);

            lock (GetLock(cacheKey))
            {
                _cache.Remove(cacheKey);
            }
        }

        // =========================================================
        // LẤY THỜI ĐIỂM MỞ KHÓA
        // =========================================================

        public DateTime? GetLockoutEnd(string key)
        {
            EnsureNotDisposed();

            var cacheKey = CreateCacheKey(key);

            lock (GetLock(cacheKey))
            {
                if (!_cache.TryGetValue(
                        cacheKey,
                        out LoginAttemptState? state) ||
                    state == null)
                {
                    return null;
                }

                if (!state.LockoutEndUtc.HasValue)
                    return null;

                if (state.LockoutEndUtc.Value <= DateTime.UtcNow)
                {
                    _cache.Remove(cacheKey);
                    return null;
                }

                return state.LockoutEndUtc;
            }
        }

        // =========================================================
        // LẤY SỐ LẦN SAI
        // =========================================================

        public int GetFailedCount(string key)
        {
            EnsureNotDisposed();

            var cacheKey = CreateCacheKey(key);

            lock (GetLock(cacheKey))
            {
                if (!_cache.TryGetValue(
                        cacheKey,
                        out LoginAttemptState? state) ||
                    state == null)
                {
                    return 0;
                }

                if (state.LockoutEndUtc.HasValue &&
                    state.LockoutEndUtc.Value <= DateTime.UtcNow)
                {
                    _cache.Remove(cacheKey);
                    return 0;
                }

                return state.FailedCount;
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _cache.Dispose();
        }
    }
