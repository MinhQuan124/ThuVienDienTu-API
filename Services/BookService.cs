using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.DTOs.Borrow;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Services.Interfaces;

namespace ThuVienDienTuApi.Services
{
    public class BookService : IBookService
    {
        private readonly AppDbContext _db;

        public BookService(AppDbContext db)
        {
            _db = db;
        }

        public async Task<BookStatusDto> GetBookStatus(
      string userId,
      string bookId)
        {
            /*
            ========================
            BORROW ACTIVE
            ========================
            */

            var borrow =
                await _db.BookBorrows
                .Where(x =>
                    x.UserId == userId &&
                    x.BookId == bookId &&
                    x.Status == BorrowStatus.Borrowed)
                .OrderByDescending(x => x.BorrowDate)
                .FirstOrDefaultAsync();


            /*
            ========================
            RENT ACTIVE
            ========================
            */

            var rental =
     await _db.BookRentals
     .Where(x =>
         x.UserId == userId &&
         x.BookId == bookId &&
         x.IsActive &&
         x.ExpireDate > DateTime.UtcNow)
     .FirstOrDefaultAsync();


            /*
            ========================
            READING ACTIVE
            ========================
            */

            var reading =
                await _db.UserBookReads
                .Where(x =>
                    x.UserId == userId &&
                    x.BookId == bookId &&
                    x.IsReading)
                .OrderByDescending(x => x.UpdatedAt)
                .FirstOrDefaultAsync();


            /*
            ========================
            FINAL STATUS
            ========================
            */

            return new BookStatusDto
            {
                /*
                borrow
                */

                IsBorrowed = borrow != null,

                BorrowId = borrow?.Id,

                BorrowDueDate = borrow?.DueDate,


                /*
                rent
                */

                IsRented = rental != null,

                ExpiredAt =
                    rental?.ExpireDate
                    ?? borrow?.DueDate,


                /*
                reading
                */

                IsReading = reading != null,

                LastPage = reading?.LastPage ?? 1
            };
        }
    }
}