using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using ThuVienDienTuApi.Models.DTO.Borrow;
using ThuVienDienTuApi.Models.DTOs.Borrow;
using ThuVienDienTuApi.Services;
using ThuVienDienTuApi.Services.Interfaces;
using ThuVienDienTuApi.Models.Enums;
using ThuVienDienTuApi.Data;
using Microsoft.EntityFrameworkCore;

namespace ThuVienDienTuApi.Controllers.Borrow
{
    [Authorize]
    [ApiController]
    [Route("api/borrow")]
    public class BorrowApiController : ControllerBase
    {

        private readonly IBorrowService _borrowService;
        private readonly IBookService _bookService;
        private readonly IMembershipService _membershipService;
        private readonly AppDbContext _context;
        public BorrowApiController(
            IBorrowService borrowService,
            IBookService bookService,
            IMembershipService membershipService,
            AppDbContext context)
        {
            _borrowService = borrowService;
            _bookService = bookService;
            _membershipService = membershipService;
            _context = context;
        }

        // =====================================================
        // BORROW BOOK
        // =====================================================

        [HttpPost]
        public async Task<IActionResult> BorrowBook(
     BorrowRequest request)
        {
            try
            {
                var userId =
                    User.FindFirstValue(
                        ClaimTypes.NameIdentifier);

                if (userId == null)
                    return Unauthorized();

                var result =
                    await _borrowService
                    .BorrowBook(
                        userId,
                        request.BookId,
                        request.Format
                    );

                return Ok(
                    new BorrowResponse
                    {
                        BorrowId = result.Id,

                        BookId = result.BookId,

                        Title =
                            result.Book?.Title
                            ?? "",

                        Status = result.Status,

                        BorrowDate =
                            result.BorrowDate,

                        DueDate =
                            result.DueDate,

                        QueuePosition =
                            result.QueuePosition
                    });
            }
            catch (Exception ex)
            {
                return BadRequest(
                    new
                    {
                        message = ex.Message
                    });
            }
        }

        // =====================================================
        // RETURN BOOK
        // =====================================================

        [HttpPost("return/{borrowId}")]
        public async Task<IActionResult> ReturnBook(
            string borrowId)
        {
            try
            {
                var userId =
                    User.FindFirstValue(
                        ClaimTypes.NameIdentifier);

                if (userId == null)
                    return Unauthorized();

                await _borrowService
                    .ReturnBook(userId, borrowId);

                return Ok(
                    new
                    {
                        message = "Đã trả sách"
                    });
            }
            catch (Exception ex)
            {
                return BadRequest(
                    new
                    {
                        message = ex.Message
                    });
            }
        }

        // =====================================================
        // LIST BORROWED BOOKS
        // =====================================================

        [HttpGet("me")]
        public async Task<IActionResult> MyBorrows()
        {
            var userId =
                User.FindFirstValue(
                    ClaimTypes.NameIdentifier);

            if (userId == null)
                return Unauthorized();


            var list =
                await _borrowService
                .GetUserBorrows(userId);


            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";


            var response =
                list.Select(x =>
                    new
                    {
                        borrowId = x.Id,

                        bookId = x.BookId,

                        title =
                            x.Book?.Title,

                        slug =
                            x.Book?.Slug,

                        type =
                            x.Book?.Type,


                        imageUrl =
                            !string.IsNullOrEmpty(x.Book?.Image)

                                ? $"{baseUrl}/{x.Book.Image.TrimStart('/')}"

                                : null,


                        status = x.Status,

                        borrowDate =
                            x.BorrowDate,

                        dueDate =
                            x.DueDate,

                        queuePosition =
                            x.QueuePosition,

                        remainingDays =
                            x.DueDate != null
                                ? (x.DueDate.Value - DateTime.UtcNow).Days
                                : 0
                    });


            return Ok(response);
        }

        // =====================================================
        // RESERVE BOOK ONLY
        // =====================================================
        [HttpPost("reserve")]
        public async Task<IActionResult> Reserve(
            BorrowRequest request)
        {
            try
            {
                var userId =
                    User.FindFirstValue(
                        ClaimTypes.NameIdentifier);

                if (userId == null)
                    return Unauthorized();

                var result =
                    await _borrowService
                    .ReserveBook(
                        userId,
                        request.BookId);

                return Ok(
                    new BorrowResponse
                    {
                        BorrowId =
                            result.Id,

                        BookId =
                            result.BookId,

                        // ✅ FIX
                        Status =
                            result.Status,

                        QueuePosition =
                            result.QueuePosition
                    });
            }
            catch (Exception ex)
            {
                return BadRequest(
                    new
                    {
                        message = ex.Message
                    });
            }
        }

