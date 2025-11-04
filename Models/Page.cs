using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ThuVienDienTuApi.Models;

namespace ThuVienDienTuApi.Models
{
    public class Page
    {
        [Key]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        //  Mỗi trang phải thuộc về một cuốn sách
        [Required]
        [ForeignKey("Book")]
        [ValidateNever]
        public string BookId { get; set; } = null!;

        [ValidateNever]
        public Book? Book { get; set; } = null!;

        public int PageNumber { get; set; }

        public string? Title { get; set; }

        [Required(ErrorMessage = "Nội dung trang không được để trống")]
        [Column(TypeName = "nvarchar(max)")]
        public string Content { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
