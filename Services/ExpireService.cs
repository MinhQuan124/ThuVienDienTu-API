
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Services.Interfaces;

public class ExpireService : IExpireService
{
    private readonly AppDbContext _context;
    private readonly INotificationService _notification;
    private readonly ILogger<ExpireService> _logger;

    public ExpireService(
        AppDbContext context,
        INotificationService notification,
        ILogger<ExpireService> logger)
    {
        _context = context;
        _notification = notification;
        _logger = logger;
    }


    public async Task HandleExpireAsync()
    {
        var now = DateTime.UtcNow;

        // Lưu thông báo để gửi sau khi transaction hoàn tất.
        var pendingNotifications = new List<Func<Task>>();

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable);

        try
        {
            /*
            =====================================
            1. BORROW EXPIRE
            =====================================
            */

            var borrows = await _context.BookBorrows
                .Include(x => x.Book)
                .Where(x =>
                    x.Status == BorrowStatus.Borrowed &&
                    x.DueDate != null &&
                    x.DueDate < now)
                .ToListAsync();

            foreach (var b in borrows)
            {
                if (b.Status != BorrowStatus.Borrowed)
                    continue;

                b.Status = BorrowStatus.Returned;
                b.ReturnDate = now;

                // Mượn sách hết hạn: trả lại số lượng bản sách.
                if (b.Book != null)
                    b.Book.Quantity++;

                var userId = b.UserId;
                var bookTitle = b.Book?.Title ?? "Tài liệu";
                var bookUrl = $"/books/{b.Book?.Type}/{b.Book?.Slug}";
                var borrowId = b.Id;

                pendingNotifications.Add(() =>
                    _notification.CreateAsync(
                        userId,
                        "expired",
                        "Sách đã hết hạn",
                        $"\"{bookTitle}\" đã hết hạn mượn",
                        targetId: borrowId,
                        url: bookUrl,
                        dedupKey: $"expire_{borrowId}"
                    )
                );
            }

            /*
            =====================================
            2. RENTAL EXPIRE
            =====================================
            */

            var rentals = await _context.BookRentals
                .Include(x => x.Book)
                .Where(x =>
                    x.IsActive &&
                    x.ExpireDate < now)
                .ToListAsync();

            foreach (var r in rentals)
            {
                if (!r.IsActive)
                    continue;

                r.IsActive = false;

                // Thuê sách hết hạn: trả lại số lượng bản sách.
                if (r.Book != null)
                    r.Book.Quantity++;

                var userId = r.UserId;
                var bookTitle = r.Book?.Title ?? "Tài liệu";
                var bookUrl = $"/books/{r.Book?.Type}/{r.Book?.Slug}";
                var rentalId = r.Id;

                pendingNotifications.Add(() =>
                    _notification.CreateAsync(
                        userId,
                        "expired_rental",
                        "Sách thuê đã hết hạn",
                        $"\"{bookTitle}\" đã hết hạn thuê",
                        targetId: rentalId,
                        url: bookUrl,
                        dedupKey: $"expire_rent_{rentalId}"
                    )
                );
            }

            /*
            =====================================
            3. READING SESSION EXPIRE
            =====================================

            Chỉ tự động kết thúc phiên đọc khi:
            - Sách bật giới hạn người đọc đồng thời.
            - ReadingDurationDays từ 1 đến 365.
            - Phiên đọc đã quá thời hạn được cấu hình.

            Không xóa lịch sử đọc.
            Không thay đổi Book.Quantity.
            Giải phóng đúng BookReadingSlot.
            */

            var activeReads = await _context.UserBookReads
                .Include(x => x.Book)
                .Where(x =>
                    x.IsReading &&
                    x.EndedAt == null &&
                    x.Book != null &&
                    x.Book.IsConcurrentReadLimitEnabled &&
                    x.Book.ReadingDurationDays.HasValue &&
                    x.Book.ReadingDurationDays.Value >= 1 &&
                    x.Book.ReadingDurationDays.Value <= 365)
                .ToListAsync();

            // Tính thời hạn theo cấu hình riêng của từng tài liệu.
            var reads = activeReads
                .Where(x =>
                    x.StartedAt.AddDays(
                        x.Book!.ReadingDurationDays!.Value) <= now)
                .ToList();

            if (reads.Count > 0)
            {
                var expiredReadIds = reads
                    .Select(x => x.Id)
                    .ToHashSet();

                var expiredReadKeys = reads
                    .Select(x => (x.UserId, x.BookId))
                    .ToHashSet();

                var expiredBookIds = reads
                    .Select(x => x.BookId)
                    .Distinct()
                    .ToList();

                // Kết thúc phiên đọc, giữ nguyên lịch sử.
                foreach (var read in reads)
                {
                    read.IsReading = false;
                    read.EndedAt = now;
                    read.UpdatedAt = now;
                }

                /*
                 * Lấy slot thuộc các tài liệu có phiên vừa hết hạn.
                 *
                 * Không chỉ lấy IsOccupied == true:
                 * cần dọn cả slot đã bỏ chiếm chỗ nhưng vẫn còn
                 * UserBookReadId trỏ tới phiên đọc đã hết hạn.
                 */
                var slots = await _context.BookReadingSlots
                    .Where(s =>
                        expiredBookIds.Contains(s.BookId))
                    .ToListAsync();

                foreach (var slot in slots)
                {
                    bool shouldRelease = false;

                    if (slot.UserBookReadId.HasValue)
                    {
                        // Ưu tiên đối chiếu chính xác phiên đọc.
                        // Dọn cả liên kết cũ nếu slot đã IsOccupied = false.
                        shouldRelease = expiredReadIds.Contains(
                            slot.UserBookReadId.Value);
                    }
                    else if (slot.IsOccupied)
                    {
                        // Tương thích với slot cũ chưa có UserBookReadId.
                        shouldRelease =
                            !string.IsNullOrWhiteSpace(slot.UserId) &&
                            expiredReadKeys.Contains(
                                (slot.UserId, slot.BookId));
                    }

                    if (!shouldRelease)
                        continue;

                    slot.IsOccupied = false;
                    slot.UserBookReadId = null;
                    slot.UserId = null;
                    slot.ReleasedAt = now;
                    slot.UpdatedAt = now;
                }
            }

            /*
            =====================================
            4. SAVE & COMMIT
            =====================================
            */

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

        /*
        =====================================
        5. SEND NOTIFICATIONS AFTER COMMIT
        =====================================
        */

        foreach (var sendNotification in pendingNotifications)
        {
            try
            {
                await sendNotification();
            }
            catch (Exception ex)
            {
                // Không để lỗi thông báo ảnh hưởng
                // đến dữ liệu đã được commit.
                _logger.LogError(
                    ex,
                    "Không thể gửi thông báo hết hạn.");
            }
        }
    }

}
