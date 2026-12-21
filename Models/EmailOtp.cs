namespace ThuVienDienTuApi.Models
{
    public class EmailOtp
    {
        public int Id { get; set; }
        public string Email { get; set; }
        public string Code { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime ExpiredAt { get; set; }

        public DateTime LastSentAt { get; set; }
        public int ResendCount { get; set; }
    }
}
