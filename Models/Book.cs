using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ThuVienDienTuApi.Models
{
    public class Book
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required(ErrorMessage = "Tiêu đề sách là bắt buộc")]
        public string Title { get; set; } = null!;

        [Required(ErrorMessage = "Vui lòng chọn thể loại")]
        public string? CategoryId { get; set; }
        public Category? Category { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn nhà xuất bản")]
        public string? PublisherId { get; set; }
        public Publisher? Publisher { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn tác giả")]
        public string? AuthorId { get; set; }
        public Author? Author { get; set; }

        public DateTime? ReleaseDate { get; set; }
        public string? Isbn { get; set; }
        public string? Language { get; set; } = "Tiếng Việt";
        public bool Vip { get; set; }
        public string Type { get; set; } = "ebook";

        public string? Image { get; set; }

        public int Views { get; set; }
        public int? Quantity { get; set; }

        public string? Description { get; set; }
        public string? Slug { get; set; }

        // Soft delete fields
        public bool IsDeleted { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public DateTime? DeletedAt { get; set; }

        public ICollection<Page> Pages { get; set; } = new List<Page>();

        [NotMapped]
        [ValidateNever]
        [MinLength(1, ErrorMessage = "Sách phải có ít nhất một trang nội dung")]
        public List<Page>? BookPages { get; set; }

        [NotMapped]
        public int PageCount => Pages?.Count ?? 0;
    }
}
