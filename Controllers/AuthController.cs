using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ThuVienDienTuApi.Data;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IConfiguration _config;
        private readonly AppDbContext _db;

        public AuthController(IConfiguration config, AppDbContext db)
        {
            _config = config;
            _db = db;
        }

        //  Đăng nhập
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest model)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(model.Email) || string.IsNullOrWhiteSpace(model.Password))
                    return BadRequest(new { message = "Email và mật khẩu không được để trống." });

                var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == model.Email);
                if (user == null)
                    return Unauthorized(new { message = "Tài khoản không tồn tại." });

                if (!BCrypt.Net.BCrypt.Verify(model.Password, user.PasswordHash))
                    return Unauthorized(new { message = "Sai mật khẩu." });

                //  Sinh JWT token
                var jwtSettings = _config.GetSection("Jwt");
                var keyString = jwtSettings["Key"];

                if (string.IsNullOrEmpty(keyString) || keyString.Length < 32)
                    return StatusCode(500, new { message = "JWT Key quá ngắn, phải >= 32 ký tự." });

                var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(keyString));
                var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

                var claims = new List<Claim>
                {
                    new Claim("id", user.Id.ToString()), // 👈 Thêm dòng này
                    new Claim(JwtRegisteredClaimNames.Sub, user.Email),
                    new Claim("role", user.Role),
                    new Claim("fullname", user.FullName ?? "")
                };

                var token = new JwtSecurityToken(
                    issuer: jwtSettings["Issuer"],
                    audience: jwtSettings["Audience"],
                    claims: claims,
                    expires: DateTime.UtcNow.AddMinutes(double.Parse(jwtSettings["ExpireMinutes"])),
                    signingCredentials: creds
                );

                var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

                //  Trả JSON rõ ràng
                var refreshToken = new RefreshToken
                {
                    UserId = user.Id.ToString(),
                    Token = Guid.NewGuid().ToString("N"),
                    ExpiresAt = DateTime.UtcNow.AddDays(7)
                };

                _db.RefreshTokens.Add(refreshToken);
                await _db.SaveChangesAsync();

                //  Trả về cả access + refresh token
                return new JsonResult(new
                {
                    token = tokenString,
                    refreshToken = refreshToken.Token,
                    user = new
                    {
                        id = user.Id,
                        fullName = user.FullName,
                        email = user.Email,
                        role = user.Role
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Lỗi hệ thống khi đăng nhập", error = ex.Message });
            }
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] string refreshToken)
        {
            var token = await _db.RefreshTokens.FirstOrDefaultAsync(r => r.Token == refreshToken);
            if (token != null)
            {
                token.IsRevoked = true;
                await _db.SaveChangesAsync();
            }

            return Ok(new { message = "Đăng xuất thành công!" });
        }

        //  Đăng ký tài khoản
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest model)
        {
            try
            {
                if (await _db.Users.AnyAsync(u => u.Email == model.Email))
                    return BadRequest(new { message = "Email đã tồn tại." });

                var newUser = new User
                {
                    Email = model.Email,
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password),
                    FullName = model.FullName,
                    Role = "user"
                };

                _db.Users.Add(newUser);
                await _db.SaveChangesAsync();

                return Ok(new { message = "Đăng ký thành công!" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Lỗi hệ thống khi đăng ký", error = ex.Message });
            }
        }

        //  Sinh hash tạm (debug)
        [HttpGet("gen-hash")]
        public IActionResult GenHash(string pwd = "123456")
        {
            var hash = BCrypt.Net.BCrypt.HashPassword(pwd);
            return Ok(new { password = pwd, hash });
        }

        //  Google Login (nếu dùng sau)
        [HttpGet("google-login")]
        public IActionResult GoogleLogin()
        {
            var clientId = _config["GoogleAuth:ClientId"];
            var redirectUri = _config["GoogleAuth:RedirectUri"];
            var scope = "openid email profile";

            var url = $"https://accounts.google.com/o/oauth2/v2/auth?response_type=code" +
                      $"&client_id={clientId}" +
                      $"&redirect_uri={redirectUri}" +
                      $"&scope={scope}" +
                      $"&access_type=offline" +
                      $"&prompt=select_account";

            return Redirect(url);
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> RefreshToken([FromBody] RefreshRequest? model)
        {
            if (model == null || string.IsNullOrEmpty(model.RefreshToken))
                return BadRequest(new { message = "Thiếu refreshToken trong body request." });

            var existing = await _db.RefreshTokens.FirstOrDefaultAsync(r => r.Token == model.RefreshToken);

            if (existing == null || existing.IsExpired || existing.IsRevoked)
                return Unauthorized(new { message = "Refresh token không hợp lệ hoặc đã hết hạn." });

            var user = await _db.Users.FindAsync(existing.UserId);

            if (user == null)
                return Unauthorized(new { message = "Không tìm thấy user." });

            // Sinh access token mới
            var jwtSettings = _config.GetSection("Jwt");
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
    {
        new Claim("id", user.Id.ToString()),
        new Claim(JwtRegisteredClaimNames.Sub, user.Email),
        new Claim("role", user.Role),
        new Claim("fullname", user.FullName ?? "")
    };

            var newAccessToken = new JwtSecurityToken(
                issuer: jwtSettings["Issuer"],
                audience: jwtSettings["Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(double.Parse(jwtSettings["ExpireMinutes"])),
                signingCredentials: creds
            );

            var accessTokenString = new JwtSecurityTokenHandler().WriteToken(newAccessToken);

            // Gia hạn token cũ 2 phút
            existing.ExpiresAt = DateTime.UtcNow.AddMinutes(2);

            var newRefresh = new RefreshToken
            {
                UserId = user.Id.ToString(),
                Token = Guid.NewGuid().ToString("N"),
                ExpiresAt = DateTime.UtcNow.AddDays(7)
            };

            _db.RefreshTokens.Add(newRefresh);
            await _db.SaveChangesAsync();

            return Ok(new
            {
                accessToken = accessTokenString,
                refreshToken = newRefresh.Token
            });
        }


    }



    public class RefreshRequest
    {
        public string RefreshToken { get; set; }
    }


    //  DTOs
    public class LoginRequest
    {
        public string Email { get; set; }
        public string Password { get; set; }
    }

    public class RegisterRequest
    {
        public string Email { get; set; }
        public string Password { get; set; }
        public string? FullName { get; set; }
    }
}
