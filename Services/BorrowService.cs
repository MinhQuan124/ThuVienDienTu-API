using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Services
{
    public class BorrowService : IBorrowService
    {
        private readonly AppDbContext _context;
        private readonly IMembershipService _membership;

        private readonly INotificationService _notification;
        private readonly IExpireService _expireService;
        private readonly WalletService _walletService;
        public BorrowService(
      AppDbContext context,
      IMembershipService membership,
      INotificationService notification,
      IExpireService expireService,
      WalletService walletService)
        {
            _context = context;
            _membership = membership;
            _notification = notification;
            _expireService = expireService;
            _walletService = walletService;
        }

        // =====================================================
        // BORROW BOOK
        // =====================================================

public async Task<BookBorrow> BorrowBook(
    string userId,
    string bookId,
    string format)
        {
            await _expireService.HandleExpireAsync();

            using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                /*
                =========================
                LOCK BOOK
                =========================
                */
                var book =
                    await _context.Books
                    .FromSqlRaw(@"
                SELECT * FROM Books WITH (UPDLOCK, ROWLOCK)
                WHERE Id = {0} AND IsDeleted = 0
            ", bookId)
                    .FirstOrDefaultAsync();

                if (book == null)
                    throw new Exception("Sách không tồn tại");

                /*
                =========================
                MEMBERSHIP
                =========================
                */
                var plan =
                    await _membership.GetActivePlan(userId)
                    ?? throw new Exception("Bạn cần đăng ký gói");

                /*
                =========================
                ANTI DUPLICATE
                =========================
                */
                var alreadyBorrowed =
                    await _context.BookBorrows.AnyAsync(x =>
                        x.UserId == userId &&
                        x.BookId == bookId &&
                        x.Status == BorrowStatus.Borrowed);

                if (alreadyBorrowed)
                    throw new Exception("Bạn đang mượn sách này");

                /*
                =========================
                ANTI SPAM
                =========================
                */
                var lastBorrow =
                    await _context.BookBorrows
                    .Where(x =>
                        x.UserId == userId &&
                        x.BookId == bookId &&
                        x.BorrowDate != null)
                    .OrderByDescending(x => x.BorrowDate)
                    .FirstOrDefaultAsync();

                if (lastBorrow?.BorrowDate != null)
                {
                    var diff =
                        DateTime.UtcNow -
                        lastBorrow.BorrowDate.Value;

                    if (diff.TotalMinutes < 2)
                    {
                        throw new Exception(
                            "Bạn vừa mượn sách này, vui lòng thử lại sau");
                    }
                }

                /*
                =========================
                FORMAT
                =========================
                */
                var borrowFormat =
                    format == "physical"
                        ? BookFormat.Physical
                        : BookFormat.Ebook;

                /*
                =========================
                EBOOK
                =========================
                */
                if (borrowFormat == BookFormat.Ebook)
                {
                    if (plan.MaxBooksPerMonth == 0)
                    {
                        throw new Exception(
                            "Gói không hỗ trợ sách điện tử");
                    }

                    var now = DateTime.UtcNow;

                    var borrowedThisMonth =
                        await _context.BookBorrows.CountAsync(x =>
                            x.UserId == userId &&
                            x.Format == BookFormat.Ebook &&
                            x.BorrowDate != null &&
                            x.Status != BorrowStatus.Reserved &&
                            x.BorrowDate.Value.Year == now.Year &&
                            x.BorrowDate.Value.Month == now.Month);

                    if (borrowedThisMonth >= plan.MaxBooksPerMonth)
                    {
                        throw new Exception(
                            "Bạn đã hết lượt mượn ebook trong tháng");
                    }

                    var currentReading =
                        await _context.BookBorrows.CountAsync(x =>
                            x.UserId == userId &&
                            x.Format == BookFormat.Ebook &&
                            x.Status == BorrowStatus.Borrowed);

                    if (currentReading >= plan.MaxConcurrentReading)
                    {
                        throw new Exception(
                            "Bạn đã đạt giới hạn đọc cùng lúc");
                    }

                    if (book.Quantity <= 0)
                    {
                        throw new Exception("Sách đã hết");
                    }

                    book.Quantity--;
                }

                /*
                =========================
                PHYSICAL
                =========================
                */
                if (borrowFormat == BookFormat.Physical)
                {
                    if (!plan.AllowPhysicalBooks)
                    {
                        throw new Exception(
                            "Gói không hỗ trợ sách giấy");
                    }

                    var currentBorrowed =
                        await _context.BookBorrows.CountAsync(x =>
                            x.UserId == userId &&
                            x.Format == BookFormat.Physical &&
                            x.Status == BorrowStatus.Borrowed);

                    if (currentBorrowed >= plan.MaxPhysicalBooks)
                    {
                        throw new Exception(
                            "Bạn đã đạt giới hạn mượn sách giấy");
                    }

                    if (book.Quantity <= 0)
                    {
                        throw new Exception("Sách giấy đã hết");
                    }

                    book.Quantity--;
                }

                /*
                =========================
                CREATE BORROW
                =========================
                */
                var borrow = new BookBorrow
                {
                    UserId = userId,
                    BookId = bookId,
                    Format = borrowFormat,
                    Status = BorrowStatus.Borrowed,
                    BorrowDate = DateTime.UtcNow,
                    DueDate = DateTime.UtcNow
                        .AddDays(plan.MaxBorrowDays)
                };

                _context.BookBorrows.Add(borrow);

                await _context.SaveChangesAsync();

                /*
                =========================
                WALLET TRANSACTION
                =========================
                */
                await _walletService.AddTransaction(
                    userId,
                    0,
                    TransactionTypes.BorrowBook,
                    $"Mượn sách: {book.Title}",
                    borrow.Id,
                    "borrow"
                );

                await transaction.CommitAsync();

                /*
                =========================
                NOTIFICATION
                =========================
                */
                await _notification.CreateAsync(
                    userId,
                    "borrow",
                    "Mượn sách thành công",
                    $"Bạn đã mượn \"{book.Title}\"",
                    targetId: borrow.Id,
                    url: $"/books/{book.Type}/{book.Slug}",
                    dedupKey: $"borrow_{borrow.Id}"
                );

                return borrow;
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }





        // =====================================================
        // RETURN BOOK
        // =====================================================

public async Task ReturnBook(
    string userId,
    string borrowId)
        {
            using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var borrow =
                    await _context.BookBorrows
                    .Include(x => x.Book)
                    .FirstOrDefaultAsync(x =>
                        x.Id == borrowId &&
                        x.UserId == userId);

                if (borrow == null)
                {
                    throw new Exception("Không tìm thấy borrow");
                }

                if (borrow.Status != BorrowStatus.Borrowed)
                {
                    throw new Exception(
                        "Sách đã được trả hoặc không hợp lệ");
                }

                var now = DateTime.UtcNow;

                /*
                =====================
                UPDATE STATUS
                =====================
                */
                borrow.ReturnDate = now;

                DateTime? dueDate = borrow.DueDate;

                var isLate =
                    dueDate.HasValue &&
                    dueDate.Value < now;

                borrow.Status =
                    isLate
                        ? BorrowStatus.Late
                        : BorrowStatus.Returned;

                /*
                =====================
                LATE FEE
                =====================
                */
                if (isLate)
                {
                    int overdueDays =
                        (now.Date - dueDate!.Value.Date).Days;

                    overdueDays =
                        Math.Max(1, overdueDays);

                    int lateFee =
                        overdueDays * 1000;

                    await _walletService.AddTransaction(
                        userId,
                        -lateFee,
                        TransactionTypes.LateFee,
                        $"Phạt trả trễ: {borrow.Book?.Title}",
                        borrow.Id,
                        "borrow"
                    );
                }

                /*
                =====================
                RESTORE QUANTITY
                =====================
                */
                if (borrow.Book != null)
                {
                    borrow.Book.Quantity++;
                }

                /*
                =====================
                STOP READING
                =====================
                */
                var reading =
                    await _context.UserBookReads
                    .FirstOrDefaultAsync(x =>
                        x.UserId == userId &&
                        x.BookId == borrow.BookId);

                if (reading != null)
                {
                    reading.IsReading = false;
                    reading.EndedAt = now;
                    reading.UpdatedAt = now;
                }

                /*
                =====================
                QUEUE
                =====================
                */
                BookBorrow? next =
                    await _context.BookBorrows
                    .Include(x => x.Book)
                    .Where(x =>
                        x.BookId == borrow.BookId &&
                        x.Status == BorrowStatus.Reserved)
                    .OrderBy(x => x.QueuePosition)
                    .FirstOrDefaultAsync();

                if (next != null)
                {
                    var plan =
                        await _membership.GetActivePlan(next.UserId)
                        ?? throw new Exception("Membership không hợp lệ");

                    next.Status =
                        BorrowStatus.Borrowed;

                    next.BorrowDate = now;

                    next.DueDate =
                        now.AddDays(plan.MaxBorrowDays);

                    next.QueuePosition = null;

                    if (next.Book != null &&
                        next.Book.Quantity > 0)
                    {
                        next.Book.Quantity--;
                    }

                    /*
                    =====================
                    AUTO TRANSACTION
                    =====================
                    */
                    await _walletService.AddTransaction(
                        next.UserId,
                        0,
                        TransactionTypes.BorrowBook,
                        $"Mượn sách từ hàng chờ: {next.Book?.Title}",
                        next.Id,
                        "borrow"
                    );
                }

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                /*
                =====================
                NOTIFICATION
                =====================
                */
                if (next != null)
                {
                    await _notification.CreateAsync(
                        next.UserId,
                        "queue_ready",
                        "Đã đến lượt bạn",
                        $"\"{next.Book?.Title}\" đã sẵn sàng để mượn",
                        targetId: next.Id,
                        url: $"/books/{next.Book?.Type}/{next.Book?.Slug}",
                        priority: 10,
                        dedupKey: $"queue_ready_{next.Id}"
                    );
                }

                await _notification.CreateAsync(
                    userId,
                    "return",
                    "Đã trả sách",
                    $"Bạn đã trả \"{borrow.Book?.Title}\"",
                    targetId: borrow.Id,
                    url: $"/books/{borrow.Book?.Type}/{borrow.Book?.Slug}",
                    dedupKey: $"return_{borrow.Id}"
                );
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }



        // =====================================================
        // LIST USER BORROW
        // =====================================================

        public async Task<List<BookBorrow>> GetUserBorrows(
            string userId)
        {
            await _expireService.HandleExpireAsync();
            return await _context.BookBorrows
                .Include(x => x.Book)
                .Where(x =>
                    x.UserId == userId)
                .OrderByDescending(x =>
                    x.CreatedAt)
                .ToListAsync();
        }


        // =====================================================
        // RESERVE ONLY
        // =====================================================

public async Task<BookBorrow> ReserveBook(
    string userId,
    string bookId)
        {
            var alreadyReserved =
                await _context.BookBorrows.AnyAsync(x =>
                    x.UserId == userId &&
                    x.BookId == bookId &&
                    x.Status == BorrowStatus.Reserved);

            if (alreadyReserved)
            {
                throw new Exception(
                    "Bạn đã đặt trước sách này");
            }

            var position =
                await _context.BookBorrows
                .CountAsync(x =>
                    x.BookId == bookId &&
                    x.Status == BorrowStatus.Reserved);

            var reserve =
                new BookBorrow
                {
                    UserId = userId,
                    BookId = bookId,
                    Status = BorrowStatus.Reserved,
                    Format = BookFormat.Physical,
                    QueuePosition = position + 1,
                    BorrowDate = DateTime.UtcNow,
                    CreatedAt = DateTime.UtcNow
                };

            _context.BookBorrows.Add(reserve);

            await _context.SaveChangesAsync();

            var book =
                await _context.Books
                .FirstOrDefaultAsync(x =>
                    x.Id == bookId);

            await _notification.CreateAsync(
                userId,
                "reserve",
                "Đặt trước thành công",
                $"Bạn đã đặt trước \"{book?.Title}\"",
                targetId: reserve.Id,
                url: $"/books/{book?.Type}/{book?.Slug}",
                dedupKey: $"reserve_{reserve.Id}"
            );

            return reserve;
        }

        public async Task<BookBorrow?> GetUserReservation(
    string userId,
    string bookId)
        {
            return await _context.BookBorrows
                .Where(x =>
                    x.UserId == userId &&
                    x.BookId == bookId &&
                    x.Status == BorrowStatus.Reserved)
                .OrderBy(x => x.QueuePosition)
                .FirstOrDefaultAsync();
        }

        public async Task CancelReservation(
      string userId,
      string borrowId)
        {
            var reserve =
                await _context.BookBorrows
                .Include(x => x.Book)
                .FirstOrDefaultAsync(x =>
                    x.Id == borrowId &&
                    x.UserId == userId &&
                    x.Status == BorrowStatus.Reserved);

            if (reserve == null)
                throw new Exception("Không tìm thấy reserve");


            _context.BookBorrows.Remove(reserve);

            await _context.SaveChangesAsync();



            /*
            reorder queue
            */

            var queue =
                await _context.BookBorrows
                .Where(x =>
                    x.BookId == reserve.BookId &&
                    x.Status == BorrowStatus.Reserved)
                .OrderBy(x => x.QueuePosition)
                .ToListAsync();


            int i = 1;

            foreach (var item in queue)
                item.QueuePosition = i++;


            await _context.SaveChangesAsync();



            /*
            notify cancel
            */

            await _notification.CreateAsync(

                userId,

                "cancel_reserve",

                "Đã hủy đặt trước",

                $"Bạn đã hủy giữ chỗ \"{reserve.Book?.Title}\"",

                targetId: reserve.Id,

                url: $"/books/{reserve.Book?.Type}/{reserve.Book?.Slug}",

                dedupKey: $"cancel_reserve_{reserve.Id}"

            );

            await _context.SaveChangesAsync();
        }
    }
}