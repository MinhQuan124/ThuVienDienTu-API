using System.Text.Json.Serialization;

namespace ThuVienDienTuApi.Models
{
    public class Favorite
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [JsonPropertyName("userId")]
        public string UserId { get; set; } = null!;
        public User User { get; set; } = null!;

        [JsonPropertyName("bookId")]
        public string BookId { get; set; } = null!;
        public Book Book { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
