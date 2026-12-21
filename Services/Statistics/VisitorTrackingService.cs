
using System.Collections.Concurrent;

namespace ThuVienDienTuApi.Services.Statistics
{
    public sealed class VisitorTrackingService
    {
        private static readonly TimeSpan SessionTimeout =
            TimeSpan.FromMinutes(30);

        private static readonly TimeSpan OnlineTimeout =
            TimeSpan.FromMinutes(5);

        private static readonly TimeSpan CleanupTimeout =
            TimeSpan.FromMinutes(35);

        private readonly ConcurrentDictionary<string, VisitorState>
            _visitors = new();

        /// <summary>
        /// Ghi nhận heartbeat.
        /// Trả về true nếu đây là phiên truy cập mới.
        /// </summary>
        public async Task<bool> TouchAsync(
            string visitorId,
            string? userId,
            Func<Task> onNewSession)
        {
            var state = _visitors.GetOrAdd(
                visitorId,
                _ => new VisitorState());

            await state.Gate.WaitAsync();

            try
            {
                var now = DateTime.UtcNow;

                var isNewSession =
                    state.LastSessionActivityUtc == null ||
                    now - state.LastSessionActivityUtc.Value
                        >= SessionTimeout;

                // Chỉ tăng lượt truy cập khi bắt đầu phiên mới.
                // Nếu lưu DB lỗi, không cập nhật thời gian phiên.
                if (isNewSession)
                {
                    await onNewSession();
                }

                state.LastSessionActivityUtc = now;
                state.LastSeenUtc = now;
                state.UserId = userId;

                return isNewSession;
            }
            finally
            {
                state.Gate.Release();
            }
        }

        /// <summary>
        /// Lấy số người online và số tài khoản hoạt động.
        /// </summary>
        public FooterOnlineSnapshot GetSnapshot()
        {
            var now = DateTime.UtcNow;
            var cleanupBefore = now - CleanupTimeout;
            var onlineBefore = now - OnlineTimeout;

            // Dọn các visitor không còn hoạt động.
            foreach (var item in _visitors)
            {
                var state = item.Value;

                if (state.LastSeenUtc < cleanupBefore)
                {
                    ((ICollection<KeyValuePair<string, VisitorState>>)
                        _visitors).Remove(
                        new KeyValuePair<string, VisitorState>(
                            item.Key,
                            state));
                }
            }

            var onlineVisitors = 0;

            var activeUserIds = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var state in _visitors.Values)
            {
                if (state.LastSeenUtc < onlineBefore)
                    continue;

                onlineVisitors++;

                if (!string.IsNullOrWhiteSpace(state.UserId))
                {
                    activeUserIds.Add(state.UserId);
                }
            }

            return new FooterOnlineSnapshot
            {
                OnlineVisitors = onlineVisitors,
                ActiveMembers = activeUserIds.Count
            };
        }

        private sealed class VisitorState
        {
            public SemaphoreSlim Gate { get; } = new(1, 1);

            public DateTime? LastSessionActivityUtc { get; set; }

            public DateTime LastSeenUtc { get; set; }

            public string? UserId { get; set; }
        }
    }

    public sealed class FooterOnlineSnapshot
    {
        public int OnlineVisitors { get; set; }

        public int ActiveMembers { get; set; }
    }
}
