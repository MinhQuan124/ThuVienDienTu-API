using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Extensions;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    [Route("api/authors")]
    [ApiController]
    public class AuthorsApiController : ControllerBase
    {
        private const int MinPage = 1;
        private const int MaxPage = 100_000;

        private const int MinPageSize = 1;
        private const int MaxPageSize = 100;

        private readonly AppDbContext _context;

        public AuthorsApiController(AppDbContext context)
        {
            _context = context;
        }

        // GET: api/authors?page=1&pageSize=20
        [HttpGet]
        public async Task<IActionResult> GetAllAuthors(
            int page = 1,
            int pageSize = 20)
        {
            /*
            =====================================
            PAGINATION HARD LIMIT
            =====================================

            Không cho client truyền page/pageSize
            quá lớn gây tiêu tốn tài nguyên DB.

            page:
                1 -> 100000

            pageSize:
                1 -> 100
            =====================================
            */

            page = Math.Clamp(
                page,
                MinPage,
                MaxPage);

            pageSize = Math.Clamp(
                pageSize,
                MinPageSize,
                MaxPageSize);

            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";

            /*
            =====================================
            BASE QUERY
            =====================================
            */

            var query =
                _context.Authors
                    .AsNoTracking()
                    .Where(a =>
                        a.Books.Any(b =>
                            !b.IsDeleted) ||
                        true);

            /*
            =====================================
            TOTAL
            =====================================
            */

            var totalAuthors =
                await query.CountAsync();

            var totalPages =
                (int)Math.Ceiling(
                    totalAuthors /
                    (double)pageSize);

            /*
            =====================================
            DATA
            =====================================
            */

            var authors =
                await query
                    .OrderBy(a => a.Name)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(a => new
                    {
                        a.Id,
                        a.Name,

                        AvatarUrl =
                            !string.IsNullOrEmpty(a.Avatar)
                                ? $"{baseUrl}{a.Avatar}"
                                : null,

                        a.Bio,
                        a.Slug,

                        BookCount =
                            a.Books.Count(b =>
                                !b.IsDeleted)
                    })
                    .ToListAsync();

            return Ok(new
            {
                page,
                pageSize,
                totalAuthors,
                totalPages,
                data = authors
            });
        }

        // GET DETAIL BY ID
        [HttpGet("{id}")]
        public async Task<IActionResult> GetAuthorById(
            string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    message = "ID tác giả không hợp lệ"
                });
            }

            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";

            var author =
                await _context.Authors
                    .AsNoTracking()
                    .Where(a =>
                        a.Id == id)
                    .Select(a => new
                    {
                        a.Id,
                        a.Name,
                        a.Avatar,
                        a.Bio,
                        a.Slug,

                        BookCount =
                            a.Books.Count(b =>
                                !b.IsDeleted),

                        Books =
                            a.Books
                                .Where(b =>
                                    !b.IsDeleted)
                                .Select(b => new
                                {
                                    b.Id,
                                    b.Title,
                                    b.Description,
                                    b.Type,
                                    b.Slug,

                                    ImageUrl =
                                        !string.IsNullOrEmpty(
                                            b.Image)
                                            ? $"{baseUrl}/uploads/books/{b.Image.Replace("/uploads/books/", "").TrimStart('/')}"
                                            : null,

                                    b.PublisherId
                                })
                                .ToList()
                    })
                    .FirstOrDefaultAsync();

            if (author == null)
            {
                return NotFound(new
                {
                    message =
                        "Không tìm thấy tác giả"
                });
            }

            return Ok(new
            {
                author.Id,
                author.Name,

                AvatarUrl =
                    !string.IsNullOrEmpty(author.Avatar)
                        ? $"{baseUrl}{author.Avatar}"
                        : null,

                author.Bio,
                author.Slug,
                author.BookCount,
                author.Books
            });
        }

        // GET DETAIL BY SLUG
        [HttpGet("slug/{slug}")]
        public async Task<IActionResult> GetAuthorBySlug(
            string slug)
        {
            if (string.IsNullOrWhiteSpace(slug))
            {
                return BadRequest(new
                {
                    message =
                        "Slug tác giả không hợp lệ"
                });
            }

            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";

            var author =
                await _context.Authors
                    .AsNoTracking()
                    .Where(a =>
                        a.Slug == slug)
                    .Select(a => new
                    {
                        a.Id,
                        a.Name,
                        a.Avatar,
                        a.Bio,
                        a.Slug,

                        BookCount =
                            a.Books.Count(b =>
                                !b.IsDeleted),

                        Books =
                            a.Books
                                .Where(b =>
                                    !b.IsDeleted)
                                .Select(b => new
                                {
                                    b.Id,
                                    b.Title,
                                    b.Description,
                                    b.Type,
                                    b.Slug,

                                    ImageUrl =
                                        !string.IsNullOrEmpty(
                                            b.Image)
                                            ? $"{baseUrl}/uploads/books/{b.Image.Replace("/uploads/books/", "").TrimStart('/')}"
                                            : null,

                                    b.PublisherId
                                })
                                .ToList()
                    })
                    .FirstOrDefaultAsync();

            if (author == null)
            {
                return NotFound(new
                {
                    message =
                        "Không tìm thấy tác giả"
                });
            }

            return Ok(new
            {
                author.Id,
                author.Name,

                AvatarUrl =
                    !string.IsNullOrEmpty(author.Avatar)
                        ? $"{baseUrl}{author.Avatar}"
                        : null,

                author.Bio,
                author.Slug,
                author.BookCount,
                author.Books
            });
        }

        // POST: Tạo tác giả + auto SLUG
        [HttpPost]
        public async Task<IActionResult> CreateAuthor(
            [FromBody] Author author)
        {
            if (author == null)
            {
                return BadRequest(new
                {
                    message =
                        "Dữ liệu tác giả không hợp lệ"
                });
            }

            if (string.IsNullOrWhiteSpace(
                author.Name))
            {
                return BadRequest(new
                {
                    message =
                        "Tên tác giả không được để trống"
                });
            }

            author.Name =
                author.Name.Trim();

            author.Id =
                Guid.NewGuid().ToString();

            author.Slug =
                author.Name.ToSlug();

            _context.Authors.Add(author);

            await _context.SaveChangesAsync();

            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                message =
                    "Tạo tác giả thành công",

                author = new
                {
                    author.Id,
                    author.Name,

                    AvatarUrl =
                        !string.IsNullOrEmpty(
                            author.Avatar)
                            ? $"{baseUrl}{author.Avatar}"
                            : null,

                    author.Bio,
                    author.Slug
                }
            });
        }

        // PUT: Cập nhật tác giả + auto SLUG
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateAuthor(
            string id,
            [FromBody] Author model)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    message =
                        "ID tác giả không hợp lệ"
                });
            }

            if (model == null)
            {
                return BadRequest(new
                {
                    message =
                        "Dữ liệu tác giả không hợp lệ"
                });
            }

            if (string.IsNullOrWhiteSpace(
                model.Name))
            {
                return BadRequest(new
                {
                    message =
                        "Tên tác giả không được để trống"
                });
            }

            var author =
                await _context.Authors
                    .FirstOrDefaultAsync(a =>
                        a.Id == id);

            if (author == null)
            {
                return NotFound(new
                {
                    message =
                        "Không tìm thấy tác giả"
                });
            }

            author.Name =
                model.Name.Trim();

            author.Avatar =
                model.Avatar;

            author.Bio =
                model.Bio;

            author.Slug =
                author.Name.ToSlug();

            await _context.SaveChangesAsync();

            var baseUrl =
                $"{Request.Scheme}://{Request.Host}";

            return Ok(new
            {
                message =
                    "Cập nhật thành công",

                author = new
                {
                    author.Id,
                    author.Name,

                    AvatarUrl =
                        !string.IsNullOrEmpty(
                            author.Avatar)
                            ? $"{baseUrl}{author.Avatar}"
                            : null,

                    author.Bio,
                    author.Slug
                }
            });
        }

        // DELETE
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteAuthor(
            string id)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return BadRequest(new
                {
                    message =
                        "ID tác giả không hợp lệ"
                });
            }

            var author =
                await _context.Authors
                    .FirstOrDefaultAsync(a =>
                        a.Id == id);

            if (author == null)
            {
                return NotFound(new
                {
                    message =
                        "Không tìm thấy tác giả"
                });
            }

            _context.Authors.Remove(author);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message =
                    "Xóa thành công"
            });
        }
    }
}