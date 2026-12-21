using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models.Cart;

namespace ThuVienDienTuApi.ApiControllers
{
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [ApiController]
    [Route("api/cart")]
    public class CartApiController : ControllerBase
    {
        private readonly AppDbContext _context;

        // =====================================================
        // 🔐 PAGINATION LIMITS - PRODUCTION HARDENING
        // =====================================================
        private const int MinPage = 1;
        private const int MaxPage = 100000;

        private const int MinPageSize = 1;
        private const int MaxPageSize = 100;

        public CartApiController(AppDbContext context)
        {
            _context = context;
        }

        private string? GetUserId()
        {
            return User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }

        // =====================================================
        // 📚 GET CART (WITH PAGINATION)
        // =====================================================
        [HttpGet]
        public IActionResult GetCart(int page = 1, int pageSize = 20)
        {
            var userId = GetUserId();

            if (userId == null)
                return Unauthorized();

            // =================================================
            // 🔐 HARDEN PAGINATION
            // Không cho client gửi page/pageSize quá lớn
            // =================================================
            page = Math.Clamp(page, MinPage, MaxPage);
            pageSize = Math.Clamp(pageSize, MinPageSize, MaxPageSize);

            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var now = DateTime.UtcNow;

            var query = _context.CartItems
                .AsNoTracking()
                .Include(i => i.Cart)
                .Include(i => i.Book)
                    .ThenInclude(b => b.Author)
                .Where(i =>
                    i.Cart.UserId == userId &&
                    !i.Cart.IsCheckedOut &&
                    !_context.UserBookReads.Any(r =>
                        r.UserId == userId &&
                        r.BookId == i.BookId &&
                        r.IsReading
                    ) &&
                    !_context.BookRentals.Any(r =>
                        r.UserId == userId &&
                        r.BookId == i.BookId &&
                        r.IsActive &&
                        r.ExpireDate > now
                    )
                );

            var totalItems = query.Count();

            var items = query
                .OrderByDescending(i => i.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(i => new
                {
                    i.Id,
                    i.BookId,

                    title = i.Book.Title,
                    type = i.Book.Type,
                    slug = i.Book.Slug,

                    author = i.Book.Author != null
                        ? i.Book.Author.Name
                        : null,

                    imageUrl = i.Book.Image != null
                        ? baseUrl + i.Book.Image
                        : null
                })
                .ToList();

            return Ok(new
            {
                page,
                pageSize,
                totalItems,
                totalPages = (int)Math.Ceiling(
                    totalItems / (double)pageSize
                ),
                items
            });
        }

        // =====================================================
        // 🛒 CART COUNT
        // =====================================================
        [HttpGet("count")]
        public IActionResult CartCount()
        {
            var userId = GetUserId();

            if (userId == null)
                return Unauthorized();

            var now = DateTime.UtcNow;

            var count = _context.CartItems
                .AsNoTracking()
                .Count(c =>
                    c.Cart.UserId == userId &&
                    !c.Cart.IsCheckedOut &&
                    !_context.UserBookReads.Any(r =>
                        r.UserId == userId &&
                        r.BookId == c.BookId &&
                        r.IsReading
                    ) &&
                    !_context.BookRentals.Any(r =>
                        r.UserId == userId &&
                        r.BookId == c.BookId &&
                        r.IsActive &&
                        r.ExpireDate > now
                    )
                );

            return Ok(new { count });
        }

        // =====================================================
        // ➕ ADD TO CART
        // =====================================================
        [HttpPost("add/{bookId}")]
        public IActionResult AddToCart(string bookId)
        {
            var userId = GetUserId();

            if (userId == null)
                return Unauthorized();

            // =================================================
            // 🔐 VALIDATE BOOK ID
            // =================================================
            if (string.IsNullOrWhiteSpace(bookId))
                return BadRequest(new
                {
                    message = "BookId không hợp lệ."
                });

            var now = DateTime.UtcNow;

            var book = _context.Books
                .AsNoTracking()
                .FirstOrDefault(b =>
                    b.Id == bookId &&
                    !b.IsDeleted
                );

            if (book == null)
                return NotFound(new
                {
                    message = "Sách không tồn tại."
                });

            // =================================================
            // ❌ Không cho thêm nếu đang đọc
            // =================================================
            var reading = _context.UserBookReads
                .AsNoTracking()
                .Any(r =>
                    r.UserId == userId &&
                    r.BookId == bookId &&
                    r.IsReading
                );

            if (reading)
                return BadRequest(new
                {
                    message = "Bạn đang đọc sách này."
                });

            // =================================================
            // ❌ Không cho thêm nếu đã thuê
            // =================================================
            var rented = _context.BookRentals
                .AsNoTracking()
                .Any(r =>
                    r.UserId == userId &&
                    r.BookId == bookId &&
                    r.IsActive &&
                    r.ExpireDate > now
                );

            if (rented)
                return BadRequest(new
                {
                    message = "Bạn đã thuê sách này."
                });

            // =================================================
            // 🛒 Lấy cart hiện tại
            // =================================================
            var cart = _context.Carts
                .Include(c => c.Items)
                .FirstOrDefault(c =>
                    c.UserId == userId &&
                    !c.IsCheckedOut
                );

            if (cart == null)
            {
                cart = new Cart
                {
                    UserId = userId
                };

                _context.Carts.Add(cart);
                _context.SaveChanges();
            }

            // =================================================
            // ❌ Tránh thêm sách trùng
            // =================================================
            var exists = _context.CartItems
                .AsNoTracking()
                .Any(i =>
                    i.CartId == cart.Id &&
                    i.BookId == bookId
                );

            if (exists)
                return BadRequest(new
                {
                    message = "Sách đã có trong giỏ."
                });

            // =================================================
            // 🔐 CART LIMIT
            // =================================================
            var count = _context.CartItems
                .AsNoTracking()
                .Count(i => i.CartId == cart.Id);

            if (count >= 50)
                return BadRequest(new
                {
                    message = "Giỏ sách tối đa 50 cuốn."
                });

            // =================================================
            // ➕ ADD ITEM
            // =================================================
            var item = new CartItem
            {
                CartId = cart.Id,
                BookId = bookId
            };

            _context.CartItems.Add(item);
            _context.SaveChanges();

            return Ok(new
            {
                message = "Đã thêm vào giỏ."
            });
        }

        // =====================================================
        // ❌ REMOVE FROM CART
        // =====================================================
        [HttpDelete("remove/{id}")]
        public IActionResult RemoveItem(int id)
        {
            var userId = GetUserId();

            if (userId == null)
                return Unauthorized();

            var item = _context.CartItems
                .Include(i => i.Cart)
                .FirstOrDefault(i =>
                    i.Id == id &&
                    i.Cart.UserId == userId
                );

            if (item == null)
                return NotFound(new
                {
                    message = "Sách không tồn tại trong giỏ."
                });

            _context.CartItems.Remove(item);
            _context.SaveChanges();

            return Ok(new
            {
                message = "Đã xóa khỏi giỏ."
            });
        }

        // =====================================================
        // 🧹 CLEAR CART
        // =====================================================
        [HttpDelete("clear")]
        public IActionResult ClearCart()
        {
            var userId = GetUserId();

            if (userId == null)
                return Unauthorized();

            var items = _context.CartItems
                .Include(i => i.Cart)
                .Where(i =>
                    i.Cart.UserId == userId &&
                    !i.Cart.IsCheckedOut
                )
                .ToList();

            _context.CartItems.RemoveRange(items);
            _context.SaveChanges();

            return Ok(new
            {
                message = "Đã xóa toàn bộ giỏ sách."
            });
        }
    }
}