using System.ComponentModel.DataAnnotations;

namespace ThuVienDienTuApi.Models.UserSecurity
{
    public class AdminLoginLog
    {
        [Key]
        public long Id { get; set; }

        [MaxLength(100)]
        public string? Email { get; set; }

        [MaxLength(50)]
        public string? Result { get; set; }
        // Success
        // Failed
        // Locked

        [MaxLength(500)]
        public string? Message { get; set; }

        [MaxLength(100)]
        public string? IpAddress { get; set; }

        [MaxLength(500)]
        public string? UserAgent { get; set; }

        public DateTime LoginTime { get; set; } = DateTime.UtcNow;
    }
}