        [HttpGet("{id}/status")]
        public async Task<IActionResult> GetBookStatus(string id)
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (userId == null)
                return Unauthorized();

            var status =
                await _bookService.GetBookStatus(userId, id);

            var membership =
                await _membershipService.GetMembershipInfo(userId);

            var remainingReading =
                await _membershipService.GetRemainingReadingSlots(userId);

            var remainingBorrow =
                await _membershipService.GetRemainingPhysicalSlots(userId);

            var maxBorrowDays =
                await _membershipService.GetMaxBorrowDays(userId);

            var maxPhysicalBooks =
                await _membershipService.GetMaxPhysicalBooks(userId);

            var maxReservations =
                await _membershipService.GetMaxReservations(userId);

            var remainingReservations =
                await _membershipService.GetRemainingReservations(userId);

            var reservation =
                await _borrowService.GetUserReservation(userId, id);

            /*
            =========================
            🔥 FIX: TÍNH LƯỢT MƯỢN THÁNG
            =========================
            */

            var now = DateTime.UtcNow;

            var ebookBorrowCount =
                await _context.BookBorrows.CountAsync(x =>
                    x.UserId == userId &&
                    x.Format == BookFormat.Ebook &&
                    x.BorrowDate != null &&
                    x.Status != BorrowStatus.Reserved &&
                    x.BorrowDate.Value.Year == now.Year &&
                    x.BorrowDate.Value.Month == now.Month);

            var maxBooksPerMonth =
                membership?.MaxBooksPerMonth ?? 0;

            var remainingBooksPerMonth =
                Math.Max(0, maxBooksPerMonth - ebookBorrowCount);

            /*
            =========================
            RESPONSE
            =========================
            */

            return Ok(new BookStatusResponse
            {
                IsReading = status?.IsReading ?? false,
                LastPage = status?.LastPage ?? 1,

                IsBorrowed = status?.IsBorrowed ?? false,
                BorrowId = status?.BorrowId,
                BorrowDueDate = status?.BorrowDueDate,

                IsReserved = reservation != null,
                QueuePosition = reservation?.QueuePosition,

                IsRented = status?.IsRented ?? false,
                ExpiredAt = status?.ExpiredAt,

                Membership = new MembershipInfoDto
                {
                    PlanName = membership?.PlanName ?? "Miễn phí",

                    MaxConcurrentReading =
                        membership?.MaxConcurrentReading ?? 0,

                    RemainingReadingSlots =
                        remainingReading,

                    MaxBooksPerMonth =
                        maxBooksPerMonth,

                    // ✅ FIX CHÍNH
                    RemainingBooksPerMonth =
                        remainingBooksPerMonth,

                    MaxBorrowPhysical =
                        maxPhysicalBooks,

                    RemainingBorrowPhysical =
                        remainingBorrow,

                    BorrowDurationDays =
                        maxBorrowDays,

                    MaxReservations =
                        maxReservations,

                    RemainingReservations =
                        remainingReservations,

                    AllowPhysicalBooks =
                        membership?.AllowPhysicalBooks ?? false
                }
            });
        }

        // =====================================================
        // CANCEL RESERVE
        // =====================================================

        [HttpDelete("reserve/{borrowId}")]
        public async Task<IActionResult> CancelReserve(string borrowId)
        {
            try
            {
                var userId =
                    User.FindFirstValue(
                        ClaimTypes.NameIdentifier);

                if (userId == null)
                    return Unauthorized();

                await _borrowService
                    .CancelReservation(userId, borrowId);

                return Ok(new
                {
                    message = "Đã hủy đặt trước"
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    message = ex.Message
                });
            }
        }

        [HttpGet("history")]
        public async Task<IActionResult> GetHistory()
        {
            var userId =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (userId == null)
                return Unauthorized();

            var list =
                await _borrowService.GetUserBorrows(userId);

            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";

            var response =
                list
                .OrderByDescending(x => x.BorrowDate)
                .Select(x => new
                {
                    id = x.Id,
                    bookId = x.BookId,
                    title = x.Book?.Title,
                    slug = x.Book?.Slug,
                    type = x.Book?.Type,

                    imageUrl =
                        !string.IsNullOrEmpty(x.Book?.Image)
                            ? $"{baseUrl}/{x.Book.Image.TrimStart('/')}"
                            : null,

                    format = x.Format,

                    status = x.Status, // Borrowed / Returned / Reserved

                    borrowDate = x.BorrowDate,
                    returnDate = x.ReturnDate,
                    dueDate = x.DueDate,

                    queuePosition = x.QueuePosition,

                    isOverdue =
                        x.DueDate != null &&
                        x.Status == BorrowStatus.Borrowed &&
                        x.DueDate < DateTime.UtcNow
                });

            return Ok(response);
        }
    }
}