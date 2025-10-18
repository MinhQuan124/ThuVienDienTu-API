using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // bắt buộc có token
    public class UserController : ControllerBase
    {
        private readonly AppDbContext _db;

        public UserController(AppDbContext db)
        {
            _db = db;
        }

        // ✅ Lấy thông tin người dùng hiện tại
        [HttpGet("profile")]
        public async Task<IActionResult> GetProfile()
        {
            try
            {
                var email = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
                if (string.IsNullOrEmpty(email))
                    return Unauthorized(new { message = "Token không hợp lệ." });

                var user = await _db.Users  
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Email == email);

                if (user == null)
                    return NotFound(new { message = "Không tìm thấy người dùng." });

                return Ok(new
                {
                    user.Id,
                    user.Email,
                    user.FullName,
                    user.Role,
                    user.CreatedAt
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Lỗi hệ thống", error = ex.Message });
            }
        }

        // ✅ Cập nhật thông tin người dùng (tự cập nhật)
        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileRequest model)
        {
            try
            {
                var email = User.FindFirstValue(JwtRegisteredClaimNames.Sub);
                if (string.IsNullOrEmpty(email))
                    return Unauthorized(new { message = "Token không hợp lệ." });

                var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
                if (user == null)
                    return NotFound(new { message = "Không tìm thấy người dùng." });

                if (!string.IsNullOrEmpty(model.FullName))
                    user.FullName = model.FullName;

                if (!string.IsNullOrEmpty(model.Password))
                    user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password);

                await _db.SaveChangesAsync();

                return Ok(new { message = "Cập nhật thành công." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Lỗi hệ thống", error = ex.Message });
            }
        }

        // ✅ Dành cho ADMIN: Lấy danh sách người dùng
        [Authorize(Roles = "admin")]
        [HttpGet("all")]
        public async Task<IActionResult> GetAllUsers()
        {
            var users = await _db.Users
                .AsNoTracking()
                .Select(u => new
                {
                    u.Id,
                    u.Email,
                    u.FullName,
                    u.Role,
                    u.CreatedAt
                })
                .ToListAsync();

            return Ok(users);
        }

        // ✅ Dành cho ADMIN: Lấy thông tin user theo id
        [Authorize(Roles = "admin")]
        [HttpGet("{id}")]
        public async Task<IActionResult> GetUserById(int id)
        {
            var user = await _db.Users.FindAsync(id);
            if (user == null)
                return NotFound(new { message = "Không tìm thấy user." });

            return Ok(new
            {
                user.Id,
                user.Email,
                user.FullName,
                user.Role,
                user.CreatedAt
            });
        }

        // ✅ Dành cho ADMIN: Cập nhật role hoặc thông tin người khác
        [Authorize(Roles = "admin")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateUserByAdmin(int id, [FromBody] AdminUpdateUserRequest model)
        {
            var user = await _db.Users.FindAsync(id);
            if (user == null)
                return NotFound(new { message = "Không tìm thấy user." });

            if (!string.IsNullOrEmpty(model.FullName))
                user.FullName = model.FullName;

            if (!string.IsNullOrEmpty(model.Role))
                user.Role = model.Role;

            await _db.SaveChangesAsync();

            return Ok(new { message = "Cập nhật thành công." });
        }

        // ✅ Dành cho ADMIN: Xóa user
        [Authorize(Roles = "admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _db.Users.FindAsync(id);
            if (user == null)
                return NotFound(new { message = "Không tìm thấy user." });

            _db.Users.Remove(user);
            await _db.SaveChangesAsync();

            return Ok(new { message = "Đã xoá user thành công." });
        }
    }

    // DTOs
    public class UpdateProfileRequest
    {
        public string? FullName { get; set; }
        public string? Password { get; set; }
    }

    public class AdminUpdateUserRequest
    {
        public string? FullName { get; set; }
        public string? Role { get; set; }
    }
}
